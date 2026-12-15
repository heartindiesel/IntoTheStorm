using UnityEngine;

/// <summary>Reusable force field for enemies and obstacles; requires no collider.</summary>
[DisallowMultipleComponent]
public class HazardController : MonoBehaviour
{
    [Header("Target")]
    [Tooltip("Optional. If empty, finds the player boat automatically. Never assign the VR camera.")]
    public Rigidbody target;

    [Header("Area (world metres)")]
    [Min(0.1f)] public float attractionRadius = 35f;
    [Tooltip("Radius of the updraft core. Lift fades smoothly out to twice this radius.")]
    [Min(0f)] public float launchRadius = 7f;
    [Min(0f)] public float heightAbove = 35f;
    [Min(0f)] public float depthBelow = 8f;

    [Header("Attraction (metres per second squared)")]
    [Min(0f)] public float pullAcceleration = 18f;
    [Tooltip("Signed orbit acceleration. Zero disables swirling; negative reverses it.")]
    public float swirlAcceleration = 3f;
    [Min(0f)] public float swirlSpeed = 8f;
    [Tooltip("Damps radial motion so the boat spirals inward instead of shooting through the centre.")]
    [Min(0f)] public float radialDamping = 0.7f;

    [Header("Launch (metres per second)")]
    [Min(0f)] public float launchUpSpeed = 10f;
    [Min(0f)] public float launchOutSpeed = 12f;
    [Min(0f)] public float liftAcceleration = 35f;
    [Min(0.1f)] public float releaseHeight = 12f;
    [Min(0.1f)] public float maxCaptureTime = 4f;
    [Min(0.1f)] public float releaseTime = 1.5f;
    [Tooltip("No attraction or launch during this interval after a launch.")]
    [Min(0f)] public float recoveryTime = 3f;

    [Header("Roaming")]
    public bool roamingEnabled;
    [Min(0f)] public float movementSpeed = 4f;
    [Min(0f)] public float turnSpeed = 45f;
    [Min(0.1f)] public float minimumDirectionTime = 8f;
    [Min(0.1f)] public float maximumDirectionTime = 16f;

    private System.Random movementRandom;
    private Vector2 movementExtents;
    private Vector3 movementDirection;
    private Vector3 movementDestination;
    private float directionRemaining;

    private float nextTargetSearch;
    private float recoveryRemaining;
    private float releaseRemaining;
    private float captureTime;
    private bool captured;

    public void ConfigureRoaming(Vector2 mapSize, int movementSeed)
    {
        movementRandom = new System.Random(movementSeed);
        movementExtents = new Vector2(
            Mathf.Max(0f, Mathf.Abs(mapSize.x) * 0.5f - attractionRadius),
            Mathf.Max(0f, Mathf.Abs(mapSize.y) * 0.5f - attractionRadius));
        movementDirection = Vector3.zero;
        directionRemaining = 0f;
    }

    private void Start()
    {
        if (!roamingEnabled || movementRandom != null)
            return;
        MapGenerator map = FindFirstObjectByType<MapGenerator>();
        if (map != null && map.gameObject.scene == gameObject.scene)
            ConfigureRoaming(map.mapSize, map.seed ^ GetInstanceID());
    }

    private void MoveRoaming(float deltaTime)
    {
        if (!roamingEnabled || movementRandom == null || movementSpeed <= 0f || deltaTime <= 0f)
            return;

        Vector3 position = transform.position;
        Vector3 offset = movementDestination - position;
        offset.y = 0f;
        directionRemaining -= deltaTime;
        if (directionRemaining <= 0f || offset.sqrMagnitude <= movementSpeed * movementSpeed * deltaTime * deltaTime)
        {
            float angle = (float)movementRandom.NextDouble() * Mathf.PI * 2f;
            float distance = movementSpeed * Mathf.Lerp(minimumDirectionTime, maximumDirectionTime,
                (float)movementRandom.NextDouble());
            movementDestination = position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * distance;
            movementDestination.x = Mathf.Clamp(movementDestination.x, -movementExtents.x, movementExtents.x);
            movementDestination.z = Mathf.Clamp(movementDestination.z, -movementExtents.y, movementExtents.y);
            directionRemaining = Mathf.Lerp(minimumDirectionTime, maximumDirectionTime,
                (float)movementRandom.NextDouble());
            offset = movementDestination - position;
            offset.y = 0f;
        }

        if (offset.sqrMagnitude < 0.0001f)
            return;
        Vector3 desiredDirection = offset.normalized;
        movementDirection = movementDirection.sqrMagnitude < 0.0001f ? desiredDirection :
            Vector3.RotateTowards(movementDirection, desiredDirection, turnSpeed * Mathf.Deg2Rad * deltaTime, 0f);
        position += movementDirection * Mathf.Min(movementSpeed * deltaTime, offset.magnitude);
        position.x = Mathf.Clamp(position.x, -movementExtents.x, movementExtents.x);
        position.z = Mathf.Clamp(position.z, -movementExtents.y, movementExtents.y);
        transform.position = position;
    }

    private void OnEnable()
    {
        nextTargetSearch = 0f;
        recoveryRemaining = 0f;
        releaseRemaining = 0f;
        captureTime = 0f;
        captured = false;
    }

