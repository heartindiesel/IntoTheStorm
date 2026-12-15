using UnityEngine;

public abstract class UpgradeEffect : ScriptableObject
{
    public static float EffectMultiplier(float multiplier, bool drawback)
        => drawback && multiplier == UpgradeManager.JackpotMultiplier ? 1f : multiplier;

    public void Apply(ShipController ship, Health health)
    {
        ApplyScaled(ship, health, 1f);
    }

    public abstract void ApplyScaled(ShipController ship, Health health, float multiplier);
}
