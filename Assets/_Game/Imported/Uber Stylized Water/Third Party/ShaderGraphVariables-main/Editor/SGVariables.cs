using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using System;
using System.Reflection;
using UnityEngine.UIElements;
using UnityEditor.Experimental.GraphView;
using UnityEditor.Rendering;















































namespace Cyan {

	[InitializeOnLoad]
	public class SGVariables {



		internal static bool debugMessages = false;

		private static bool disableTool = false;
		private static bool disableVariableNodes = false;
		private static bool disableExtraFeatures = false;
		private static bool debugPutTextFieldAboveNode = false;
		private static bool debugDontHideEdges = false;









		private static float initTime;
		private static bool isEnabled;


        static SGVariables() {
			if (disableTool) return;
			Start();
		}

		public static void Start() {
			if (isEnabled) return;
			initTime = Time.realtimeSinceStartup;
			EditorApplication.update += CheckForGraphs;
			Undo.undoRedoPerformed += OnUndoRedo;
			isEnabled = true;
		}

		public static void Stop() {
			EditorApplication.update -= CheckForGraphs;
			Undo.undoRedoPerformed -= OnUndoRedo;
			isEnabled = false;
		}

		internal static EditorWindow sgWindow;
		internal static EditorWindow prev;
		internal static GraphView graphView;
        internal static bool sgHasFocus;
        internal static bool loadVariables;


        private static Font m_LoadedFont;

		private static void CheckForGraphs() {
			if (Time.realtimeSinceStartup < initTime + 3f) return;

			EditorWindow focusedWindow = EditorWindow.focusedWindow;
			if (focusedWindow == null) return;

			if (focusedWindow.GetType().ToString().Contains("ShaderGraph")) {

                sgHasFocus = true;
                if (focusedWindow != prev || graphView == null) {
					sgWindow = focusedWindow;


					if (debugMessages) Debug.Log("Switched Graph (variables cleared)");

					graphView = GetGraphViewFromMaterialGraphEditWindow(focusedWindow);


					variableDict.Clear();
					variableNames.Clear();
					loadVariables = true;
					prev = focusedWindow;
				}

				if (graphView != null) {
					if (!disableVariableNodes) UpdateVariableNodes();
					if (!disableExtraFeatures) ExtraFeatures.UpdateExtraFeatures();
					loadVariables = false;

                }
			}else{
                sgHasFocus = false;
            }
		}

		#region SGVariables
		private static List<Port> editedPorts = new List<Port>();

		private static void OnUndoRedo() {


			prev = null;
			initTime = Time.realtimeSinceStartup;
		}

