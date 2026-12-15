using UnityEngine;

public enum CannonStat { Damage, ReloadTime, ProjectileSpeed, ExplosionRadius, AimSpeed, CriticalChance, LifeSteal }

[CreateAssetMenu(menuName = "Game/Upgrade Effects/Cannon")]
public class CannonStatEffect : UpgradeEffect
{
    public CannonStat stat;
    [Tooltip("Percent change; CriticalChance and LifeSteal add percentage points.")]
    public float value;
    public override void ApplyScaled(ShipController ship, Health health, float multiplier)
    {
        if (ship == null) return;
        float value = this.value * EffectMultiplier(multiplier, stat == CannonStat.ReloadTime ? this.value > 0f : this.value < 0f);
        float factor = Mathf.Max(0.01f, 1f + value / 100f);
        foreach (CannonController cannon in ship.GetComponentsInChildren<CannonController>(true))
        {
            switch (stat)
            {
                case CannonStat.Damage: cannon.damageMultiplier = Mathf.Clamp(cannon.damageMultiplier * factor, 0.1f, 5f); break;
                case CannonStat.ReloadTime: cannon.reloadTime = Mathf.Clamp(cannon.reloadTime * factor, 0.35f, 5f); break;
                case CannonStat.ProjectileSpeed: cannon.projectileSpeed = Mathf.Clamp(cannon.projectileSpeed * factor, 10f, 80f); break;
                case CannonStat.ExplosionRadius: cannon.explosionRadiusMultiplier = Mathf.Clamp(cannon.explosionRadiusMultiplier * factor, 0.1f, 3f); break;
                case CannonStat.AimSpeed:
                    cannon.yawSpeed = Mathf.Clamp(cannon.yawSpeed * factor, 10f, 180f);
                    cannon.pitchSpeed = Mathf.Clamp(cannon.pitchSpeed * factor, 10f, 120f); break;
                case CannonStat.CriticalChance: cannon.criticalChance = Mathf.Clamp(cannon.criticalChance + value / 100f, 0f, 0.5f); break;
                case CannonStat.LifeSteal: cannon.lifeSteal = Mathf.Clamp(cannon.lifeSteal + value / 100f, 0f, 0.35f); break;
            }
        }
    }
}
