using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;

public class UpgradeResultDisplay : MonoBehaviour
{
    private sealed class Row
    {
        public string name, unit, calculationUnit;
        public float amount, before, after, multiplier;
        public Func<float> read;
    }

    private readonly List<Row> rows = new();
    private readonly StringBuilder textBuilder = new StringBuilder();
    [SerializeField] private TMP_Text title;
    [SerializeField] private TMP_Text explanation;
    [SerializeField] private TMP_Text values;
    private float multiplier;
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    public void Capture(UpgradeData upgrade, UpgradeManager manager, float value)
    {
        rows.Clear();
        multiplier = value;
        if (value == 0f || upgrade == null || manager == null || upgrade.effects == null) return;
        ShipController ship = manager.PlayerShip;
        Health health = manager.PlayerHealth;
        CannonController cannon = ship != null ? ship.GetComponentInChildren<CannonController>(true) : null;
        foreach (UpgradeEffect effect in upgrade.effects)
        {
            if (effect is ShipStatEffect movement && ship != null)
                CaptureShipStat(movement, ship);
            else if (effect is HealthEffect hull && health != null)
                CaptureHealth(hull, health);
            else if (effect is CannonStatEffect gun && cannon != null)
                CaptureCannonStat(gun, cannon);
            else if (effect is ShipUtilityEffect utility && ship != null && health != null)
                CaptureUtility(utility, ship, health);
        }
    }

    private void CaptureShipStat(ShipStatEffect effect, ShipController ship)
    {
        float amount = effect.value;
        bool drawback = amount < 0f;
        switch (effect.stat)
        {
            case ShipStat.MaxSpeed:
                Add("Max speed", " m/s", amount, effect.percentage ? "%" : " m/s", () => ship.maxSpeed, drawback);
                break;
            case ShipStat.ReverseSpeed:
                Add("Reverse speed", " m/s", amount, effect.percentage ? "%" : " m/s", () => ship.reverseSpeed, drawback);
                break;
            case ShipStat.Acceleration:
                Add("Engine thrust", "", amount, effect.percentage ? "%" : "", () => ship.acceleration, drawback);
                break;
            default:
                Add("Turning force", "", amount, effect.percentage ? "%" : "", () => ship.steeringForce, drawback);
                break;
        }
    }

    private void CaptureHealth(HealthEffect effect, Health health)
    {
        bool increasesMaximum = effect.effectType == HealthEffectType.IncreaseMaxHealth;
        if (increasesMaximum)
            Add("Maximum hull", " HP", effect.value, " HP", () => health.MaxHealth);
        if (!increasesMaximum || effect.healDifference)
            Add("Hull health", " HP", effect.value, " HP", () => health.CurrentHealth);
    }

    private void CaptureCannonStat(CannonStatEffect effect, CannonController cannon)
    {
        float amount = effect.value;
        bool drawback = amount < 0f;
        switch (effect.stat)
        {
            case CannonStat.Damage:
                Add("Cannon damage", "%", amount, "%", () => cannon.damageMultiplier * 100f, drawback);
                break;
            case CannonStat.ReloadTime:
                Add("Reload time", " s", amount, "%", () => cannon.reloadTime, amount > 0f);
                break;
            case CannonStat.ProjectileSpeed:
                Add("Projectile speed", " m/s", amount, "%", () => cannon.projectileSpeed, drawback);
                break;
            case CannonStat.ExplosionRadius:
                Add("Blast radius", "%", amount, "%", () => cannon.explosionRadiusMultiplier * 100f, drawback);
                break;
            case CannonStat.AimSpeed:
                Add("Cannon aim speed", "°/s", amount, "%", () => cannon.yawSpeed, drawback);
                Add("Cannon pitch speed", "°/s", amount, "%", () => cannon.pitchSpeed, drawback);
                break;
            case CannonStat.CriticalChance:
                Add("Critical chance", "%", amount, " pp", () => cannon.criticalChance * 100f, drawback);
                break;
            case CannonStat.LifeSteal:
                Add("Life steal", "%", amount, " pp", () => cannon.lifeSteal * 100f, drawback);
                break;
            default:
                Add("Life steal", "%", amount, "%", () => cannon.lifeSteal * 100f, drawback);
                break;
        }
    }

