using UnityEngine;

public class BuoyancyPoint : MonoBehaviour
{
    [Header("References")]
    public Rigidbody ship;
    public WaveSystem waveSystem;

    [Header("Buoyancy")]
    public float buoyancyForce = 2500f;
    public float maxDepth = 1f;

    [Header("Water Drag")]
    public float waterDrag = 3f;

    [Range(0f, 1.5f)]
    public float dampingRatio = 0.8f;

    private float supportedMass;

    private void Start()
    {
        if (ship != null)
            supportedMass = ship.mass / Mathf.Max(1, ship.GetComponentsInChildren<BuoyancyPoint>().Length);
    }

    private void FixedUpdate()
    {
        if (ship == null || waveSystem == null)
            return;

        waveSystem.GetSurfaceMotion(transform.position, out float waterHeight, out float surfaceVelocity);

        float depth =
            waterHeight - transform.position.y;

        if (depth <= 0f)
            return;

        float submersion =
            Mathf.Clamp01(depth / Mathf.Max(0.01f, maxDepth));

        Vector3 velocity = ship.GetPointVelocity(transform.position);
        float spring = Mathf.Max(0f, buoyancyForce) / Mathf.Max(0.01f, maxDepth);
        float damping = 2f * dampingRatio * Mathf.Sqrt(spring * supportedMass);
        float lift = buoyancyForce * submersion - (velocity.y - surfaceVelocity) * damping * submersion;
        lift = Mathf.Clamp(lift, 0f, Mathf.Max(0f, buoyancyForce) * 2f);

        Vector3 buoyancy =
            Vector3.up *
            lift;

        ship.AddForceAtPosition(
            buoyancy,
            transform.position,
            ForceMode.Force
        );

        Vector3 resistance =
            -Vector3.ProjectOnPlane(velocity, Vector3.up) *
            waterDrag *
            submersion;

        ship.AddForceAtPosition(
            resistance,
            transform.position,
            ForceMode.Force
        );
    }
}
