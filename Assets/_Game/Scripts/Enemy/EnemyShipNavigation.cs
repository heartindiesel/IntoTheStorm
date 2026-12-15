using UnityEngine;

public class EnemyShipNavigation : MonoBehaviour
{
    [Header("References")]
    public EnemyShipController ship;
    public Transform target;

    [Header("Follow")]
    public float desiredDistance = 40f;
    [Header("Ramming")]
    [Min(0f)] public float ramLeadTime = 0.6f;
    [Min(0.1f)] public float ramRecoveryTime = 3f;
    [Min(1f)] public float ramRecoveryDistance = 25f;
    private float recoveryRemaining;
    private Vector3 recoveryDestination;
    private readonly RaycastHit[] obstacleHits = new RaycastHit[24];

    [Header("Obstacle Avoidance")]
    public Transform rayOrigin;
    public LayerMask obstacleMask;

    [Min(3)]
    public int rayCount = 5;

    [Min(1f)]
    public float rayLength = 25f;

    [Range(10f, 180f)]
    public float raySpreadAngle = 90f;

    [Min(1f)]
    public float slowDownDistance = 10f;

    public bool showRays = true;

    private void Update()
    {
        if (ship == null || target == null || !GameManager.CanPlay)
            return;

        Vector3 direction = target.position - transform.position;
        bool recovering = false;
        if (ship.isRammer)
        {
            recoveryRemaining = Mathf.Max(0f, recoveryRemaining - Time.deltaTime);
            recovering = recoveryRemaining > 0f;
            Rigidbody targetBody = target.GetComponentInParent<Rigidbody>();
            Vector3 destination = recovering ? recoveryDestination :
                target.position + (targetBody != null ? targetBody.linearVelocity * ramLeadTime : Vector3.zero);
            direction = destination - transform.position;
            if (recovering)
                direction = -direction;
        }
        direction.y = 0f;

        float distance = direction.magnitude;

        float targetAngle = Vector3.SignedAngle(
            transform.forward,
            direction,
            Vector3.up
        );

        float steering = Mathf.Clamp(
            targetAngle / 45f,
            -1f,
            1f
        );

        float throttle;

        if (distance > desiredDistance + 10f)
            throttle = 1f;
        else if (distance < desiredDistance - 10f)
            throttle = -0.5f;
        else
            throttle = 0.3f;

        if (ship.isRammer)
            if (recovering)
                throttle = -0.65f;
            else
                throttle = Mathf.Abs(targetAngle) > 100f ? 0.35f : 1f;

        if (TryAvoidObstacle(
            out float avoidSteering,
            out float closestObstacleDistance,
            out float danger
        ))
        {

            float avoidanceWeight = Mathf.Lerp(
                0.4f,
                1f,
                danger
            );

            steering = Mathf.Lerp(
                steering,
                avoidSteering,
                avoidanceWeight
            );


            float safeThrottle = Mathf.Lerp(
                -0.4f,
                0.4f,
                Mathf.InverseLerp(
                    0f,
                    slowDownDistance,
                    closestObstacleDistance
                )
            );

            throttle = Mathf.Min(throttle, safeThrottle);
        }

        if (ship.rb != null && Vector3.Dot(ship.rb.linearVelocity, transform.forward) < -0.5f)
            steering = -steering;
        ship.SetInput(throttle, steering);
    }