		private static void UpdateVariableNodes() {
			HandlePortUpdates();

			Action<Node> nodeAction = (Node node) => {
				if (node == null) return;
				if (node.title.Equals("Register Variable")) {
					TextField field = TryGetTextField(node);
					if (field == null) {

						field = CreateTextField(node, out string variableName);
						field.style.marginLeft = 25;
						field.style.marginRight = 4;
						if (!variableName.Equals("")) {

							Register("", variableName, node);
						}

						field.RegisterValueChangedCallback(x => Register(x.previousValue, x.newValue, node));


						var inputPorts = GetInputPorts(node);
						Port connectedOutput = null;
						foreach (Port input in inputPorts.ToList()){
							connectedOutput = GetConnectedPort(input);
							if (connectedOutput != null) break;
						}
						NodePortType portType = NodePortType.Vector4;

						if (connectedOutput != null) {
							string type = GetPortType(connectedOutput);
							if (type.Contains("Vector1")) {
								portType = NodePortType.Float;
							}else if (type.Contains("Vector2")) {
								portType = NodePortType.Vector2;
							}else if (type.Contains("Vector3")) {
								portType = NodePortType.Vector3;
							}else if (type.Contains("DynamicVector") || type.Contains("DynamicValue")){


								var materialSlot = GetMaterialSlot(connectedOutput);
								FieldInfo dynamicTypeField = materialSlot.GetType().GetField("m_ConcreteValueType", bindingFlags);
								string typeString = dynamicTypeField.GetValue(materialSlot).ToString();
								if (typeString.Equals("Vector1")){
									portType = NodePortType.Float;
								}else if (typeString.Equals("Vector2")){
									portType = NodePortType.Vector2;
								}else if (typeString.Equals("Vector3")){
									portType = NodePortType.Vector3;
								}else{
									portType = NodePortType.Vector4;
								}
							}



							foreach (Port input in inputPorts.ToList()){
								HideInputPort(input);


								Connect(connectedOutput, input);
							}
						}


						SetNodePortType(node, portType);


						var outputPorts = GetOutputPorts(node);
						foreach (Port output in outputPorts.ToList()){
							Port connectedInput = GetConnectedPort(output);
							if (connectedInput != null && !connectedInput.node.title.Equals("Get Variable")){
								DisconnectAllEdges(node, output);
							}



						}


						inputPorts.ForEach((Port port) => {
							RegisterPortDelegates(port, OnRegisterNodeInputPortConnected, OnRegisterNodeInputPortDisconnected);
						});


					} else {

						if (loadVariables) {
							Register("", field.value, node);
						}

						var inputPorts = GetInputPorts(node);
						var outputPorts = GetOutputPorts(node);
						Port inputPort = GetActivePort(inputPorts);


						Action<Port> portAction = (Port output) => {
							foreach (var edge in output.connections) {
								if (edge.input.node.title.Equals("Get Variable")) {
									if (edge.visible && !debugDontHideEdges) edge.visible = false;
								}
							}
						};
						outputPorts.ForEach(portAction);


						portAction = (Port input) => {
							foreach (var edge in input.connections) {
								if (edge.input != inputPort) {
									if (edge.visible && !debugDontHideEdges) edge.visible = false;
								}
							}
						};
						inputPorts.ForEach(portAction);

						if (!node.expanded) {
							bool hasPorts = node.RefreshPorts();
							if (!hasPorts) HideElement(field);
						} else {
							ShowElement(field);
						}
					}
				} else if (node.title.Equals("Get Variable")) {
				#if UNITY_2021_2_OR_NEWER
                    DropdownField field = TryGetDropdownField(node);
				#else



					TextField field = TryGetTextField(node);
				#endif
					if (field == null) {

					#if UNITY_2021_2_OR_NEWER
						field = CreateDropDownField(node, out string variableName);
					#else
						field = CreateTextField(node, out string variableName);
					#endif
						field.style.marginLeft = 4;
						field.style.marginRight = 25;
						field.RegisterValueChangedCallback(x => Get(x.newValue, node));

						var outputPorts = GetOutputPorts(node);
						Port outputVector = outputPorts.AtIndex(0);
						Port outputFloat = outputPorts.AtIndex(1);



						if (!IsPortHidden(outputVector) && !IsPortHidden(outputFloat)) {
							string key = GetSerializedVariableKey(node);


							SetNodePortType(node, NodePortType.Vector4);
						}else if (loadVariables){
							string key = GetSerializedVariableKey(node);
							ResizeNodeToFitText(node, key);
						}

						Port connectedInputF = GetConnectedPort(outputFloat);
						NodePortType portType = GetNodePortType(node);
						if (connectedInputF != null && portType == NodePortType.Vector4) {


							MoveAllOutputs(node, outputFloat, outputVector);
						}

					} else {

						if (!node.expanded) {
							bool hasPorts = node.RefreshPorts();
							if (!hasPorts) HideElement(field);
						} else {
						#if UNITY_2021_2_OR_NEWER
							field.choices = variableNames;
						#endif
                            ShowElement(field);
						}
					}
				}
			};

            graphView.nodes.ForEach(nodeAction);
        }

		private static void HandlePortUpdates() {
			for (int i = editedPorts.Count - 1; i >= 0; i--) {
				Port port = editedPorts[i];
				Node node = port.node;
				if (node == null) {

					editedPorts.RemoveAt(i);
					continue;
				}

				Port outputConnectedToInput = GetConnectedPort(port);
				if (outputConnectedToInput != null) {
					if (debugMessages) Debug.Log(outputConnectedToInput.portName + " > " + port.portName);

					var inputPorts = GetInputPorts(node);

					foreach (Port input in inputPorts.ToList()){
						if (IsPortHidden(input)) {

							Connect(outputConnectedToInput, input);
						}
					}


					string connectedSlotType = GetPortType(outputConnectedToInput);
					string inputSlotType = GetPortType(port);

					if (connectedSlotType != inputSlotType) {
						if (debugMessages) Debug.Log(connectedSlotType + " > " + inputSlotType);

						NodePortType portType = NodePortType.Vector4;
						if (connectedSlotType.Contains("Vector1")) {
							portType = NodePortType.Float;
						}
						else if (connectedSlotType.Contains("Vector2")) {
							portType = NodePortType.Vector2;
						}
						else if (connectedSlotType.Contains("Vector3")) {
							portType = NodePortType.Vector3;
						}
						else if (connectedSlotType.Contains("DynamicVector") || connectedSlotType.Contains("DynamicValue")){


							var materialSlot = GetMaterialSlot(outputConnectedToInput);
							FieldInfo dynamicTypeField = materialSlot.GetType().GetField("m_ConcreteValueType", bindingFlags);
							string typeString = dynamicTypeField.GetValue(materialSlot).ToString();
							if (typeString.Equals("Vector1")){
								portType = NodePortType.Float;
							}else if (typeString.Equals("Vector2")){
								portType = NodePortType.Vector2;
							}else if (typeString.Equals("Vector3")){
								portType = NodePortType.Vector3;
							}else{
								portType = NodePortType.Vector4;
							}
						}







						SetNodePortType(node, portType);

					}
				} else {

					var inputPorts = GetInputPorts(node);
					inputPorts.ForEach((Port p) => {
						if (p != port) {

							DisconnectAllEdges(node, p);
						}
					});


					SetNodePortType(node, NodePortType.Vector4);
				}
				editedPorts.RemoveAt(i);
			}
		}
		#endregion

