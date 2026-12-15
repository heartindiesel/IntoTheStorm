using UnityEngine;

[RequireComponent(typeof(ShipCapsizeDamage))]

public class Health : MonoBehaviour
{
    [Header("Ship Data")]
    public ShipData shipData;

    [Header("Audio")]
    public GameSoundEffect destructionSound = new();

    [SerializeField] private float currentHealth;

    public float CurrentHealth => currentHealth;
    public float MaxHealth { get; protected set; }

    public bool IsDead => currentHealth <= 0f;
    public float incomingDamageMultiplier = 1f;

    public void SetMaxHealth(float value, bool restoreHealth)
    {
        MaxHealth = Mathf.Max(1f, value);
        currentHealth = restoreHealth ? MaxHealth : Mathf.Min(currentHealth, MaxHealth);
    }

    protected virtual void Awake()
    {
        if ((this is PlayerHealth || this is EnemyHealth) && GetComponent<ShipDamageVisuals>() == null)
            gameObject.AddComponent<ShipDamageVisuals>();
        if (shipData == null)
            Debug.LogWarning("Health: Ship Data is not assigned; using 100 HP.", this);
        SetMaxHealth(shipData != null ? shipData.maxHealth : 100f, true);
    }

    public virtual void TakeDamage(float damage)
    {
        if (IsDead)
            return;

        if (damage <= 0f)
            return;

        float appliedDamage = damage * Mathf.Clamp(incomingDamageMultiplier, 0.2f, 2f);
        if (TryGetComponent<ShipAbilityController>(out var abilities))
            appliedDamage = abilities.AbsorbDamage(appliedDamage);
        currentHealth -= appliedDamage;
        currentHealth = Mathf.Max(currentHealth, 0f);

        Debug.Log(
            $"{gameObject.name}: {currentHealth}/{MaxHealth} HP"
        );

        if (currentHealth <= 0f)
            Die();
    }

    public virtual void Heal(float amount)
    {
        if (IsDead || amount <= 0f)
            return;

        currentHealth = Mathf.Min(
            currentHealth + amount,
            MaxHealth
        );
    }

    public virtual void IncreaseMaxHealth(float amount, bool healDifference)
    {
        if (amount <= 0f)
            return;

        MaxHealth += amount;

        if (healDifference)
            currentHealth += amount;

        currentHealth = Mathf.Min(
            currentHealth,
            MaxHealth
        );
    }

    protected virtual void Die()
    {
        destructionSound?.PlayAt(transform.position);
        Debug.Log($"{gameObject.name} destroyed.");
    }
}
