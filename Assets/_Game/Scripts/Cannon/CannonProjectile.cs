using UnityEngine;
using System.Collections.Generic;

public class CannonProjectile : MonoBehaviour
{
    [Header("Projectile")]
    public float damage = 25f;
    public float lifetime = 10f;
    [Tooltip("Fallback arming delay for projectiles spawned without SetOwner.")]
    public float collisionDelay = 0.1f;

    [Header("Explosion")]
    public float explosionRadius = 2f;
    public float explosionDamage = 10f;
    public GameObject[] explosionPrefabs;

    [Header("Water Impact")]
    [SerializeField] private GameObject waterSplashPrefab;
    [SerializeField] private GameSoundEffect waterSplashSound = new();

    [Header("Audio")]
    public GameSoundEffect impactSound = new();
    public GameSoundEffect explosionSound = new();

    private bool canCollide;
    private bool hasHit;
    private Rigidbody body;
    private WaveSystem waveSystem;
    private Vector3 previousPosition;
    public GameObject Owner { get; private set; }
    public Health OwnerHealth { get; private set; }
    private Rigidbody ownerBody;
    private readonly List<(Collider projectile, Collider owner)> ignoredCollisions = new();
    [HideInInspector] public float lifeSteal;


    public void SetOwner(GameObject owner)
    {
        foreach (var pair in ignoredCollisions)
            if (pair.projectile != null && pair.owner != null)
                Physics.IgnoreCollision(pair.projectile, pair.owner, false);
        ignoredCollisions.Clear();

        OwnerHealth = owner != null ? owner.GetComponentInParent<Health>(true) : null;
        ownerBody = owner != null ? owner.GetComponentInParent<Rigidbody>(true) : null;
        Owner = OwnerHealth != null ? OwnerHealth.gameObject :
            ownerBody != null ? ownerBody.gameObject : owner;
        if (Owner == null)
            return;

        CancelInvoke(nameof(EnableCollision));
        canCollide = true;
        foreach (Collider projectileCollider in GetComponentsInChildren<Collider>(true))
        foreach (Collider ownerCollider in Owner.GetComponentsInChildren<Collider>(true))
        {
            if (projectileCollider == ownerCollider)
                continue;
            Physics.IgnoreCollision(projectileCollider, ownerCollider);
            ignoredCollisions.Add((projectileCollider, ownerCollider));
        }
    }

    public bool IsOwner(Collider collider)
    {
        if (collider == null)
            return false;
        return IsOwner(collider.transform) ||
            (ownerBody != null && collider.attachedRigidbody == ownerBody);
    }

    public bool IsOwner(Transform target)
    {
        return target != null &&
            ((Owner != null && target.IsChildOf(Owner.transform)) ||
            (OwnerHealth != null && target.GetComponentInParent<Health>(true) == OwnerHealth));
    }

    private void DealDamage(Health target, float amount)
    {
        if (target == null || target == OwnerHealth ||
            (Owner != null && target.transform.IsChildOf(Owner.transform)))
            return;
        float before = target.CurrentHealth;
        target.TakeDamage(amount);
        if (OwnerHealth != null && lifeSteal > 0f)
            OwnerHealth.Heal(Mathf.Max(0f, before - target.CurrentHealth) * lifeSteal);
        if (before > 0f && target.IsDead && target is EnemyHealth && OwnerHealth is PlayerHealth player)
            player.GetComponent<PlayerKillRewards>()?.RegisterKill();
    }

    private void Start()
    {
        body = GetComponent<Rigidbody>();
        waveSystem = FindFirstObjectByType<WaveSystem>();
        previousPosition = body != null ? body.position : transform.position;
        Destroy(gameObject, lifetime);
        if (!canCollide)
            Invoke(nameof(EnableCollision), collisionDelay);
    }

    private void EnableCollision()
    {
        canCollide = true;
    }

    private void FixedUpdate()
    {
        if (hasHit || body == null || waveSystem == null)
            return;

        Vector3 start = previousPosition;
        previousPosition = body.position;
        if (!canCollide || !GameManager.CanPlay)
            return;

        if (waveSystem.GetSurfaceSampler().TryIntersectSegment(start, previousPosition, out Vector3 point, out Vector3 normal))
            Detonate(point, null, normal);
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (!canCollide || hasHit || !GameManager.CanPlay || IsOwner(collision.collider))
            return;

        Detonate(collision.GetContact(0).point, collision.collider.GetComponentInParent<Health>());
    }

    private void Detonate(Vector3 hitPoint, Health directTarget, Vector3? waterNormal = null)
    {
        hasHit = true;
        if (waterNormal.HasValue)
        {
            waterSplashSound?.PlayAt(hitPoint);
            Vector3 normal = waterNormal.Value;
            SpawnEffect(waterSplashPrefab, hitPoint + normal * 0.05f, Quaternion.FromToRotation(Vector3.up, normal));
        }
        else
        {
            impactSound?.PlayAt(hitPoint);
        }
        explosionSound?.PlayAt(hitPoint);
        SpawnExplosion(hitPoint);

        DealDamage(directTarget, damage);
        ApplyExplosionDamage(hitPoint, directTarget);
        Destroy(gameObject);
    }

    private void ApplyExplosionDamage(Vector3 hitPoint, Health directTarget)
    {
        if (explosionRadius > 0f)
        {
            Collider[] colliders = Physics.OverlapSphere(
                hitPoint,
                explosionRadius
            );

            HashSet<Health> damagedTargets = new();
            if (directTarget != null)
                damagedTargets.Add(directTarget);

            foreach (Collider collider in colliders)
            {
                if (IsOwner(collider))
                    continue;
                Health nearbyHealth = collider.GetComponentInParent<Health>();

                if (nearbyHealth != null && damagedTargets.Add(nearbyHealth))
                {
                    DealDamage(nearbyHealth, explosionDamage);
                }
            }
        }
    }

    private void SpawnExplosion(Vector3 position)
    {
        if (explosionPrefabs == null || explosionPrefabs.Length == 0)
            return;

        GameObject prefab = explosionPrefabs[Random.Range(0, explosionPrefabs.Length)];
        SpawnEffect(prefab, position, Quaternion.identity);
    }

    private void SpawnEffect(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null)
            return;

        GameObject effect = Instantiate(prefab, position, rotation);
        float destroyTime = 0f;

        foreach (ParticleSystem particle in effect.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = particle.main;

            float lifetime = main.duration;

            if (main.startLifetime.mode == ParticleSystemCurveMode.Constant)
            {
                lifetime += main.startLifetime.constant;
            }
            else if (main.startLifetime.mode == ParticleSystemCurveMode.TwoConstants)
            {
                lifetime += main.startLifetime.constantMax;
            }

            destroyTime = Mathf.Max(destroyTime, lifetime);
        }

        Destroy(effect, destroyTime + 0.1f);
    }
}