		#region UIElements
		private static TextField TryGetTextField(Node node) {
			return node.ElementAt(1) as TextField;
		}

        private static TextField CreateTextField(Node node, out string variableName) {

			variableName = GetSerializedVariableKey(node);


			TextField field = new TextField();
			field.style.position = Position.Absolute;
			if (debugPutTextFieldAboveNode) {
				field.style.top = -35;
			} else {
				field.style.top = 39;
			}
			field.StretchToParentWidth();


            var textInput = field.ElementAt(0);
			#if UNITY_2022_1_OR_NEWER
			textInput = field.Q<TextElement>();
			#endif

			textInput.style.fontSize = 25;
			textInput.style.unityTextAlign = TextAnchor.MiddleCenter;

			field.value = variableName;



			node.Insert(1, field);

			return field;
		}

#if UNITY_2021_2_OR_NEWER
        private static DropdownField TryGetDropdownField(Node node){
            return node.ElementAt(1) as DropdownField;
        }

        private static DropdownField CreateDropDownField(Node node, out string variableName) {

            variableName = GetSerializedVariableKey(node);


            DropdownField field = new DropdownField {
                choices = variableNames
            };
            field.style.position = Position.Absolute;
            if (debugPutTextFieldAboveNode)
            {
                field.style.top = -35;
            }
            else
            {
                field.style.top = 39;
            }
            field.style.height = 33;
            field.StretchToParentWidth();



			var dropdownInput = field.Q<TextElement>();

            dropdownInput.style.fontSize = 25;
            dropdownInput.style.unityTextAlign = TextAnchor.MiddleCenter;

            field.value = variableName;



            node.Insert(1, field);

            return field;
        }
#endif

        private static void ResizeNodeToFitText(Node node, string s) {
			if (m_LoadedFont == null) m_LoadedFont = EditorGUIUtility.LoadRequired("Fonts/Inter/Inter-Regular.ttf") as Font;
			if (m_LoadedFont == null){

				node.style.minWidth = 250;
			}else{
				m_LoadedFont.RequestCharactersInTexture(s);
				float width = 0;
				foreach (char c in s) {
					if (m_LoadedFont.GetCharacterInfo(c, out CharacterInfo info)) {
						width += info.glyphWidth + info.advance;
					}
				}
				node.style.minWidth = width + 42;
			}
			node.MarkDirtyRepaint();

		}

		private static bool IsPortHidden(Port port) {
			return (port.style.display == DisplayStyle.None || port.parent.style.display == DisplayStyle.None);
		}

		private static void HideInputPort(Port port) {

			HideElement(port.parent);
		}

		private static void HideOutputPort(Port port) {
			HideElement(port);
		}

		private static void ShowInputPort(Port port) {
			ShowElement(port.parent);
		}

		private static void ShowOutputPort(Port port) {
			ShowElement(port);
		}

		private static void HideElement(VisualElement visualElement) {
			visualElement.style.display = DisplayStyle.None;
		}

		private static void ShowElement(VisualElement visualElement) {
			visualElement.style.display = DisplayStyle.Flex;
		}
		#endregion

		#region Get Input/Output Ports

		private enum NodePortType {
			Vector4,
			Float,
			Vector2,
			Vector3
		}

		public static UQueryState<Port> GetInputPorts(Node node) {


			object userData = node.inputContainer.userData;
			if (userData == null) {
				if (debugMessages) Debug.Log("Setup Input Ports, " + node.title + " / " + GetSerializedVariableKey(node));
				UQueryState<Port> inputPorts = node.inputContainer.Query<Port>().Build();
				node.inputContainer.userData = inputPorts;
				inputPorts.ForEach((Port port) => {
					port.userData = GetMaterialSlotTypeReflection(port);
				});
				return inputPorts;
			}
			return (UQueryState<Port>)userData;
		}

