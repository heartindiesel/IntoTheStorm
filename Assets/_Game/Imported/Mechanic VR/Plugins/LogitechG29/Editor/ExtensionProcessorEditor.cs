#region

using LogitechG29.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem.Editor;

#endregion

namespace LogitechG29.Editor
{
    public class ExtensionProcessorEditor : InputParameterEditor<ExtensionProcessor>
    {
        public override void OnGUI()
        {
            var style = new GUIStyle
            {
                normal = new GUIStyleState
                {
                    textColor = Color.grey
                },
                fontStyle = FontStyle.Italic,
                wordWrap = true
            };

            EditorGUILayout.LabelField("Note: the action type must be Pass Through.", style);
            EditorGUILayout.Space(10f);

            target.SensitivitySpeed = EditorGUILayout.FloatField("Sensitivity Speed", target.SensitivitySpeed);
            target.GravitySpeed = EditorGUILayout.FloatField("Gravity Speed", target.GravitySpeed);
        }
    }
}
