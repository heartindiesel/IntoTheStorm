using UnityEngine;
using TMPro;

public class AudioSettingsPanel : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Slider musicSlider;
    [SerializeField] private UnityEngine.UI.Slider sfxSlider;
    [Header("Volume labels (0–100)")]
    [SerializeField] private TMP_Text musicValueText;
    [SerializeField] private TMP_Text sfxValueText;
    private GameSettings settings;

    private void OnEnable()
    {
        settings = GameSettings.Instance;
        if (settings == null)
        {
            Debug.LogWarning("AudioSettingsPanel: add GameSettings to the scene.", this);
            return;
        }
        ConfigureSlider(musicSlider);
        ConfigureSlider(sfxSlider);
        Refresh();
        settings.Changed += Refresh;
        if (musicSlider != null) musicSlider.onValueChanged.AddListener(settings.SetMusicVolume);
        if (sfxSlider != null) sfxSlider.onValueChanged.AddListener(settings.SetSfxVolume);
    }

    private static void ConfigureSlider(UnityEngine.UI.Slider slider)
    {
        if (slider == null) return;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
    }

    private void Refresh()
    {
        if (settings == null) return;
        if (musicSlider != null) musicSlider.SetValueWithoutNotify(settings.MusicVolume);
        if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(settings.SfxVolume);
        if (musicValueText != null)
            musicValueText.text = Mathf.RoundToInt(Mathf.Clamp01(settings.MusicVolume) * 100f).ToString();
        if (sfxValueText != null)
            sfxValueText.text = Mathf.RoundToInt(Mathf.Clamp01(settings.SfxVolume) * 100f).ToString();
    }

    private void OnDisable()
    {
        if (settings == null) return;
        settings.Changed -= Refresh;
        if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(settings.SetMusicVolume);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(settings.SetSfxVolume);
        settings.Save();
        settings = null;
    }
}
