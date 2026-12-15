using System.Collections;
using UnityEngine;

public partial class CarTelemetryHandler : MonoBehaviour
{
    private const float SampleInterval = _4DOF.MotionTelemetrySender.SendIntervalMs / 1000f;

    [SerializeField] private Transform vehicleTransform;
    [SerializeField] private Rigidbody rigidbody;
    [Header("Ship Tilt")]
    [SerializeField, Range(0f, 3f)] private float waveTiltGain = 1f;
    [SerializeField, Range(0f, 0.5f)] private float turnRollGain = 0.12f;
    [SerializeField, Range(0f, 10f)] private float turnRollLimit = 4f;
    [SerializeField, Range(1f, 15f)] private float tiltLimit = 10f;
    [SerializeField, Min(0f)] private float responseTime = 0.25f;
    [SerializeField, Min(0f)] private float maxTiltSpeed = 20f;
    private Vector3 filteredTilt;
    [Header("Ship 4DOF Motion")]
    [SerializeField, Min(0f)] private float yawGain = 0.5f;
    [SerializeField, Min(0f)] private float yawRateLimit = 20f;
    [SerializeField, Min(0f)] private float yawSlewRate = 45f;
    [SerializeField] private Vector3 accelerationGain = new Vector3(0.7f, 1f, 0.7f);
    [SerializeField] private Vector3 accelerationLimit = new Vector3(2.5f, 3f, 2.5f);
    [SerializeField, Min(0f)] private float accelerationSlewRate = 8f;
    private Vector3 previousVelocity, acceleration, filteredAcceleration;
    private float filteredYaw;
    private bool velocityReady;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private _4DOF.MotionTelemetrySender fourDofSender;
#endif

    private Coroutine telemetryRoutine;

    private void Awake()
    {
        LoadMotionSettings();
    }

    public void OnEnable()
    {
        if (vehicleTransform == null || rigidbody == null)
        {
            Debug.LogWarning("CarTelemetryHandler: assign the vehicle transform and Rigidbody.", this);
            return;
        }
        if (telemetryRoutine != null) return;
        filteredTilt = filteredAcceleration = acceleration = Vector3.zero;
        filteredYaw = 0f;
        velocityReady = false;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        fourDofSender ??= new _4DOF.MotionTelemetrySender();
        fourDofSender.Data.Reset();
        fourDofSender.Start();
#endif
        telemetryRoutine = StartCoroutine(TelemetryHandler());
    }

    public void OnDisable()
    {
        SetMotionMenuOpen(false);
        SavePendingMotionSettings();
        if (telemetryRoutine != null) StopCoroutine(telemetryRoutine);
        telemetryRoutine = null;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        fourDofSender?.Stop();
#endif
        velocityReady = false;
    }