    private bool TryAvoidObstacle(
        out float avoidanceSteering,
        out float closestDistance,
        out float danger
    )
    {
        avoidanceSteering = 0f;
        closestDistance = rayLength;
        danger = 0f;

        int actualRayCount = Mathf.Max(3, rayCount);

        Vector3 origin = rayOrigin != null
            ? rayOrigin.position
            : transform.position
                + transform.up * 0.5f
                + transform.forward * 1.5f;

        float leftSafety = 0f;
        float rightSafety = 0f;
        int leftRayCount = 0;
        int rightRayCount = 0;

        float steeringAwayFromHits = 0f;
        bool foundObstacle = false;
        bool centerRayHit = false;
        Rigidbody targetBody = target != null ? target.GetComponentInParent<Rigidbody>() : null;

        for (int i = 0; i < actualRayCount; i++)
        {
            float percent = i / (float)(actualRayCount - 1);

            float rayAngle = Mathf.Lerp(
                -raySpreadAngle * 0.5f,
                raySpreadAngle * 0.5f,
                percent
            );

            Vector3 rayDirection =
                Quaternion.AngleAxis(rayAngle, Vector3.up) *
                transform.forward;

            int hitCount = Physics.RaycastNonAlloc(
                origin,
                rayDirection,
                obstacleHits,
                rayLength,
                obstacleMask,
                QueryTriggerInteraction.Ignore
            );
            bool hitSomething = false;
            RaycastHit hit = default;
            for (int h = 0; h < hitCount; h++)
            {
                Transform hitTransform = obstacleHits[h].collider.transform;
                if (hitTransform.IsChildOf(ship.transform) ||
                    (ship.isRammer && target != null &&
                     (hitTransform.IsChildOf(target) ||
                      (targetBody != null && obstacleHits[h].rigidbody == targetBody))))
                    continue;
                if (!hitSomething || obstacleHits[h].distance < hit.distance)
                {
                    hit = obstacleHits[h];
                    hitSomething = true;
                }
            }

            if (showRays)
            {
                Debug.DrawRay(
                    origin,
                    rayDirection * rayLength,
                    hitSomething ? Color.red : Color.green
                );
            }

            float freeSpace = hitSomething
                ? hit.distance / rayLength
                : 1f;

            if (rayAngle < -0.01f)
            {
                leftSafety += freeSpace;
                leftRayCount++;
            }
            else if (rayAngle > 0.01f)
            {
                rightSafety += freeSpace;
                rightRayCount++;
            }

            if (!hitSomething)
                continue;

            foundObstacle = true;

            float hitDanger = 1f - freeSpace;

            danger = Mathf.Max(danger, hitDanger);
            closestDistance = Mathf.Min(
                closestDistance,
                hit.distance
            );



            if (rayAngle < -0.01f)
                steeringAwayFromHits += hitDanger;
            else if (rayAngle > 0.01f)
                steeringAwayFromHits -= hitDanger;
            else
                centerRayHit = true;
        }

        if (!foundObstacle)
            return false;

        float leftAverageSafety = leftRayCount > 0
            ? leftSafety / leftRayCount
            : 0f;

        float rightAverageSafety = rightRayCount > 0
            ? rightSafety / rightRayCount
            : 0f;



        if (centerRayHit)
        {
            if (leftAverageSafety > rightAverageSafety)
                steeringAwayFromHits -= 1f;
            else
                steeringAwayFromHits += 1f;
        }

        avoidanceSteering = Mathf.Clamp(
            steeringAwayFromHits,
            -1f,
            1f
        );



        if (Mathf.Abs(avoidanceSteering) < 0.01f)
            avoidanceSteering = 1f;

        return true;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (ship == null || !ship.isRammer || target == null || !GameManager.CanPlay || recoveryRemaining > 0f)
            return;
        Rigidbody targetBody = target.GetComponentInParent<Rigidbody>();
        if (!collision.collider.transform.IsChildOf(target) &&
            (targetBody == null || collision.rigidbody != targetBody))
            return;
        recoveryRemaining = Mathf.Max(0.1f, ramRecoveryTime);
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        recoveryDestination = transform.position + (-forward + right * 0.5f) * Mathf.Max(1f, ramRecoveryDistance);
    }

    private void OnDisable()
    {
        recoveryRemaining = 0f;
        if (ship != null)
            ship.SetInput(0f, 0f);
    }

    private void OnDrawGizmos()
    {
        if (!showRays)
            return;

        int actualRayCount = Mathf.Max(3, rayCount);

        Vector3 origin = rayOrigin != null
            ? rayOrigin.position
            : transform.position
                + transform.up * 0.5f
                + transform.forward * 1.5f;

        Gizmos.color = Color.yellow;

        for (int i = 0; i < actualRayCount; i++)
        {
            float percent = i / (float)(actualRayCount - 1);

            float rayAngle = Mathf.Lerp(
                -raySpreadAngle * 0.5f,
                raySpreadAngle * 0.5f,
                percent
            );

            Vector3 rayDirection =
                Quaternion.AngleAxis(rayAngle, Vector3.up) *
                transform.forward;

            Gizmos.DrawLine(
                origin,
                origin + rayDirection * rayLength
            );
        }
    }
}
