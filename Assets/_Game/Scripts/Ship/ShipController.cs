using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(ShipCollisionDamage))]
public class ShipController : MonoBehaviour
{
    [Header("References")]
    public Rigidbody rb;
    public Transform steeringWheel;
    public Transform turningFin;

    [Header("Input")]
    public InputActionReference throttleAction;
    public InputActionReference steeringAction;

    [Header("Movement")]
    public float acceleration = 3000f;

    [Header("Speed")]
    public float maxSpeed = 8f;
    public float reverseSpeed = 3f;

    [Header("Turning")]
    public float steeringForce = 1500f;
    public float minTurningSpeed = 0.5f;

    [Header("Water Physics")]
    public ShipHydrodynamics hydrodynamics = new ShipHydrodynamics();

    [Header("Input Values")]
    [Range(-1f, 1f)]
    public float throttle;

    [Range(-1f, 1f)]
    public float steering;

    [Header("Steering Wheel")]
    public WheelAxis wheelAxis = WheelAxis.Z;
    [Min(0f)]
    public float maxWheelRotation = 450f;
    [Min(0f)]
    public float wheelRotationSpeed = 720f;
    public bool invertWheel = true;

    [Header("Turning Fin")]
    public WheelAxis finAxis = WheelAxis.Y;
    [Min(0f)]
    public float maxFinRotation = 30f;
    [Min(0f)]
    public float finRotationSpeed = 180f;
    public bool invertFin = false;

    public enum WheelAxis
    {
        X,
        Y,
        Z
    }

    private Quaternion initialWheelRotation;
    private Quaternion initialFinRotation;

    private float currentWheelAngle;
    private float currentFinAngle;
    private InputAction throttleInput;
    private InputAction steeringInput;
    private ShipAbilityController abilities;

    private void Awake()
    {
        abilities = GetComponent<ShipAbilityController>();
        if (rb == null)
            rb = GetComponent<Rigidbody>();

        hydrodynamics.Initialize(rb);

        if (steeringWheel != null)
            initialWheelRotation = steeringWheel.localRotation;

        if (turningFin != null)
            initialFinRotation = turningFin.localRotation;
    }

    private void OnEnable()
    {
        throttleInput = GameInputActions.Acquire(throttleAction);
        steeringInput = GameInputActions.Acquire(steeringAction);
    }

    private void OnDisable()
    {
        GameInputActions.Release(throttleInput);
        GameInputActions.Release(steeringInput);
        throttleInput = steeringInput = null;
    }

    private void Update()
    {
        if (!GameManager.CanPlay)
        {
            throttle = 0f;
            steering = 0f;
            return;
        }
        if (throttleAction != null)
            throttle = throttleAction.action.ReadValue<float>();

        if (steeringInput != null)
            steering = steeringInput.ReadValue<float>();

        UpdateSteeringWheel();
        UpdateTurningFin();
    }

    private void FixedUpdate()
    {
        if (rb == null || !GameManager.CanPlay)
            return;

        float boost = abilities != null ? abilities.BoostStrength : 0f;
        hydrodynamics.Step(rb, throttle, steering, acceleration * (1f + boost * 0.7f),
            maxSpeed * (1f + boost * 0.35f), reverseSpeed,
            steeringForce, minTurningSpeed, Time.fixedDeltaTime);
    }

    private void UpdateSteeringWheel()
    {
        if (steeringWheel == null)
            return;

        float wheelInput =
            invertWheel ? -steering : steering;

        float targetAngle =
            wheelInput * maxWheelRotation;

        currentWheelAngle =
            Mathf.MoveTowards(
                currentWheelAngle,
                targetAngle,
                wheelRotationSpeed * Time.deltaTime
            );

        Vector3 rotationAxis =
            GetAxis(wheelAxis);

        Quaternion wheelRotation =
            Quaternion.AngleAxis(
                currentWheelAngle,
                rotationAxis
            );

        steeringWheel.localRotation =
            initialWheelRotation *
            wheelRotation;
    }

    private void UpdateTurningFin()
    {
        if (turningFin == null)
            return;

        float finInput =
            invertFin ? -hydrodynamics.RudderInput : hydrodynamics.RudderInput;

        float targetAngle =
            finInput * maxFinRotation;

        currentFinAngle =
            Mathf.MoveTowards(
                currentFinAngle,
                targetAngle,
                finRotationSpeed * Time.deltaTime
            );

        Vector3 rotationAxis =
            GetAxis(finAxis);

        Quaternion finRotation =
            Quaternion.AngleAxis(
                currentFinAngle,
                rotationAxis
            );

        turningFin.localRotation =
            initialFinRotation *
            finRotation;
    }

    private Vector3 GetAxis(WheelAxis axis)
    {
        switch (axis)
        {
            case WheelAxis.X:
                return Vector3.right;

            case WheelAxis.Y:
                return Vector3.up;

            case WheelAxis.Z:
                return Vector3.forward;

            default:
                return Vector3.forward;
        }
    }

    public void ModifyMaxSpeed(float value, bool percentage)
    {
        maxSpeed = percentage
            ? maxSpeed * (1f + value / 100f)
            : maxSpeed + value;
    }

    public void ModifyReverseSpeed(float value, bool percentage)
    {
        reverseSpeed = percentage
            ? reverseSpeed * (1f + value / 100f)
            : reverseSpeed + value;
    }

    public void ModifyAcceleration(float value, bool percentage)
    {
        acceleration = percentage
            ? acceleration * (1f + value / 100f)
            : acceleration + value;
    }

    public void ModifySteeringForce(float value, bool percentage)
    {
        steeringForce = percentage
            ? steeringForce * (1f + value / 100f)
            : steeringForce + value;
    }
}