    private void OnDestroy()
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        fourDofSender?.Dispose();
#endif
    }

    private void FixedUpdate()
    {
        if (rigidbody == null || !GameManager.CanPlay || Time.timeScale <= 0f)
        {
            velocityReady = false;
            acceleration = Vector3.zero;
            return;
        }
        Vector3 velocity = rigidbody.linearVelocity;
        acceleration = velocityReady ? (velocity - previousVelocity) / Time.fixedDeltaTime : Vector3.zero;
        previousVelocity = velocity;
        velocityReady = true;
    }

    private IEnumerator TelemetryHandler()
    {
        var realtimeWait = new WaitForSecondsRealtime(SampleInterval);
        float previousTime = Time.unscaledTime;
        while (true)
        {
            float now = Time.unscaledTime;
            float deltaTime = Mathf.Max(0f, now - previousTime);
            previousTime = now;
            SampleTelemetry(deltaTime);
            yield return realtimeWait;
        }
    }

    private void SampleTelemetry(float deltaTime)
    {
        bool sailing = GameManager.CanPlay && Time.timeScale > 0f;
        Vector3 target = sailing ? CalculateShipTilt(vehicleTransform.rotation, rigidbody.angularVelocity,
            waveTiltGain * 5f, turnRollGain, turnRollLimit, tiltLimit) : Vector3.zero;
        filteredTilt = FilterShipTilt(filteredTilt, target, deltaTime, responseTime, maxTiltSpeed);
        if (!sailing)
        {
            velocityReady = false;
            acceleration = Vector3.zero;
        }

        Vector3 localAcceleration = sailing ? HeadingAcceleration(vehicleTransform.rotation, acceleration) : Vector3.zero;
        for (int i = 0; i < 3; i++)
            filteredAcceleration[i] = FilterChannel(filteredAcceleration[i], Mathf.Clamp(localAcceleration[i] *
                Mathf.Max(0f, accelerationGain[i]), -Mathf.Abs(accelerationLimit[i]), Mathf.Abs(accelerationLimit[i])),
                deltaTime, responseTime, accelerationSlewRate);
        float yaw = sailing ? Mathf.Clamp(rigidbody.angularVelocity.y * Mathf.Rad2Deg * Mathf.Max(0f, yawGain),
            -Mathf.Abs(yawRateLimit), Mathf.Abs(yawRateLimit)) : 0f;
        filteredYaw = FilterChannel(filteredYaw, yaw, deltaTime, responseTime, yawSlewRate);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        fourDofSender?.Data.Set(filteredTilt.x, filteredTilt.z, filteredYaw,
            filteredAcceleration.z, filteredAcceleration.x, filteredAcceleration.y);
#endif
    }

    public static Vector3 HeadingAcceleration(Quaternion rotation, Vector3 worldAcceleration)
    {
        Vector3 forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f)
            forward = Vector3.Cross(rotation * Vector3.right, Vector3.up);
        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        return new Vector3(Vector3.Dot(worldAcceleration, right), worldAcceleration.y,
            Vector3.Dot(worldAcceleration, forward));
    }

    public static float FilterChannel(float previous, float target, float deltaTime, float smoothingTime, float maxSpeed)
    {
        if (float.IsNaN(target) || float.IsInfinity(target)) target = 0f;
        if (deltaTime <= 0f) return previous;
        float blend = smoothingTime > 0f ? 1f - Mathf.Exp(-deltaTime / smoothingTime) : 1f;
        return Mathf.MoveTowards(previous, Mathf.Lerp(previous, target, blend), Mathf.Max(0f, maxSpeed) * deltaTime);
    }

    public static Vector3 CalculateShipTilt(Quaternion rotation, Vector3 angularVelocity,
        float waveGain, float turnGain, float turnLimit, float limit)
    {
        Vector3 localUp = Quaternion.Inverse(rotation) * Vector3.up;
        float pitch = -Mathf.Atan2(localUp.z, localUp.y) * Mathf.Rad2Deg;
        float roll = Mathf.Atan2(localUp.x, localUp.y) * Mathf.Rad2Deg;
        float turn = -Vector3.Dot(angularVelocity, Vector3.up) * Mathf.Rad2Deg * Mathf.Max(0f, turnGain);
        turn = Mathf.Clamp(turn, -Mathf.Max(0f, turnLimit), Mathf.Max(0f, turnLimit));
        limit = Mathf.Clamp(limit, 0f, 15f);
        return new Vector3(Mathf.Clamp(pitch * waveGain, -limit, limit), 0f,
            Mathf.Clamp(roll * waveGain + turn, -limit, limit));
    }

    public static Vector3 FilterShipTilt(Vector3 previous, Vector3 target, float deltaTime,
        float smoothingTime, float maxSpeed)
    {
        if (deltaTime <= 0f) return new Vector3(previous.x, 0f, previous.z);
        float blend = smoothingTime > 0f ? 1f - Mathf.Exp(-deltaTime / smoothingTime) : 1f;
        float step = Mathf.Max(0f, maxSpeed) * deltaTime;
        return new Vector3(Mathf.MoveTowards(previous.x, Mathf.Lerp(previous.x, target.x, blend), step), 0f,
            Mathf.MoveTowards(previous.z, Mathf.Lerp(previous.z, target.z, blend), step));
    }

}
