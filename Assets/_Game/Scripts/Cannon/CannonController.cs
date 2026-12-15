using UnityEngine;

public class CannonController : MonoBehaviour
{
    [Header("References")]
    public Transform yawPivot;
    public Transform pitchPivot;
    public Transform muzzle;
    public GameObject projectilePrefab;

    [Header("Aiming")]
    public float yawSpeed = 60f;
    public float pitchSpeed = 40f;

    public float minYaw = -90f;
    public float maxYaw = 90f;

    public float minPitch = -10f;
    public float maxPitch = 70f;
    [Min(0f)] public float aimTolerance = 1f;

    [Header("Projectile")]
    public float projectileSpeed = 30f;
    [Min(0f)] public float damageMultiplier = 1f;
    [Min(0f)] public float explosionRadiusMultiplier = 1f;
    [Range(0f, 0.5f)] public float criticalChance;
    [Range(0f, 0.35f)] public float lifeSteal;

    [Header("Fire")]
    public float reloadTime = 2f;

    [Header("Audio")]
    public GameSoundEffect fireSound = new();

    [Header("Trajectory")]
    public LineRenderer trajectoryLine;
    public int trajectoryPoints = 40;
    public float trajectoryStep = 0.1f;
    public LayerMask trajectoryCollisionMask;

    [Header("Debug")]
    public bool showGizmos = true;
    public float gizmoLength = 10f;

    [HideInInspector]
    public Vector3 ballisticAimDirection;

    [HideInInspector]
    public Vector3 ballisticPredictedPosition;

    private float currentYaw;
    private float currentPitch;
    private float nextFireTime;

    private Quaternion yawInitialRotation;
    private Quaternion pitchInitialRotation;

    private void Awake()
    {
        if (yawPivot != null)
            yawInitialRotation = yawPivot.localRotation;

        if (pitchPivot != null)
            pitchInitialRotation = pitchPivot.localRotation;
    }

    public void Aim(float yawInput, float pitchInput)
    {
        if (!GameManager.CanPlay)
            return;
        currentYaw += yawInput * yawSpeed * Time.deltaTime;
        currentPitch += pitchInput * pitchSpeed * Time.deltaTime;

        currentYaw = Mathf.Clamp(currentYaw, minYaw, maxYaw);
        currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);

