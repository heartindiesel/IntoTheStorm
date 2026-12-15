using UnityEngine;

public class ShipCollisionDamage : MonoBehaviour
{
    [SerializeField] private float minSpeed = 3f;
    [SerializeField] private float damageMultiplier = 5f;
    public float DamageMultiplier => damageMultiplier;

    [Header("Audio")]
    public GameSoundEffect collisionSound = new();
    [Min(0f)] public float soundCooldown = 0.25f;
    private float nextSoundTime;
    private float nextRamDamageTime;
    public void ReduceDamage(float percent)
    {
        damageMultiplier = Mathf.Max(0.5f, damageMultiplier * (1f - percent / 100f));
    }

    private void OnCollisionEnter(Collision collision)
    {
        CannonProjectile projectile = collision.collider.GetComponentInParent<CannonProjectile>();
        if (projectile != null || !GameManager.CanPlay)
            return;

        float speed = collision.relativeVelocity.magnitude;

        if (speed < minSpeed)
            return;

        if (projectile == null && GameManager.CanPlay && Time.unscaledTime >= nextSoundTime)
        {
            Vector3 point = collision.contactCount > 0 ? collision.GetContact(0).point : transform.position;
            collisionSound?.PlayAt(point);
            nextSoundTime = Time.unscaledTime + soundCooldown;
        }

        float damage = (speed - minSpeed) * damageMultiplier;
        EnemyShipController attacker = collision.collider.GetComponentInParent<EnemyShipController>();
        if (attacker != null)
            damage = Mathf.Min(damage * Mathf.Max(0f, attacker.impactDamageMultiplier),
                Mathf.Max(0f, attacker.maxImpactDamage));
        if (attacker != null && attacker.isRammer)
        {
            if (Time.time < nextRamDamageTime)
                return;
            nextRamDamageTime = Time.time + 1f;
        }

        PlayerHealth health = GetComponent<PlayerHealth>();

        if (health != null)
            health.TakeDamage(damage);
    }
}
