using UnityEngine;
using System.Collections.Generic;

public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance { get; private set; }

    [Header("Upgrade Pool")]
    [SerializeField] private List<UpgradeData> upgrades = new();

    [Header("Runtime Debug")]
    [SerializeField] private List<UpgradeData> currentUpgrades = new();

    [Header("References")]
    [SerializeField] private ShipController playerShip;
    [SerializeField] private Health playerHealth;
    [SerializeField] private UpgradeRoulette roulette;
    [Header("Island Multiplier Weights (0.5x, 1x, 2x, 3x)")]
    [SerializeField] private Vector4 multiplierWeights = new Vector4(8f, 80f, 10f, 2f);
    [SerializeField] private float lastRewardMultiplier = 1f;
    private UpgradeCatalog catalog;
    private Transform rewardIsland;
    public const float JackpotMultiplier = 20f;
    public const float JackpotChance = .001f;
    private const float NoBonusChance = .03f;
    private const float FiveTimesChance = .01f;
    private const float TenTimesChance = .003f;
    public float LastRewardMultiplier => lastRewardMultiplier;
    public ShipController PlayerShip => playerShip;
    public Health PlayerHealth => playerHealth;
    public void SetRewardIsland(Transform island) => rewardIsland = island;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        catalog = Resources.Load<UpgradeCatalog>("ExpandedUpgradeCatalog");
    }

    public bool OpenRoulette()
    {
        Transform island = rewardIsland;
        rewardIsland = null;
        var available = GetAvailableUpgrades();
        if (available.Count == 0 || roulette == null)
            return false;

        UpgradeData selectedUpgrade = SelectUpgrade(available, Random.value, RareBonus);
        float multiplier = SelectMultiplier(Random.value, multiplierWeights, JackpotChance);
        return roulette.Open(selectedUpgrade, available, multiplier, island);
    }

    public static float SelectMultiplier(float roll, Vector4 weights, float jackpotChance = 0f)
    {
        roll = Mathf.Clamp01(roll);
        float jackpotStart = 1f - jackpotChance;
        float tenTimesStart = jackpotStart - TenTimesChance;
        float fiveTimesStart = tenTimesStart - FiveTimesChance;
        if (jackpotChance > 0f && roll >= jackpotStart) return JackpotMultiplier;
        if (roll >= tenTimesStart) return 10f;
        if (roll >= fiveTimesStart) return 5f;
        if (roll < NoBonusChance) return 0f;

        roll = (roll - NoBonusChance) / (fiveTimesStart - NoBonusChance);
        float total = 0f;
        for (int i = 0; i < 4; i++)
            if (!float.IsNaN(weights[i]) && !float.IsInfinity(weights[i])) total += Mathf.Max(0f, weights[i]);
        if (total <= 0f) return 1f;
        float position = Mathf.Clamp(roll, 0f, 0.999999f) * total;
        for (int i = 0; i < 4; i++)
        {
            float weight = weights[i];
            if (float.IsNaN(weight) || float.IsInfinity(weight) || weight <= 0f) continue;
            position -= weight;
            if (position < 0f)
            {
                if (i == 0) return .5f;
                return i;
            }
        }
        return 1f;
    }

    private float RareBonus
    {
        get
        {
            var rewards = playerHealth != null ? playerHealth.GetComponent<PlayerKillRewards>() : null;
            return rewards != null ? rewards.RareUpgradeBonusPercent / 100f : 0f;
        }
    }

    private List<UpgradeData> GetAvailableUpgrades()
    {
        var available = new List<UpgradeData>();
        foreach (UpgradeData upgrade in upgrades)
            if (HasWeight(upgrade)) available.Add(upgrade);
        if (catalog != null)
            foreach (UpgradeData upgrade in catalog.upgrades)
                if (HasWeight(upgrade) && !available.Contains(upgrade))
                    available.Add(upgrade);
        return available;
    }

    private static bool HasWeight(UpgradeData upgrade)
        => upgrade != null && upgrade.weight > 0f && !float.IsInfinity(upgrade.weight);

    public static UpgradeData SelectUpgrade(IReadOnlyList<UpgradeData> pool, float roll, float rareBonus)
    {
        float commonWeight = 0f, rareWeight = 0f;
        foreach (UpgradeData upgrade in pool)
        {
            if (!HasWeight(upgrade)) continue;
            if (upgrade.rare) rareWeight += upgrade.weight;
            else commonWeight += upgrade.weight;
        }
        if (commonWeight + rareWeight <= 0f) return null;

        float rareChance = 0f;
        if (rareWeight > 0f)
        {
            rareChance = 1f;
            if (commonWeight > 0f)
                rareChance = Mathf.Clamp01(rareWeight / (commonWeight + rareWeight) + rareBonus);
        }
        roll = Mathf.Clamp(roll, 0f, .999999f);
        bool rare = roll < rareChance;
        float position = rare ? roll / rareChance * rareWeight :
            (roll - rareChance) / (1f - rareChance) * commonWeight;

        UpgradeData last = null;
        foreach (UpgradeData upgrade in pool)
        {
            if (!HasWeight(upgrade) || upgrade.rare != rare) continue;
            last = upgrade;
            position -= upgrade.weight;
            if (position < 0f) return upgrade;
        }
        return last;
    }

    public void ApplyUpgrade(UpgradeData upgrade)
        => ApplyUpgrade(upgrade, 1f);

    public void ApplyUpgrade(UpgradeData upgrade, float multiplier)
    {
        if (upgrade == null)
            return;

        if (multiplier != 0f)
            multiplier = float.IsNaN(multiplier) || float.IsInfinity(multiplier) ? 1f : Mathf.Clamp(multiplier, .5f, JackpotMultiplier);
        lastRewardMultiplier = multiplier;
        if (multiplier == 0f)
            return;

        currentUpgrades.Add(upgrade);
        if (upgrade.effects == null)
            return;

        foreach (UpgradeEffect effect in upgrade.effects)
        {
            if (effect != null)
                effect.ApplyScaled(playerShip, playerHealth, multiplier);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}