		public static UQueryState<Port> GetOutputPorts(Node node) {


			object userData = node.outputContainer.userData;
			if (userData == null) {
				if (debugMessages) Debug.Log("Setup Output Ports, " + node.title + " / " + GetSerializedVariableKey(node));
				UQueryState<Port> outputPorts = node.outputContainer.Query<Port>().Build();
				node.outputContainer.userData = outputPorts;
				outputPorts.ForEach((Port port) => {
					port.userData = GetMaterialSlotTypeReflection(port);
				});
				return outputPorts;
			}
			return (UQueryState<Port>)userData;
		}

		private static Port GetActivePort(UQueryState<Port> ports) {
			List<Port> portsList = ports.ToList();
			foreach (Port p in portsList) {
				if (!IsPortHidden(p)) {
					return p;
				}
			}
			return null;
		}







		public static Port GetConnectedPort(Port port) {
			foreach (Edge edge in port.connections) {
				if (edge.parent == null) {

					continue;
				}
				Port input = edge.input;
				Port output = edge.output;
				return (output == port) ? input : output;
			}
			return null;
		}




		public static string GetPortType(Port port) {
			string type = (string)port.userData;
			if (type == null) {


				type = GetMaterialSlotTypeReflection(port);
				port.userData = type;
			}
			return type;
		}

		private static NodePortType GetNodePortType(Node node) {
			bool isRegisterNode = (node.title.Equals("Register Variable"));

			var inputPorts = GetInputPorts(node);
			var outputPorts = GetOutputPorts(node);

			NodePortType currentPortType = NodePortType.Vector4;

			if (isRegisterNode) {
				Port inputVector = inputPorts.AtIndex(0);
				Port inputFloat = inputPorts.AtIndex(1);
				Port inputVector2 = inputPorts.AtIndex(2);
				Port inputVector3 = inputPorts.AtIndex(3);
				if (!IsPortHidden(inputVector)) {
					currentPortType = NodePortType.Vector4;
				} else if (!IsPortHidden(inputFloat)) {
					currentPortType = NodePortType.Float;
				} else if (!IsPortHidden(inputVector2)) {
					currentPortType = NodePortType.Vector2;
				} else if (!IsPortHidden(inputVector3)) {
					currentPortType = NodePortType.Vector3;
				}
			} else {
				Port outputVector = outputPorts.AtIndex(0);
				Port outputFloat = outputPorts.AtIndex(1);
				Port outputVector2 = outputPorts.AtIndex(2);
				Port outputVector3 = outputPorts.AtIndex(3);
				if (!IsPortHidden(outputVector)) {
					currentPortType = NodePortType.Vector4;
				} else if (!IsPortHidden(outputFloat)) {
					currentPortType = NodePortType.Float;
				} else if (!IsPortHidden(outputVector2)) {
					currentPortType = NodePortType.Vector2;
				} else if (!IsPortHidden(outputVector3)) {
					currentPortType = NodePortType.Vector3;
				}
			}
			return currentPortType;
		}

		private static void SetNodePortType(Node node, NodePortType portType) {
			bool isRegisterNode = (node.title.Equals("Register Variable"));

			var inputPorts = GetInputPorts(node);
			var outputPorts = GetOutputPorts(node);

			NodePortType currentPortType = GetNodePortType(node);
			bool typeChanged = (currentPortType != portType);

			Port inputVector = inputPorts.AtIndex(0);
			Port inputFloat = inputPorts.AtIndex(1);
			Port outputVector = outputPorts.AtIndex(0);
			Port outputFloat = outputPorts.AtIndex(1);


			HideInputPort(inputVector);
			HideInputPort(inputFloat);
			HideOutputPort(outputVector);
			HideOutputPort(outputFloat);

			if (isRegisterNode){
				Port inputVector2 = inputPorts.AtIndex(2);
				Port inputVector3 = inputPorts.AtIndex(3);
				HideInputPort(inputVector2);
				HideInputPort(inputVector3);
			}else{
				Port outputVector2 = outputPorts.AtIndex(2);
				Port outputVector3 = outputPorts.AtIndex(3);
				HideOutputPort(outputVector2);
				HideOutputPort(outputVector3);
			}


			Port newOutput = null;
			if (portType == NodePortType.Vector4) {
				if (isRegisterNode) {
					ShowInputPort(inputVector);
				} else {
					ShowOutputPort(newOutput = outputVector);
				}
			} else if (portType == NodePortType.Float) {
				if (isRegisterNode) {
					ShowInputPort(inputFloat);
				} else {
					ShowOutputPort(newOutput = outputFloat);
				}
			} else if (portType == NodePortType.Vector2) {
				if (isRegisterNode) {
					Port inputVector2 = inputPorts.AtIndex(2);
					ShowInputPort(inputVector2);
				} else {
					Port outputVector2 = outputPorts.AtIndex(2);
					ShowOutputPort(newOutput = outputVector2);
				}
			} else if (portType == NodePortType.Vector3) {
				if (isRegisterNode) {
					Port inputVector3 = inputPorts.AtIndex(3);
					ShowInputPort(inputVector3);
				} else {
					Port outputVector3 = outputPorts.AtIndex(3);
					ShowOutputPort(newOutput = outputVector3);
				}
			}


			if (!isRegisterNode && typeChanged && newOutput != null){
				Port currentOutput;
				if (currentPortType == NodePortType.Float){
					currentOutput = outputFloat;
				}else if (currentPortType == NodePortType.Vector4){
					currentOutput = outputVector;
				}else if (currentPortType == NodePortType.Vector2){
					currentOutput = outputPorts.AtIndex(2);
				}else{
					currentOutput = outputPorts.AtIndex(3);
				}
				MoveAllOutputs(node, currentOutput, newOutput);
			}

			if (isRegisterNode && typeChanged) {

				List<Node> nodes = LinkToAllGetVariableNodes(GetSerializedVariableKey(node).ToUpper(), node);
				foreach (Node n in nodes) {
					SetNodePortType(n, portType);
				}
			}
		}