        UpdateRotation();
    }

    public bool TryGetBallisticAim(Vector3 targetPosition, Vector3 targetVelocity,
        out Vector3 ballisticDirection, out Vector3 predictedPosition)
    {
        ballisticDirection = Vector3.zero;
        predictedPosition = targetPosition;
        if (projectileSpeed <= 0f || muzzle == null) return false;

        Vector3 shooterPosition = muzzle.position;
        Vector3 gravity = Physics.gravity;
        float gravityMagnitude = gravity.magnitude;
        if (gravityMagnitude <= 0.001f) return false;

        Vector3 up = -gravity.normalized;
        float speed = projectileSpeed;
        float speedSquared = speed * speed;
        const int leadIterations = 8;
        for (int iteration = 0; iteration <= leadIterations; iteration++)
        {
            Vector3 displacement = predictedPosition - shooterPosition;
            Vector3 horizontal = displacement - Vector3.Project(displacement, up);
            float horizontalDistance = horizontal.magnitude;
            float verticalDistance = Vector3.Dot(displacement, up);
            if (horizontalDistance < 0.01f) return false;

            float discriminant = speedSquared * speedSquared - gravityMagnitude *
                (gravityMagnitude * horizontalDistance * horizontalDistance + 2f * verticalDistance * speedSquared);
            if (discriminant < 0f) return false;

            float tanAngle = (speedSquared - Mathf.Sqrt(discriminant)) / (gravityMagnitude * horizontalDistance);
            float angle = Mathf.Atan(tanAngle);
            float angleCosine = Mathf.Cos(angle);

            // После восьми уточнений упреждения направляем пушку в итоговую точку.
            if (iteration == leadIterations)
            {
                ballisticDirection = horizontal.normalized * angleCosine + up * Mathf.Sin(angle);
                ballisticDirection.Normalize();
                break;
            }

            float horizontalSpeed = speed * angleCosine;
            if (horizontalSpeed <= 0.001f) return false;
            float flightTime = horizontalDistance / horizontalSpeed;
            if (flightTime <= 0f || flightTime > 10f) return false;

            predictedPosition = targetPosition + targetVelocity * flightTime;
        }
        return true;
    }

    public bool AimAtBallisticTarget(Vector3 targetPosition, Vector3 targetVelocity)
    {
        if (!GameManager.CanPlay || yawPivot == null || pitchPivot == null ||
            !TryGetBallisticAim(targetPosition, targetVelocity, out Vector3 ballisticDirection, out Vector3 predictedPosition))
            return false;

        Vector3 up = -Physics.gravity.normalized;
        ballisticAimDirection = ballisticDirection;
        ballisticPredictedPosition = predictedPosition;

        Vector3 flatDirection = Vector3.ProjectOnPlane(ballisticDirection, up);
        if (flatDirection.sqrMagnitude < 0.001f) return false;

        Quaternion yawParentRotation = yawPivot.parent != null ? yawPivot.parent.rotation : Quaternion.identity;
        Quaternion yawBaseRotation = yawParentRotation * yawInitialRotation;
        Vector3 yawLocalAim = Quaternion.Inverse(yawBaseRotation) * ballisticDirection;
        float targetYaw = Mathf.Atan2(yawLocalAim.x, yawLocalAim.z) * Mathf.Rad2Deg;
        currentYaw = Mathf.MoveTowards(currentYaw, targetYaw, yawSpeed * Time.deltaTime);
        currentYaw = Mathf.Clamp(currentYaw, minYaw, maxYaw);
        UpdateRotation();

        Quaternion pitchParentRotation = pitchPivot.parent != null ? pitchPivot.parent.rotation : Quaternion.identity;
        Quaternion pitchBaseRotation = pitchParentRotation * pitchInitialRotation;
        Vector3 localAim = Quaternion.Inverse(pitchBaseRotation) * ballisticDirection;
        float targetPitch = -Mathf.Atan2(localAim.y, localAim.z) * Mathf.Rad2Deg;
        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
        currentPitch = Mathf.MoveTowards(currentPitch, targetPitch, pitchSpeed * Time.deltaTime);
        UpdateRotation();

        return Vector3.Angle(muzzle.forward, ballisticDirection) <= aimTolerance;
    }

    public void AssistAim(Vector3 direction, float strength, float maxDegreesPerSecond, float deltaTime)
    {
        if (!GameManager.CanPlay || muzzle == null || yawPivot == null || pitchPivot == null ||
            direction.sqrMagnitude < 0.001f || deltaTime <= 0f || strength <= 0f)
            return;
        float blend = 1f - Mathf.Exp(-6f * Mathf.Clamp01(strength) * deltaTime);
        float step = Mathf.Max(0f, maxDegreesPerSecond) * deltaTime;
        Quaternion yawBase = (yawPivot.parent != null ? yawPivot.parent.rotation : Quaternion.identity) * yawInitialRotation;
        Vector3 local = Quaternion.Inverse(yawBase) * direction;
        float yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, minYaw, maxYaw);
        currentYaw = Mathf.MoveTowards(currentYaw, Mathf.Lerp(currentYaw, yaw, blend), step);
        UpdateRotation();
        Quaternion pitchBase = (pitchPivot.parent != null ? pitchPivot.parent.rotation : Quaternion.identity) * pitchInitialRotation;
        local = Quaternion.Inverse(pitchBase) * direction;
        float pitch = Mathf.Clamp(-Mathf.Atan2(local.y, local.z) * Mathf.Rad2Deg, minPitch, maxPitch);
        currentPitch = Mathf.MoveTowards(currentPitch, Mathf.Lerp(currentPitch, pitch, blend), step);
        UpdateRotation();
    }

    private void UpdateRotation()
    {
        if (yawPivot != null)
            yawPivot.localRotation = yawInitialRotation * Quaternion.Euler(0f, currentYaw, 0f);
        if (pitchPivot != null)
            pitchPivot.localRotation = pitchInitialRotation * Quaternion.Euler(currentPitch, 0f, 0f);
    }

    public bool CanFire()
    {
        return GameManager.CanPlay && Time.timeScale > 0f && Time.time >= nextFireTime;
    }

    public void Fire()
    {
        if (!CanFire()) return;
        if (projectilePrefab == null)
        {
            Debug.LogError("Cannon: Projectile Prefab is not assigned!");
            return;
        }
        if (muzzle == null)
        {
            Debug.LogError("Cannon: Muzzle is not assigned!");
            return;
        }

        GameObject projectile = Instantiate(projectilePrefab, muzzle.position, muzzle.rotation);
        Rigidbody projectileBody = projectile.GetComponent<Rigidbody>();
        if (projectileBody == null)
        {
            Debug.LogError("Projectile is missing a Rigidbody!");
            Destroy(projectile);
            return;
        }

        projectileBody.linearVelocity = muzzle.forward * projectileSpeed;
        if (projectile.TryGetComponent(out CannonProjectile damage))
        {
            float shotMultiplier = damageMultiplier;
            if (Random.value < criticalChance) shotMultiplier *= 2f;
            damage.damage *= shotMultiplier;
            damage.explosionDamage *= shotMultiplier;
            damage.explosionRadius *= explosionRadiusMultiplier;

            Health ownerHealth = GetComponentInParent<Health>();
            Rigidbody ownerBody = GetComponentInParent<Rigidbody>();
            GameObject owner = gameObject;
            if (ownerHealth != null)
                owner = ownerHealth.gameObject;
            else if (ownerBody != null)
                owner = ownerBody.gameObject;
            damage.SetOwner(owner);
            damage.lifeSteal = lifeSteal;
        }

        fireSound?.PlayAt(muzzle.position);
        GetComponentInParent<PlayerHitFeedback>()?.PlayCannonRecoil();
        nextFireTime = Time.time + reloadTime;
    }

    private void OnDrawGizmos()
    {
        if (!showGizmos || muzzle == null) return;

        Vector3 start = muzzle.position;
        Gizmos.color = Color.red;
        Gizmos.DrawRay(start, muzzle.forward * gizmoLength);

        if (ballisticAimDirection.sqrMagnitude > 0.001f)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawRay(start, ballisticAimDirection.normalized * gizmoLength);
        }
        if (ballisticPredictedPosition != Vector3.zero)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawSphere(ballisticPredictedPosition, 0.5f);
            Gizmos.DrawLine(start, ballisticPredictedPosition);
        }

        Gizmos.color = Color.blue;
        if (Application.isPlaying)
        {
            EnemyCannonTargeting controller = GetComponent<EnemyCannonTargeting>();
            if (controller != null && controller.target != null)
                Gizmos.DrawSphere(controller.target.position, 0.7f);
        }
    }
}