    private void CaptureUtility(ShipUtilityEffect effect, ShipController ship, Health health)
    {
        float amount = effect.value;
        bool drawback = amount < 0f;
        switch (effect.stat)
        {
            case ShipUtilityStat.Armor:
                Add("Incoming damage", "%", amount, "%", () => health.incomingDamageMultiplier * 100f, drawback);
                break;
            case ShipUtilityStat.Regeneration:
                Add("Hull regeneration", " HP/s", amount, " HP/s", () => ReadRegeneration(health), drawback);
                break;
            case ShipUtilityStat.CollisionProtection:
                var collision = ship.GetComponent<ShipCollisionDamage>();
                if (collision != null)
                    Add("Collision damage factor", "", amount, "%", () => collision.DamageMultiplier, drawback);
                break;
            case ShipUtilityStat.CapsizeProtection:
                var capsize = health.GetComponent<ShipCapsizeDamage>();
                if (capsize != null)
                    Add("Capsize damage", " HP/s", amount, "%", () => capsize.DamagePerSecond, drawback);
                break;
            case ShipUtilityStat.Stability:
                if (ship.rb != null)
                    Add("Center of mass height", " m", amount, " m", () => ship.rb.centerOfMass.y, drawback);
                break;
            default:
                if (ship.rb != null)
                    Add("Center of mass height", "", amount, "%", () => ship.rb.centerOfMass.y, drawback);
                break;
        }
    }

    private static float ReadRegeneration(Health health)
    {
        // Компонент восстановления может появиться при применении улучшения.
        var regeneration = health.GetComponent<ShipRegeneration>();
        return regeneration != null ? regeneration.healthPerSecond : 0f;
    }

    private void Add(string name, string unit, float amount, string calculationUnit, Func<float> read, bool drawback = false)
    {
        rows.Add(new Row
        {
            name = name,
            unit = unit,
            amount = amount,
            calculationUnit = calculationUnit,
            read = read,
            before = read(),
            multiplier = UpgradeEffect.EffectMultiplier(multiplier, drawback)
        });
    }

    public void Reveal(UpgradeData upgrade)
    {
        foreach (var row in rows) row.after = row.read();
        title.text = "UPGRADE";
        if (multiplier == 0f)
            title.text = "NO UPGRADE";
        else if (upgrade != null)
            title.text = upgrade.upgradeName;
        explanation.text = multiplier switch
        {
            0f => "ISLAND BONUS  0x",
            UpgradeManager.JackpotMultiplier => "JACKPOT!  20x\nBonuses scale. Drawbacks stay at 1x.",
            _ => "ISLAND BONUS  " + IslandMultiplierRoulette.Format(multiplier) + "\nScales bonuses and drawbacks. Stat limits still apply."
        };
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        Animate(0f);
    }

    public void Animate(float progress)
    {
        StringBuilder builder = textBuilder;
        builder.Clear();
        if (rows.Count == 0 && multiplier != 0f) builder.Append("Upgrade applied.");
        foreach (var row in rows)
        {
            if (builder.Length > 0) builder.Append("\n\n");
            builder.Append(row.name).Append("   ").Append(Format(row.before)).Append(row.unit).Append("  →  <color=#A6DEFF>")
                .Append(Format(Mathf.Lerp(row.before, row.after, Mathf.Clamp01(progress)))).Append(row.unit).Append("</color>\n")
                .Append("<size=75%><color=#B8C9D9>Effect: ").Append(Signed(row.amount)).Append(row.calculationUnit)
                .Append(" × ").Append(Format(row.multiplier)).Append(" = ")
                .Append(Signed(row.amount * row.multiplier)).Append(row.calculationUnit).Append("</color></size>");
        }
        values.text = builder.ToString();
    }

    private static string Format(float value) => value.ToString("0.##", Culture);
    private static string Signed(float value) => (value > 0f ? "+" : "") + Format(value);
    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