		private static void OnRegisterNodeInputPortConnected(Port port) {
			if (IsPortHidden(port)) return;

			if (debugMessages) Debug.Log("OnRegisterNodeInputPort Connected (" + port.portName + ")");





			editedPorts.Add(port);
		}

		private static void OnRegisterNodeInputPortDisconnected(Port port) {
			if (IsPortHidden(port)) return;
			if (debugMessages) Debug.Log("OnRegisterNodeInputPort Disconnected (" + port.portName + ")");


			editedPorts.Add(port);
		}
		#endregion

		#region Register/Get Variables
		private static Dictionary<string, Node> variableDict = new Dictionary<string, Node>();
		private static List<string> variableNames = new List<string>();








		private static void Register(string previousValue, string newValue, Node node) {
			ResizeNodeToFitText(node, newValue);

			previousValue = previousValue.Trim();
			newValue = newValue.Trim();


			string previousKey = previousValue.ToUpper();
			string newKey = newValue.ToUpper();

			bool HadPreviousKey = !previousKey.Equals("");
			bool HasNewKey = !newKey.Equals("");


			Node n;
			if (HadPreviousKey) {
				if (variableDict.TryGetValue(previousKey, out n)) {
					if (n == node) {
						if (debugMessages) Debug.Log("Removed " + previousKey);
						variableDict.Remove(previousKey);
						variableNames.Remove(previousValue);
					} else {
						if (debugMessages) Debug.Log("Not same node, not removing key");
					}
				}
			}

			if (variableDict.TryGetValue(newKey, out n)) {

				if (node == n) {

					SetSerializedVariableKey(node, newValue);
					return;
				}

				if (n == null || n.userData == null) {

					if (debugMessages) Debug.Log("Replaced Null");
					variableDict.Remove(newKey);
					variableNames.Remove(newValue);
				} else {
					if (debugMessages) Debug.Log("Attempted to Register " + newKey + " but it's already in use!");

					ShowValidationError(node, "Variable Key is already in use!");

					SetSerializedVariableKey(node, "");
					return;
				}
			} else {
				ClearErrorsForNode(node);
			}


			if (HasNewKey) {
				if (debugMessages) Debug.Log("Register " + newKey);
				variableDict.Add(newKey, node);
				variableNames.Add(newValue);
			}


			SetSerializedVariableKey(node, newValue);

			var outputPorts = GetOutputPorts(node);
			if (HadPreviousKey) {


				Port outputPort = outputPorts.AtIndex(0);
				foreach (Edge edge in outputPort.connections) {
					if (edge.input != null && edge.input.node != null) {
						SetNodePortType(edge.input.node, NodePortType.Vector4);
					}
				}
				DisconnectAllOutputs(node);
			}


			if (HasNewKey) {
				NodePortType portType = GetNodePortType(node);
				List<Node> nodes = LinkToAllGetVariableNodes(newKey, node);
				foreach (Node n2 in nodes) {
					SetNodePortType(n2, portType);
				}
			}
		}




