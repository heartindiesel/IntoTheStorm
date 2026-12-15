using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Serialization;

[DefaultExecutionOrder(-200)]
public class GameSettings : MonoBehaviour
{
    public enum GraphicsPreset { Low = 0, Normal = 2, High = 1 }
    public static GameSettings Instance { get; private set; }

    [Header("Audio Mixer — exposed volume parameters, not group names")]
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private string musicParameter = "MusicVolume";
    [SerializeField] private string sfxParameter = "SFXVolume";
    [SerializeField, Range(0f, 1f)] private float defaultMusicVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float defaultSfxVolume = 1f;

    [Header("Unity Quality level names")]
    [FormerlySerializedAs("simpleQualityLevel")]
    [SerializeField] private string lowQualityLevel = "Low";
    [SerializeField] private string normalQualityLevel = "Normal";
    [FormerlySerializedAs("epicQualityLevel")]
    [SerializeField] private string highQualityLevel = "High";
    [SerializeField] private GraphicsPreset defaultGraphics = GraphicsPreset.Low;
    [Tooltip("In the Editor, starting a gameplay scene directly keeps the quality selected in Project Settings. Menu launches and builds use saved settings.")]
    [SerializeField] private bool keepEditorQualityOnDirectPlay = true;

    private const string MusicKey = "Storm.Settings.Music";
    private const string SfxKey = "Storm.Settings.SFX";
    private const string GraphicsKey = "Storm.Settings.Graphics";
    private const string PlayerHeightKey = "Storm.Settings.PlayerHeightOffset";
    public const float MinPlayerHeightOffset = -0.75f;
    public const float MaxPlayerHeightOffset = 0.75f;
    private bool started;
    private bool applyGraphicsOnStart = true;
    public float MusicVolume { get; private set; }
    public float SfxVolume { get; private set; }
    public GraphicsPreset Graphics { get; private set; }
    public int GraphicsOptionIndex
    {
        get
        {
            if (Graphics == GraphicsPreset.Low) return 0;
            if (Graphics == GraphicsPreset.Normal) return 1;
            return 2;
        }
    }
    public float PlayerHeightOffset { get; private set; }
    public AudioMixerGroup SfxGroup
    {
        get
        {
            if (mixer == null) return null;
            var groups = mixer.FindMatchingGroups("SFX");
            return groups.Length > 0 ? groups[0] : null;
        }
    }
    public event Action Changed;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, defaultMusicVolume));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, defaultSfxVolume));
        Graphics = (GraphicsPreset)Mathf.Clamp(PlayerPrefs.GetInt(GraphicsKey, (int)defaultGraphics), 0, 2);
        PlayerHeightOffset = Mathf.Clamp(PlayerPrefs.GetFloat(PlayerHeightKey, 0f), MinPlayerHeightOffset, MaxPlayerHeightOffset);
#if UNITY_EDITOR
        if (keepEditorQualityOnDirectPlay && FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include) == null)
        {
            // Direct scene testing should not replace the Editor's chosen quality with menu preferences.
            applyGraphicsOnStart = false;
            string level = QualitySettings.names[QualitySettings.GetQualityLevel()];
            if (level == highQualityLevel || level == "Ultra" || level == "Very High")
                Graphics = GraphicsPreset.High;
            else if (level == normalQualityLevel || level == "Medium")
                Graphics = GraphicsPreset.Normal;
            else
                Graphics = GraphicsPreset.Low;
        }
#endif
    }

    private void Start()
    {
        // AudioMixer.SetFloat must run after Awake/OnEnable.
        started = true;
        ApplyAudio();
        if (applyGraphicsOnStart) ApplyGraphics();
    }

    public static float VolumeToDecibels(float volume)
    {
        return volume <= 0.0001f ? -80f : Mathf.Clamp(20f * Mathf.Log10(Mathf.Clamp01(volume)), -80f, 0f);
    }

    public void SetMusicVolume(float value)
    {
        MusicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicKey, MusicVolume);
        if (started) ApplyVolume(musicParameter, MusicVolume);
        Changed?.Invoke();
    }

    public void SetSfxVolume(float value)
    {
        SfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxKey, SfxVolume);
        if (started) ApplyVolume(sfxParameter, SfxVolume);
        Changed?.Invoke();
    }

    public void SetGraphics(int index)
    {
        if (index < 0 || index > 2) return;
        if (index == 0)
            Graphics = GraphicsPreset.Low;
        else if (index == 1)
            Graphics = GraphicsPreset.Normal;
        else
            Graphics = GraphicsPreset.High;
        PlayerPrefs.SetInt(GraphicsKey, (int)Graphics);
        if (started) ApplyGraphics();
        Changed?.Invoke();
    }

    public void ApplyAudio()
    {
        ApplyVolume(musicParameter, MusicVolume);
        ApplyVolume(sfxParameter, SfxVolume);
    }

    public void SetPlayerHeightOffset(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) return;
        PlayerHeightOffset = Mathf.Clamp(value, MinPlayerHeightOffset, MaxPlayerHeightOffset);
        PlayerPrefs.SetFloat(PlayerHeightKey, PlayerHeightOffset);
        Changed?.Invoke();
    }

    private void ApplyVolume(string parameter, float volume)
    {
        if (mixer == null) return;
        if (string.IsNullOrWhiteSpace(parameter) || !mixer.SetFloat(parameter, VolumeToDecibels(volume)))
            Debug.LogWarning($"GameSettings: expose the mixer volume parameter '{parameter}'.", this);
    }

    private void ApplyGraphics()
    {
        string level = Graphics == GraphicsPreset.Low ? lowQualityLevel
            : Graphics == GraphicsPreset.Normal ? normalQualityLevel : highQualityLevel;
        int index = Array.IndexOf(QualitySettings.names, level);
        if (index < 0)
        {
            Debug.LogWarning($"GameSettings: quality level '{level}' does not exist in Project Settings / Quality.", this);
            return;
        }
        QualitySettings.SetQualityLevel(index, true);
    }

    public void Save() => PlayerPrefs.Save();
    private void OnApplicationPause(bool paused) { if (paused && Instance == this) Save(); }
    private void OnApplicationQuit() { if (Instance == this) Save(); }
    private void OnDestroy() { if (Instance == this) { Save(); Instance = null; } }
}
