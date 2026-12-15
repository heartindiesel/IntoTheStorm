using TMPro;
using UnityEngine;


public class PlayerHealthPanel : MonoBehaviour
{
    [SerializeField] private PlayerHealth health;
    [SerializeField] private UnityEngine.UI.Image fill;
    [SerializeField] private UnityEngine.UI.Image damageFlash;
    [SerializeField] private TMP_Text valueLabel;
    [SerializeField] private TMP_Text killRewardsLabel;
    [SerializeField, Range(0f, 1f)] private float lowHealthThreshold = 0.25f;
    [SerializeField, Min(0.01f)] private float flashDuration = 0.3f;
    [SerializeField] private Color normalFillColor = new Color(0.26f, 0.8f, 0.61f);
    [SerializeField] private Color lowHealthFillColor = new Color(0.95f, 0.23f, 0.19f);

    private float previousHealth = -1f;
    private float previousMaxHealth = -1f;
    private float flashRemaining;
    private PlayerKillRewards rewards;
    private int previousKills = -1;

    private void OnEnable()
    {
        previousHealth = previousMaxHealth = -1f;
        flashRemaining = 0f;
        previousKills = -1;
        rewards = health != null ? health.GetComponent<PlayerKillRewards>() : null;
        if (fill != null)
        {
            fill.type = UnityEngine.UI.Image.Type.Filled;
            fill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            fill.preserveAspect = false;
        }
    }

    private void LateUpdate()
    {
        RefreshDisplay();
        if (killRewardsLabel != null && rewards != null && previousKills != rewards.KillCount)
        {
            previousKills = rewards.KillCount;
            killRewardsLabel.text = $"RARE BONUS: +{rewards.RareUpgradeBonusPercent}%";
        }
    }

    public void RefreshDisplay()
    {
        if (health == null || fill == null || valueLabel == null)
            return;


        float maximum = health.MaxHealth > 0f ? health.MaxHealth :
            (health.shipData != null ? health.shipData.maxHealth : 1f);
        float current = Application.isPlaying ? health.CurrentHealth : maximum;
        if (Application.isPlaying && previousHealth >= 0f && current < previousHealth)
            flashRemaining = flashDuration;

        if (current != previousHealth || maximum != previousMaxHealth)
        {
            float ratio = Mathf.Clamp01(current / Mathf.Max(1f, maximum));
            fill.fillAmount = ratio;
            fill.color = ratio <= lowHealthThreshold ? lowHealthFillColor : normalFillColor;
            valueLabel.text = current.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " / " +
                maximum.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            previousHealth = current;
            previousMaxHealth = maximum;
        }

        if (damageFlash != null)
        {
            flashRemaining = Mathf.Max(0f, flashRemaining - Time.unscaledDeltaTime);
            damageFlash.color = new Color(1f, 0.2f, 0.12f,
                0.38f * Mathf.Clamp01(flashRemaining / Mathf.Max(0.01f, flashDuration)));
        }
    }
}