		private static List<Node> LinkToAllGetVariableNodes(string key, Node registerNode) {
			if (debugMessages) Debug.Log("LinkToAllGetVariableNodes(" + key + ")");

			List<Node> linkedNodes = new List<Node>();
			Action<Node> nodeAction = (Node n) => {
				if (n.title.Equals("Get Variable")) {
					string key2 = GetSerializedVariableKey(n).ToUpper();
					if (key == key2) {
						LinkRegisterToGetVariableNode(registerNode, n);
						linkedNodes.Add(n);
					}
				}
			};

			graphView.nodes.ForEach(nodeAction);

            return linkedNodes;
		}




		private static void LinkRegisterToGetVariableNode(Node registerNode, Node getNode) {

			var outputPorts = GetOutputPorts(registerNode);
			var inputPorts = GetInputPorts(getNode);
			int portCount = 2;



			for (int i = 0; i < portCount; i++) {
				Port outputPort = outputPorts.AtIndex(i);
				Port inputPort = inputPorts.AtIndex(i);
				Connect(outputPort, inputPort, true);
			}
		}




		private static void Get(string key, Node node) {
			ResizeNodeToFitText(node, key);
			key = key.Trim();


			SetSerializedVariableKey(node, key);


			key = key.ToUpper();

			if (debugMessages) Debug.Log("Get " + key);

			if (variableDict.TryGetValue(key, out Node varNode)) {
				var outputPorts = GetOutputPorts(varNode);
				var inputPorts = GetInputPorts(node);


				SetNodePortType(node, GetNodePortType(varNode));


				DisconnectAllInputs(node);
				LinkRegisterToGetVariableNode(varNode, node);

			} else {

				DisconnectAllInputs(node);


				SetNodePortType(node, NodePortType.Vector4);
			}
		}
		#endregion

		#region Connect/Disconnect Edges



		public static Edge Connect(Port a, Port b, bool noValidate = false) {
			foreach (Edge bEdge in b.connections) {
				foreach (Edge aEdge in a.connections) {
					if (aEdge == bEdge) {

						return aEdge;
					}
				}
			}






			Edge edge = new Edge() {
				output = a,
				input = b
			};


			object sgEdge = ConnectReflection(edge, noValidate);
			if (sgEdge == null) {

				if (debugMessages) Debug.LogWarning("sgEdge was null! (This is bad as it'll break copying)");



				ShowValidationError(edge.input.node, "Failed to Get Variable! Did you create a loop?");

			}
			return edge;
		}




		public static void DisconnectAllEdges(Node node, Port port) {

			int n = 0;
			foreach (Edge edge in port.connections) {
				n++;
			}
			if (n == 0) return;
















			port.DisconnectAll();

			int index;
			if (port.direction == Direction.Input) {


				VisualElement parent = port.parent;
				index = parent.parent.IndexOf(parent);
			} else {
				index = port.parent.IndexOf(port);
			}


			DisconnectAllReflection(node, index, port.direction);
		}




		public static void DisconnectAllInputs(Node node) {
			var inputPorts = GetInputPorts(node);
			inputPorts.ForEach((Port port) => {
				DisconnectAllEdges(node, port);
			});
		}




		public static void DisconnectAllOutputs(Node node) {
			var outputPorts = GetOutputPorts(node);
			outputPorts.ForEach((Port port) => {
				DisconnectAllEdges(node, port);
			});
		}




		public static void MoveAllOutputs(Node node, Port port, Port toPort) {

			List<Port> toConnect = new List<Port>();
			foreach (Edge edge in port.connections) {
				Port input = edge.input;
				toConnect.Add(input);
			}




			for (int i = 0; i < toConnect.Count; i++) {
				Connect(toPort, toConnect[i], true);
			}

		}
		#endregion

		#region Reflection


		public static object graphData;

		internal const BindingFlags bindingFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

		internal static Type graphDataType;
		internal static Type abstractMaterialNodeType;
		internal static Type colorNodeType;

		private static Type materialGraphEditWindowType;
		private static Type graphEditorViewType;
		private static Type materialSlotType;
		private static Type IEdgeType;
		private static Type listType_MaterialSlot;
		private static Type listType_GenericParam0;
		private static Type listType_IEdge;

		internal static FieldInfo synonymsField;

		private static FieldInfo graphEditorViewField;
		private static FieldInfo graphViewField;
		private static FieldInfo graphDataField;
		private static FieldInfo onConnectField;
		private static FieldInfo onDisconnectField;

		private static PropertyInfo shaderPortSlotProperty;
		private static PropertyInfo materialSlotReferenceProperty;
		private static PropertyInfo objectIdProperty;

