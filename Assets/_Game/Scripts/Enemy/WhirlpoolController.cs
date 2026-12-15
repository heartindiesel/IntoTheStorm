using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class WhirlpoolController : MonoBehaviour
{
    public WaveSystem waveSystem;
    [Min(5f)] public float radius = 48f;
    [Min(0f)] public float depth = 7f;
    [Min(0f)] public float pullAcceleration = 8f;
    [Min(0f)] public float swirlAcceleration = 5.5f;
    [Min(0f)] public float outwardResistance = 1.2f;
    [Range(.1f, .9f)] public float dangerousCoreFraction = .45f;
    [Min(0f)] public float rollAcceleration = 9f;
    [Min(0f)] public float spinAcceleration = .35f;
    public float rotationSpeed = .35f;
    private WaveSystem registeredWater;
    private readonly Collider[] colliders = new Collider[96];
    private readonly HashSet<Rigidbody> affected = new();
    private Vector3 lastPosition;
    private Vector2 centreVelocity;

    public SeaDisturbance GetDisturbance() => new SeaDisturbance
    {
        whirlpool = true, centre = new Vector2(transform.position.x, transform.position.z),
        radius = Mathf.Max(5f, radius), amplitude = -Mathf.Max(0f, depth), direction = centreVelocity,
        speed = 2f * rotationSpeed, phase = 2f * rotationSpeed * Time.time
    };

    private void OnEnable()
    {
        lastPosition = transform.position;
        centreVelocity = Vector2.zero;
        if (waveSystem == null) waveSystem = FindFirstObjectByType<WaveSystem>();
        registeredWater = waveSystem;
        if (registeredWater != null) registeredWater.RegisterWhirlpool(this);
    }

    public Vector3 GetAcceleration(Vector3 position, Vector3 velocity)
    {
        Vector3 offset = Vector3.ProjectOnPlane(position - transform.position, Vector3.up);
        float distance = offset.magnitude;
        if (distance < .01f || distance >= radius) return Vector3.zero;
        Vector3 outward = offset / distance;
        float strength = Mathf.SmoothStep(0f, 1f, 1f - distance / Mathf.Max(5f, radius));
        float core = Mathf.Clamp01(distance / 6f);
        float damping = Mathf.Clamp(Mathf.Max(0f, Vector3.Dot(velocity, outward)) * outwardResistance,
            0f, pullAcceleration);
        return (-outward * (pullAcceleration * core + damping) +
            Vector3.Cross(Vector3.up, outward) * swirlAcceleration * core * Mathf.Sign(rotationSpeed)) * strength;
    }

    public Vector3 GetAngularAcceleration(Vector3 position, Vector3 angularVelocity)
    {
        Vector3 offset = Vector3.ProjectOnPlane(position - transform.position, Vector3.up);
        float distance = offset.magnitude;
        float coreRadius = Mathf.Max(5f, radius) * Mathf.Clamp(dangerousCoreFraction, .1f, .9f);
        if (distance < .01f || distance >= coreRadius) return Vector3.zero;
        float strength = Mathf.SmoothStep(0f, 1f, 1f - distance / coreRadius) * Mathf.Clamp01(distance / 3f);
        Vector3 tiltAxis = Vector3.Cross(offset / distance, Vector3.up);
        float roll = Mathf.Max(0f, rollAcceleration - Vector3.Dot(angularVelocity, tiltAxis) * 2f);
        float spin = Mathf.Max(0f, spinAcceleration - angularVelocity.y * Mathf.Sign(rotationSpeed) * .75f);
        return (tiltAxis * roll + Vector3.up * (spin * Mathf.Sign(rotationSpeed))) * strength;
    }

    private void FixedUpdate()
    {
        if (!GameManager.CanPlay || waveSystem == null) return;
        Vector3 displacement = transform.position - lastPosition;
        centreVelocity = new Vector2(displacement.x, displacement.z) / Time.fixedDeltaTime;
        lastPosition = transform.position;
        affected.Clear();
        Vector3 centre = transform.position;
        centre.y = waveSystem.waterLevel;
        int count = Physics.OverlapSphereNonAlloc(centre, Mathf.Max(5f, radius), colliders, ~0, QueryTriggerInteraction.Ignore);
        Collider[] candidates = count == colliders.Length ? Physics.OverlapSphere(centre, radius, ~0,
            QueryTriggerInteraction.Ignore) : colliders;
        if (candidates != colliders) count = candidates.Length;
        for (int i = 0; i < count; i++)
        {
            Rigidbody body = candidates[i].attachedRigidbody;
            if (!SeaHazardVisuals.IsShip(body) || !affected.Add(body)) continue;
            if (Mathf.Abs(body.worldCenterOfMass.y - waveSystem.GetHeight(body.worldCenterOfMass)) > 8f) continue;
            body.AddForce(GetAcceleration(body.worldCenterOfMass, body.linearVelocity), ForceMode.Acceleration);
            body.AddTorque(GetAngularAcceleration(body.worldCenterOfMass, body.angularVelocity), ForceMode.Acceleration);
        }
    }

    private void OnDisable()
    {
        if (registeredWater != null) registeredWater.UnregisterWhirlpool(this);
        registeredWater = null;
    }
}
