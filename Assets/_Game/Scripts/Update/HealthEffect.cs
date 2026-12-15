using UnityEngine;

public enum HealthEffectType
{
    IncreaseMaxHealth,
    Heal
}

[CreateAssetMenu(menuName = "Game/Upgrade Effects/Health")]
public class HealthEffect : UpgradeEffect
{
    public HealthEffectType effectType;
    public float value;
    public bool healDifference = true;

    public override void ApplyScaled(ShipController ship, Health health, float multiplier)
    {
        if (health == null) return;
        float value = this.value * multiplier;
        switch (effectType)
        {
            case HealthEffectType.IncreaseMaxHealth:
                health.IncreaseMaxHealth(value, healDifference);
                break;

            case HealthEffectType.Heal:
                health.Heal(value);
                break;
        }
    }
}