		private static MethodInfo connectMethod;
		private static MethodInfo connectNoValidateMethod;
		private static MethodInfo getInputSlots_MaterialSlot;
		private static MethodInfo getOutputSlots_MaterialSlot;
		private static MethodInfo getEdges;
		private static MethodInfo removeEdge;
		private static MethodInfo validateGraph;
		private static MethodInfo addValidationError;
		private static MethodInfo clearErrorsForNode;
		private static MethodInfo removeNode;

		public static Assembly sgAssembly;

		private static void GetShaderGraphTypes() {
			sgAssembly = Assembly.Load(new AssemblyName("Unity.ShaderGraph.Editor"));

			materialGraphEditWindowType = sgAssembly.GetType("UnityEditor.ShaderGraph.Drawing.MaterialGraphEditWindow");
			abstractMaterialNodeType = sgAssembly.GetType("UnityEditor.ShaderGraph.AbstractMaterialNode");
			materialSlotType = sgAssembly.GetType("UnityEditor.ShaderGraph.MaterialSlot");
			IEdgeType = sgAssembly.GetType("UnityEditor.Graphing.IEdge");
			colorNodeType = sgAssembly.GetType("UnityEditor.ShaderGraph.ColorNode");
		}




		public static GraphView GetGraphViewFromMaterialGraphEditWindow(EditorWindow win) {
			if (materialGraphEditWindowType == null) {
				GetShaderGraphTypes();
				if (materialGraphEditWindowType == null) return null;
			}

			if (graphEditorViewField == null)
				graphEditorViewField = materialGraphEditWindowType.GetField("m_GraphEditorView", bindingFlags);

			object graphEditorView = graphEditorViewField.GetValue(win);
			if (graphEditorView == null) return null;
			if (graphEditorViewType == null) {
				graphEditorViewType = graphEditorView.GetType();
				graphViewField = graphEditorViewType.GetField("m_GraphView", bindingFlags);
				graphDataField = graphEditorViewType.GetField("m_Graph", bindingFlags);
			}


			GraphView graphView = (GraphView)graphViewField.GetValue(graphEditorView);
			graphData = graphDataField.GetValue(graphEditorView);
			if (graphDataType == null) graphDataType = graphData.GetType();

			return graphView;
		}




		public static object NodeToSGMaterialNode(Node node) {

			return node.userData;
		}




		public static string[] GetSerializedValues(object materialNode) {



			if (synonymsField == null) synonymsField = abstractMaterialNodeType.GetField("synonyms");
			return (string[])synonymsField.GetValue(materialNode);
		}




		public static void SetSerializedValues(object materialNode, string[] values) {
			if (synonymsField == null) synonymsField = abstractMaterialNodeType.GetField("synonyms");
			synonymsField.SetValue(materialNode, values);
		}

		private static string GetSerializedVariableKey(Node node) {
			object materialNode = NodeToSGMaterialNode(node);
			if (materialNode != null) {
				string[] synonyms = GetSerializedValues(materialNode);
				if (synonyms != null && synonyms.Length > 0) {
					return synonyms[0];
				}
			}
			return "";
		}

		private static void SetSerializedVariableKey(Node node, string key) {
			object materialNode = NodeToSGMaterialNode(node);
			SetSerializedValues(materialNode, new string[] { key });
		}

		private static string GetMaterialSlotTypeReflection(Port port) {
			return GetMaterialSlot(port).GetType().ToString();
		}

		internal static object GetMaterialSlot(Port port) {

			if (shaderPortSlotProperty == null) shaderPortSlotProperty = port.GetType().GetProperty("slot");
			return shaderPortSlotProperty.GetValue(port);
		}

		private static object GetSlotReference(object materialSlot) {

			if (materialSlotReferenceProperty == null)
				materialSlotReferenceProperty = materialSlot.GetType().GetProperty("slotReference");
			return materialSlotReferenceProperty.GetValue(materialSlot);
		}

		private static object ConnectReflection(Edge edge, bool noValidate) {

			if (connectMethod == null)
				connectMethod = graphDataType.GetMethod("Connect");
			if (connectNoValidateMethod == null)
				connectNoValidateMethod = graphDataType.GetMethod("ConnectNoValidate", bindingFlags);

			MethodInfo method = (noValidate) ? connectNoValidateMethod : connectMethod;
			var parameters = method.GetParameters().Length == 3 ?
				new object[]
				{
					GetSlotReference(GetMaterialSlot(edge.output)),
					GetSlotReference(GetMaterialSlot(edge.input)),
					false
				}
				: new object[]
				{
					GetSlotReference(GetMaterialSlot(edge.output)),
					GetSlotReference(GetMaterialSlot(edge.input))
				};
			var sgEdge = method.Invoke(graphData, parameters);




			edge.userData = sgEdge;







			return sgEdge;
		}

