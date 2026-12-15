using UnityEngine;
using TMPro;

public class PlayerHeightSettingsPanel : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Slider heightSlider;
    [SerializeField] private TMP_Text heightValue;
    [SerializeField] private UnityEngine.UI.Button resetButton;
    private GameSettings settings;

    private void OnEnable() => Bind();
    private void Start() => Bind();

    private void Bind()
    {
        if (settings != null || heightSlider == null || GameSettings.Instance == null) return;
        settings = GameSettings.Instance;
        heightSlider.minValue = GameSettings.MinPlayerHeightOffset;
        heightSlider.maxValue = GameSettings.MaxPlayerHeightOffset;
        heightSlider.wholeNumbers = false;
        heightSlider.onValueChanged.AddListener(settings.SetPlayerHeightOffset);
        if (resetButton != null) resetButton.onClick.AddListener(ResetHeight);
        settings.Changed += Refresh;
        Refresh();
    }

    private void Refresh()
    {
        if (settings == null) return;
        if (heightSlider != null) heightSlider.SetValueWithoutNotify(settings.PlayerHeightOffset);
        if (heightValue != null)
            heightValue.text = settings.PlayerHeightOffset.ToString("+0.00;-0.00;0.00", System.Globalization.CultureInfo.InvariantCulture) + " m";
    }

    private void ResetHeight() => settings.SetPlayerHeightOffset(0f);

    private void OnDisable()
    {
        if (settings == null) return;
        settings.Changed -= Refresh;
        if (heightSlider != null) heightSlider.onValueChanged.RemoveListener(settings.SetPlayerHeightOffset);
        if (resetButton != null) resetButton.onClick.RemoveListener(ResetHeight);
        settings.Save();
        settings = null;
    }

    private void OnDestroy() => OnDisable();
}
