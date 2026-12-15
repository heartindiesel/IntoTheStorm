using UnityEngine;

public enum ShipUtilityStat { Armor, Regeneration, CollisionProtection, CapsizeProtection, Stability }

[CreateAssetMenu(menuName = "Game/Upgrade Effects/Utility")]
public class ShipUtilityEffect : UpgradeEffect
{
    public ShipUtilityStat stat;
    public float value;
    public override void ApplyScaled(ShipController ship, Health health, float multiplier)
    {
        if (ship == null || health == null) return;
        float value = this.value * EffectMultiplier(multiplier, this.value < 0f);
        switch (stat)
        {
            case ShipUtilityStat.Armor:
                health.incomingDamageMultiplier = Mathf.Clamp(health.incomingDamageMultiplier * (1f - value / 100f), 0.2f, 2f); break;
            case ShipUtilityStat.Regeneration:
                var regeneration = GetUtility(health);
                regeneration.healthPerSecond = Mathf.Clamp(regeneration.healthPerSecond + value, 0f, 2f);
                break;
            case ShipUtilityStat.CollisionProtection:
                ship.GetComponent<ShipCollisionDamage>()?.ReduceDamage(value); break;
            case ShipUtilityStat.CapsizeProtection:
                health.GetComponent<ShipCapsizeDamage>()?.ReduceDamage(value); break;
            case ShipUtilityStat.Stability:
                if (ship.rb == null) break;
                var utility = GetUtility(health);
                float lowering = Mathf.Clamp(value, 0f, Mathf.Max(0f, 0.8f - utility.loweredCenter));
                ship.rb.centerOfMass += Vector3.down * lowering;
                utility.loweredCenter += lowering;
                break;
        }
    }
    private static ShipRegeneration GetUtility(Health health)
    {
        var utility = health.GetComponent<ShipRegeneration>();
        return utility != null ? utility : health.gameObject.AddComponent<ShipRegeneration>();
    }
}