		private static void DisconnectAllReflection(Node node, int portIndex, Direction direction) {
			object abstractMaterialNode = NodeToSGMaterialNode(node);


#if UNITY_2021_2_OR_NEWER

			if (listType_GenericParam0 == null){
				listType_GenericParam0 = typeof(List<>).MakeGenericType(Type.MakeGenericMethodParameter(0));
			}
			if (getInputSlots_MaterialSlot == null) {
				MethodInfo getInputSlots = abstractMaterialNodeType.GetMethod("GetInputSlots", new Type[]{listType_GenericParam0});
				getInputSlots_MaterialSlot = getInputSlots.MakeGenericMethod(materialSlotType);
			}
			if (getOutputSlots_MaterialSlot == null) {
				MethodInfo getOutputSlots = abstractMaterialNodeType.GetMethod("GetOutputSlots", new Type[]{listType_GenericParam0});
				getOutputSlots_MaterialSlot = getOutputSlots.MakeGenericMethod(materialSlotType);
			}
#else
			if (getInputSlots_MaterialSlot == null) {
				MethodInfo getInputSlots = abstractMaterialNodeType.GetMethod("GetInputSlots");
				getInputSlots_MaterialSlot = getInputSlots.MakeGenericMethod(materialSlotType);
			}
			if (getOutputSlots_MaterialSlot == null) {
				MethodInfo getOutputSlots = abstractMaterialNodeType.GetMethod("GetOutputSlots");
				getOutputSlots_MaterialSlot = getOutputSlots.MakeGenericMethod(materialSlotType);
			}
#endif
			if (listType_MaterialSlot == null)
				listType_MaterialSlot = typeof(List<>).MakeGenericType(materialSlotType);

			IList materialSlotList = (IList)Activator.CreateInstance(listType_MaterialSlot);
			MethodInfo method = (direction == Direction.Input) ? getInputSlots_MaterialSlot : getOutputSlots_MaterialSlot;
			method.Invoke(abstractMaterialNode, new object[] { materialSlotList });

			object slot = materialSlotList[portIndex];
			object slotReference = GetSlotReference(slot);


			if (listType_IEdge == null)
				listType_IEdge = typeof(List<>).MakeGenericType(IEdgeType);
			if (getEdges == null)
				getEdges = graphDataType.GetMethod("GetEdges", new Type[] { slotReference.GetType(), listType_IEdge });

			IList edgeList = (IList)Activator.CreateInstance(listType_IEdge);
			getEdges.Invoke(graphData, new object[] { slotReference, edgeList });





			if (removeEdge == null)
				removeEdge = graphDataType.GetMethod("RemoveEdgeNoValidate", bindingFlags);

			foreach (object edge in edgeList) {
				removeEdge.Invoke(graphData, new object[] { edge, true });
			}



		}



















		public static void RegisterPortDelegates(Port port, Action<Port> OnConnect, Action<Port> OnDisconnect) {

			if (onConnectField == null)
				onConnectField = typeof(Port).GetField("OnConnect", bindingFlags);
			if (onDisconnectField == null)
				onDisconnectField = typeof(Port).GetField("OnDisconnect", bindingFlags);

			Action<Port> onConnect = (Action<Port>)onConnectField.GetValue(port);
			Action<Port> onDisconnect = (Action<Port>)onDisconnectField.GetValue(port);


			onConnectField.SetValue(port, onConnect + OnConnect);
			onDisconnectField.SetValue(port, onDisconnect + OnDisconnect);
		}

		public static void ShowValidationError(Node node, string text) {
			if (objectIdProperty == null)
				objectIdProperty = abstractMaterialNodeType.GetProperty("objectId", bindingFlags);
			if (addValidationError == null)
				addValidationError = graphDataType.GetMethod("AddValidationError");

			object materialNode = NodeToSGMaterialNode(node);
			object objectId = objectIdProperty.GetValue(materialNode);
			addValidationError.Invoke(graphData, new object[]{
				objectId, text, ShaderCompilerMessageSeverity.Error
			});
		}

		public static void ClearErrorsForNode(Node node) {
			if (clearErrorsForNode == null)
				clearErrorsForNode = graphDataType.GetMethod("ClearErrorsForNode");

			object materialNode = NodeToSGMaterialNode(node);
			clearErrorsForNode.Invoke(graphData, new object[] { materialNode });
		}

		public static void RemoveNode(Node node) {
			if (removeNode == null) removeNode = graphDataType.GetMethod("RemoveNode", bindingFlags);
			removeNode.Invoke(graphData, new object[] { NodeToSGMaterialNode(node) });
		}
		#endregion
	}
}