    private void FixedUpdate()
    {
        if (!GameManager.CanPlay)
            return;

        MoveRoaming(Time.fixedDeltaTime);
        recoveryRemaining = Mathf.Max(0f, recoveryRemaining - Time.fixedDeltaTime);

        if (target == null && Time.time >= nextTargetSearch)
        {
            nextTargetSearch = Time.time + 1f;
            ShipController player = FindFirstObjectByType<ShipController>();
            if (player != null)
                target = player.rb != null ? player.rb : player.GetComponent<Rigidbody>();
        }

        if (target == null || target.isKinematic || !target.gameObject.activeInHierarchy)
            return;

        Vector3 offset = target.worldCenterOfMass - transform.position;
        Vector3 radial = Vector3.ProjectOnPlane(offset, Vector3.up);
        float distance = radial.magnitude;
        float coreRadius = Mathf.Min(launchRadius, attractionRadius);
        bool inArea = offset.y >= -depthBelow && offset.y <= heightAbove && distance < attractionRadius;
        Vector3 outward = distance > 0.001f ? radial / distance :
            Vector3.ProjectOnPlane(target.transform.forward, Vector3.up).normalized;
        if (outward.sqrMagnitude < 0.01f) outward = Vector3.right;
        Vector3 velocity = target.linearVelocity;
        float radialSpeed = Vector3.Dot(velocity, outward);

        // Accelerate outward over several physics steps, then let gravity return the boat to water.
        if (releaseRemaining > 0f)
        {
            releaseRemaining = Mathf.Max(0f, releaseRemaining - Time.fixedDeltaTime);
            float ejection = Mathf.Clamp((launchOutSpeed - radialSpeed) * 2f, 0f, pullAcceleration);
            target.AddForce(outward * ejection, ForceMode.Acceleration);
            return;
        }

        if (!inArea || recoveryRemaining > 0f)
        {
            captured = false;
            captureTime = 0f;
            return;
        }

        if (coreRadius > 0f && distance <= coreRadius)
            captured = true;
        if (captured)
        {
            captureTime += Time.fixedDeltaTime;
            if (offset.y >= releaseHeight || captureTime >= maxCaptureTime)
            {
                captured = false;
                captureTime = 0f;
                releaseRemaining = releaseTime;
                recoveryRemaining = releaseTime + recoveryTime;
                return;
            }
        }

        float strength = Mathf.SmoothStep(0f, 1f, 1f - distance / Mathf.Max(0.1f, attractionRadius));
        Vector3 tangent = Vector3.Cross(Vector3.up, outward);
        // The vortex slows at its axis (solid-body core), avoiding an endless tight orbit.
        float coreBlend = Mathf.Clamp01(distance / Mathf.Max(0.1f, coreRadius));
        float spinSpeed = Mathf.Sign(swirlAcceleration) * swirlSpeed * coreBlend;
        float spinForce = Mathf.Clamp((spinSpeed - Vector3.Dot(velocity, tangent)) * Mathf.Abs(swirlAcceleration),
            -Mathf.Abs(swirlAcceleration) * swirlSpeed, Mathf.Abs(swirlAcceleration) * swirlSpeed);
        float inward = -pullAcceleration * coreBlend - radialSpeed * radialDamping;
        Vector3 acceleration = (outward * inward + tangent * spinForce) * strength;
        if (coreRadius > 0f)
        {
            float liftBlend = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(coreRadius, coreRadius * 2f, distance));
            float lift = Mathf.Clamp((launchUpSpeed - velocity.y) * 2f - Physics.gravity.y, 0f, liftAcceleration);
            acceleration += Vector3.up * lift * liftBlend;
        }
        target.AddForce(acceleration, ForceMode.Acceleration);
    }

    private void OnValidate()
    {
        attractionRadius = Mathf.Max(0.1f, attractionRadius);
        launchRadius = Mathf.Clamp(launchRadius, 0f, attractionRadius);
        heightAbove = Mathf.Max(0f, heightAbove);
        depthBelow = Mathf.Max(0f, depthBelow);
        pullAcceleration = Mathf.Max(0f, pullAcceleration);
        launchUpSpeed = Mathf.Max(0f, launchUpSpeed);
        launchOutSpeed = Mathf.Max(0f, launchOutSpeed);
        recoveryTime = Mathf.Max(0f, recoveryTime);
        swirlSpeed = Mathf.Max(0f, swirlSpeed);
        radialDamping = Mathf.Max(0f, radialDamping);
        liftAcceleration = Mathf.Max(0f, liftAcceleration);
        releaseHeight = Mathf.Clamp(releaseHeight, 0.1f, Mathf.Max(0.1f, heightAbove));
        maxCaptureTime = Mathf.Max(0.1f, maxCaptureTime);
        releaseTime = Mathf.Max(0.1f, releaseTime);
        movementSpeed = Mathf.Max(0f, movementSpeed);
        turnSpeed = Mathf.Max(0f, turnSpeed);
        minimumDirectionTime = Mathf.Max(0.1f, minimumDirectionTime);
        maximumDirectionTime = Mathf.Max(minimumDirectionTime, maximumDirectionTime);
    }

    private void OnDrawGizmosSelected()
    {
        DrawArea(attractionRadius, new Color(0f, 0.75f, 1f, 0.8f));
        DrawArea(Mathf.Min(launchRadius, attractionRadius), new Color(1f, 0.5f, 0f, 0.8f));
    }

    private void DrawArea(float radius, Color color)
    {
        Gizmos.color = color;
        Vector3 bottom = transform.position - Vector3.up * depthBelow;
        Vector3 top = transform.position + Vector3.up * heightAbove;
        const int segments = 48;
        for (int i = 0; i < segments; i++)
        {
            float a = i * Mathf.PI * 2f / segments;
            float b = (i + 1) * Mathf.PI * 2f / segments;
            Vector3 start = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            Vector3 end = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b)) * radius;
            Gizmos.DrawLine(bottom + start, bottom + end);
            Gizmos.DrawLine(top + start, top + end);
            if (i % 12 == 0) Gizmos.DrawLine(bottom + start, top + start);
        }
    }
}
