using UnityEngine;

public class EnemyShipController : MonoBehaviour
{
    [Header("References")]
    public Rigidbody rb;

    [Header("Movement")]
    public float engineForce = 3000f;
    public float steeringForce = 1500f;

    [Header("Speed")]
    public float maxSpeed = 8f;
    public float reverseSpeed = 3f;

    [Header("Turning")]
    public float minTurningSpeed = 0.5f;

    [Header("Ramming")]
    public bool isRammer;
    [Min(0f)] public float impactDamageMultiplier = 1f;
    [Min(0f)] public float maxImpactDamage = 25f;

    [Header("Water Physics")]
    public ShipHydrodynamics hydrodynamics = new ShipHydrodynamics();

    [Header("Control Input")]
    [Range(-1f, 1f)]
    public float throttle;

    [Range(-1f, 1f)]
    public float steering;

    private void Awake()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody>();
        hydrodynamics.Initialize(rb);
    }

    private void FixedUpdate()
    {
        if (rb == null || !GameManager.CanPlay)
            return;
        hydrodynamics.Step(rb, throttle, steering, engineForce, maxSpeed, reverseSpeed,
            steeringForce, minTurningSpeed, Time.fixedDeltaTime);
    }
    public void SetInput(
        float newThrottle,
        float newSteering
    )
    {
        throttle =
            Mathf.Clamp(
                newThrottle,
                -1f,
                1f
            );

        steering =
            Mathf.Clamp(
                newSteering,
                -1f,
                1f
            );
    }
}
