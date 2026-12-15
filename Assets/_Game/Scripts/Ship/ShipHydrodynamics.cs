using UnityEngine;

[System.Serializable]
public class ShipHydrodynamics
{
    [Min(0.05f)] public float engineResponseTime = 1.4f;
    [Min(0.05f)] public float rudderResponseTime = 0.65f;
    [Min(0f)] public float lateralResistance = 1.2f;
    [Min(0f)] public float lateralQuadraticResistance = 0.25f;
    [Min(0f)] public float yawResistance = 1.5f;
    [Min(0f)] public float rollPitchResistance = 1.8f;

    public float EngineInput { get; private set; }
    public float RudderInput { get; private set; }

    private BuoyancyPoint[] points;

    public void Initialize(Rigidbody body)
    {
        points = body.GetComponentsInChildren<BuoyancyPoint>();
        EngineInput = 0f;
        RudderInput = 0f;
    }

    public void Step(Rigidbody body, float throttle, float steering, float thrust,
        float maxSpeed, float reverseSpeed, float steeringForce, float minTurningSpeed, float deltaTime)
    {
        deltaTime = Mathf.Max(0.0001f, deltaTime);
        EngineInput = Mathf.MoveTowards(EngineInput, Mathf.Clamp(throttle, -1f, 1f),
            deltaTime / Mathf.Max(0.05f, engineResponseTime));
        RudderInput = Mathf.MoveTowards(RudderInput, Mathf.Clamp(steering, -1f, 1f),
            deltaTime / Mathf.Max(0.05f, rudderResponseTime));

        float immersion = GetImmersion(body);
        if (immersion <= 0f)
            return;

        Vector3 forward = Vector3.ProjectOnPlane(body.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f)
            return;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        float forwardSpeed = Vector3.Dot(body.linearVelocity, forward);
        float sideSpeed = Vector3.Dot(body.linearVelocity, right);
        float speedLimit = Mathf.Max(0.1f, maxSpeed);
        float reverseRatio = Mathf.Clamp(reverseSpeed / speedLimit, 0f, 1f);
        float engineForce = Mathf.Max(0f, thrust) * EngineInput;
        engineForce *= Mathf.Clamp01(Vector3.Dot(body.transform.up, Vector3.up) * 2f);
        if (EngineInput < 0f && forwardSpeed <= 0f)
            engineForce *= reverseRatio * reverseRatio;

        float drag = Mathf.Max(0f, thrust) / (speedLimit * speedLimit);
        body.AddForce(forward * (engineForce - drag * forwardSpeed * Mathf.Abs(forwardSpeed)) * immersion);
        float sideDrag = sideSpeed * (lateralResistance + lateralQuadraticResistance * Mathf.Abs(sideSpeed));
        sideDrag = Mathf.Clamp(sideDrag, -Mathf.Abs(sideSpeed) / deltaTime, Mathf.Abs(sideSpeed) / deltaTime);
        body.AddForce(-right * sideDrag * body.mass * immersion);

        float rudderFlow = Mathf.InverseLerp(Mathf.Max(0f, minTurningSpeed), 5f, Mathf.Abs(forwardSpeed));
        float upright = Mathf.Clamp01(Vector3.Dot(body.transform.up, Vector3.up));
        body.AddTorque(Vector3.up * (RudderInput * steeringForce * rudderFlow
            * Mathf.Sign(forwardSpeed) * upright * immersion));
        float yawRate = Vector3.Dot(body.angularVelocity, Vector3.up);
        body.AddTorque(-Vector3.up * yawRate * Mathf.Min(yawResistance * immersion, 1f / deltaTime),
            ForceMode.Acceleration);
        Vector3 rockingVelocity = Vector3.ProjectOnPlane(body.angularVelocity, Vector3.up);
        body.AddTorque(-rockingVelocity * Mathf.Min(rollPitchResistance * immersion, 1f / deltaTime),
            ForceMode.Acceleration);
    }

    private float GetImmersion(Rigidbody body)
    {
        if (points == null)
            Initialize(body);
        if (points.Length == 0)
            return 1f;

        float support = 0f;
        foreach (BuoyancyPoint point in points)
        {
            if (point == null || !point.isActiveAndEnabled || point.waveSystem == null || point.ship != body)
                continue;
            float depth = point.waveSystem.GetHeight(point.transform.position) - point.transform.position.y;
            support += point.buoyancyForce * Mathf.Clamp01(depth / Mathf.Max(0.01f, point.maxDepth));
        }
        return Mathf.Clamp01(support / Mathf.Max(1f, body.mass * Physics.gravity.magnitude));
    }
}
