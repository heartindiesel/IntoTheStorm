using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;
using ThrustmasterT16000M;

[StructLayout(LayoutKind.Explicit, Size = 32)]
public struct ShipHardwareState : IInputStateTypeInfo
{
    public FourCC format => new FourCC('S', 'S', 'H', 'W');
    [FieldOffset(0), InputControl(name = "steering", layout = "Axis", format = "FLT")] public float steering;
    [FieldOffset(4), InputControl(name = "throttle", layout = "Axis", format = "FLT")] public float throttle;
    [FieldOffset(8), InputControl(name = "aim", layout = "Vector2", format = "VEC2")] public Vector2 aim;
    [FieldOffset(16)] public uint buttons0;
    [FieldOffset(20)] public uint buttons1;
    [FieldOffset(24)] public uint buttons2;
    [FieldOffset(28)] public uint buttons3;
    public void SetButton(int number, bool pressed)
    {
        if (!pressed || number < 1 || number > 128) return;
        uint bit = 1u << ((number - 1) % 32);
        switch ((number - 1) / 32)
        {
            case 0: buttons0 |= bit; break;
            case 1: buttons1 |= bit; break;
            case 2: buttons2 |= bit; break;
            case 3: buttons3 |= bit; break;
        }
    }
}

[InputControlLayout(stateType = typeof(ShipHardwareState))]
public class ShipHardwareDevice : InputDevice { }

[DefaultExecutionOrder(-900)]
public class ShipHardwareInputBridge : MonoBehaviour
{
    public const string MozaLayout = "StormMozaWheel";
    public const string ThrustmasterLayout = "StormT16000M";
    private static ShipHardwareInputBridge instance;
    private InputDevice mozaDevice, thrustmasterDevice;
    private bool thrustmasterArmed, wasJoystickDriving;

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void RegisterLayouts()
    {
        if (InputSystem.LoadLayout("StormShipHardwareBase") == null)
            InputSystem.RegisterLayout<ShipHardwareDevice>("StormShipHardwareBase");
        RegisterButtonLayout(MozaLayout, 128, "MOZA Ship Controls");
        RegisterButtonLayout(ThrustmasterLayout, 16, "T.16000M Ship Controls");
    }

    private static void RegisterButtonLayout(string name, int count, string display)
    {
        if (InputSystem.LoadLayout(name) != null) return;
        var json = new StringBuilder();
        json.Append("{\"name\":\"").Append(name).Append("\",\"extend\":\"StormShipHardwareBase\",\"displayName\":\"")
            .Append(display).Append("\",\"controls\":[");
        for (int i = 0; i < count; i++)
        {
            if (i > 0) json.Append(',');
            json.Append("{\"name\":\"button").Append(i + 1).Append("\",\"layout\":\"Button\",\"format\":\"BIT\",\"offset\":")
                .Append(16 + i / 8).Append(",\"bit\":").Append(i % 8).Append(",\"sizeInBits\":1}");
        }
        json.Append("]}");
        InputSystem.RegisterLayout(json.ToString());
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (instance == null) new GameObject("Ship Hardware Input").AddComponent<ShipHardwareInputBridge>();
    }
    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }
    private void OnEnable()
    {
        if (instance != this) return;
        RegisterLayouts();
        mozaDevice = InputSystem.AddDevice(MozaLayout);
        thrustmasterDevice = InputSystem.AddDevice(ThrustmasterLayout);
    }
    private void OnDisable()
    {
        if (mozaDevice != null && mozaDevice.added) InputSystem.RemoveDevice(mozaDevice);
        if (thrustmasterDevice != null && thrustmasterDevice.added) InputSystem.RemoveDevice(thrustmasterDevice);
        mozaDevice = thrustmasterDevice = null;
        thrustmasterArmed = wasJoystickDriving = false;
    }
    private void OnDestroy() { if (instance == this) instance = null; }
    public static float Deadzone(float value, float zone)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) return 0f;
        zone = Mathf.Clamp(zone, 0f, 0.95f);
        return Mathf.Sign(value) * Mathf.Clamp01((Mathf.Abs(value) - zone) / (1f - zone));
    }
    public static ShipHardwareState ReadMoza()
    {
        var state = new ShipHardwareState();
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        if (!MOZA.MozaWheelInput.IsConnected) return state;
        if (GameManager.Instance != null && GameManager.CanPlay)
        {
            state.steering = Deadzone(MOZA.MozaWheelInput.Steering, 0.025f);
            state.throttle = Mathf.Clamp01(MOZA.MozaWheelInput.Throttle) - Mathf.Clamp01(MOZA.MozaWheelInput.Brake);
            state.aim = Vector2.ClampMagnitude(new Vector2(
                (MOZA.MozaWheelInput.GetButton(6) ? 1f : 0f) - (MOZA.MozaWheelInput.GetButton(8) ? 1f : 0f),
                (MOZA.MozaWheelInput.GetButton(5) ? 1f : 0f) - (MOZA.MozaWheelInput.GetButton(7) ? 1f : 0f)), 1f);
        }
        for (int i = 1; i <= 128; i++)
            state.SetButton(i, MOZA.MozaWheelInput.GetButton(i) || MOZA.MozaWheelInput.GetButtonDown(i));
#endif
        return state;
    }

    public ShipHardwareState ReadThrustmaster(bool wheelConnected)
    {
        var state = new ShipHardwareState();
        if (!T16000MInput.IsConnected)
        {
            thrustmasterArmed = wasJoystickDriving = false;
            return state;
        }
        bool driving = !wheelConnected;
        if (driving != wasJoystickDriving) thrustmasterArmed = false;
        wasJoystickDriving = driving;
        if (driving)
        {
            if (T16000MInput.Throttle < 0.05f && Mathf.Abs(T16000MInput.StickX) < 0.1f && Mathf.Abs(T16000MInput.StickY) < 0.1f)
                thrustmasterArmed = true;
            if (thrustmasterArmed)
            {
                state.steering = T16000MInput.StickX;
                state.throttle = T16000MInput.StickY < -0.1f ? T16000MInput.StickY : T16000MInput.Throttle;
            }
            state.aim = T16000MInput.HatVector;
        }
        else state.aim = new Vector2(T16000MInput.StickX, -T16000MInput.StickY);
        state.aim = Vector2.ClampMagnitude(state.aim, 1f);
        for (int i = 1; i <= 16; i++) state.SetButton(i, T16000MInput.GetButton(i) || T16000MInput.GetButtonDown(i));
        return state;
    }
    private void Update()
    {
        bool wheelConnected = false;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
        wheelConnected = MOZA.MozaWheelInput.IsConnected;
#endif
        if (mozaDevice != null && mozaDevice.added) InputSystem.QueueStateEvent(mozaDevice, ReadMoza());
        if (thrustmasterDevice != null && thrustmasterDevice.added)
            InputSystem.QueueStateEvent(thrustmasterDevice, ReadThrustmaster(wheelConnected));
    }
}
