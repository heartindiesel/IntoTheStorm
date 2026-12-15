using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public partial class CarTelemetryHandler
{
    private const string MotionPrefsPrefix = "MotionPlatform.";
    private const float MotionSaveDelay = 0.35f;

    private enum MotionField
    {
        WaveTiltGain, TiltLimit, ResponseTime, MaxTiltSpeed, TurnRollGain, TurnRollLimit,
        YawGain, YawRateLimit, YawSlewRate, SurgeGain, SurgeLimit, SwayGain, SwayLimit,
        HeaveGain, HeaveLimit, AccelerationSlewRate
    }

    [SerializeField] private RectTransform motionPanel;
    [SerializeField] private Slider[] motionSliders;
    [SerializeField] private TMP_InputField[] motionNumbers;
    [SerializeField] private Button motionCloseButton;
    [SerializeField] private Button motionResetButton;

    private bool motionMenuOpen;
    private bool motionMenuReady;
    private bool previousCursorVisibility;
    private CursorLockMode previousCursorLock;
    private EventSystem previousEventSystem;
    private bool previousNavigationEvents;
    private GameObject previousSelection;
    private float[] defaultMotionValues;
    private float[] currentMotionValues;
    private bool motionSettingsDirty;
    private float motionSaveTime;

    private void Update()
    {
        if (telemetryRoutine != null && Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame)
            SetMotionMenuOpen(!motionMenuOpen);
        if (motionSettingsDirty && Time.unscaledTime >= motionSaveTime)
            SavePendingMotionSettings();
        if (motionMenuOpen)
        {
            Vector2 size = new Vector2(Mathf.Min(490f, Screen.width - 16f), Mathf.Min(465f, Screen.height - 16f));
            if (motionPanel.sizeDelta != size) motionPanel.sizeDelta = size;
        }
    }

    private void SetMotionMenuOpen(bool open)
    {
        if (motionPanel == null || motionMenuOpen == open) return;
        motionMenuOpen = open;
        if (open)
        {
            if (!motionMenuReady) BindMotionMenu();
            RefreshMotionMenu();
            previousCursorVisibility = Cursor.visible;
            previousCursorLock = Cursor.lockState;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            previousEventSystem = EventSystem.current;
            if (previousEventSystem != null)
            {
                previousNavigationEvents = previousEventSystem.sendNavigationEvents;
                previousSelection = previousEventSystem.currentSelectedGameObject;
                previousEventSystem.sendNavigationEvents = false;
                previousEventSystem.SetSelectedGameObject(null);
            }
            motionPanel.gameObject.SetActive(true);
            return;
        }

        motionPanel.gameObject.SetActive(false);
        SavePendingMotionSettings();
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisibility;
        if (previousEventSystem != null)
        {
            previousEventSystem.sendNavigationEvents = previousNavigationEvents;
            if (previousSelection != null && previousSelection.activeInHierarchy)
                previousEventSystem.SetSelectedGameObject(previousSelection);
        }
        previousEventSystem = null;
        previousSelection = null;
    }

    private void BindMotionMenu()
    {
        for (int i = 0; i < motionNumbers.Length; i++)
        {
            int field = i;
            motionNumbers[i].onEndEdit.AddListener(text => SubmitMotionNumber(field, text));
        }
        for (int i = 0; i < motionSliders.Length; i++)
        {
            int field = i;
            motionSliders[i].onValueChanged.AddListener(value => SetMotionValue(field, value));
        }
        motionCloseButton.onClick.AddListener(CloseMotionMenu);
        motionResetButton.onClick.AddListener(ResetMotionSettings);
        motionMenuReady = true;
    }

    private void CloseMotionMenu()
    {
        SetMotionMenuOpen(false);
    }

    private void ResetMotionSettings()
    {
        for (int i = 0; i < defaultMotionValues.Length; i++)
        {
            MotionField field = (MotionField)i;
            ApplyMotionValue(field, defaultMotionValues[i]);
            PlayerPrefs.DeleteKey(MotionPrefsPrefix + field);
        }
        motionSettingsDirty = true;
        SavePendingMotionSettings();
        RefreshMotionMenu();
    }

    private void LoadMotionSettings()
    {
        defaultMotionValues = ReadMotionValues();

        for (int i = 0; i < defaultMotionValues.Length; i++)
        {
            MotionField field = (MotionField)i;
            float value = PlayerPrefs.GetFloat(MotionPrefsPrefix + field, float.NaN);
            if (!float.IsNaN(value) && !float.IsInfinity(value))
                ApplyMotionValue(field, ClampMotionNumber(i, value));
        }
    }

    private void SavePendingMotionSettings()
    {
        if (!motionSettingsDirty) return;
        PlayerPrefs.Save();
        motionSettingsDirty = false;
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) SavePendingMotionSettings();
    }

    private float[] ReadMotionValues()
    {
        return new[]
        {
            waveTiltGain, tiltLimit, responseTime, maxTiltSpeed, turnRollGain, turnRollLimit,
            yawGain, yawRateLimit, yawSlewRate, accelerationGain.z, accelerationLimit.z, accelerationGain.x,
            accelerationLimit.x, accelerationGain.y, accelerationLimit.y, accelerationSlewRate
        };
    }

    private void RefreshMotionMenu()
    {
        currentMotionValues = ReadMotionValues();
        for (int i = 0; i < motionNumbers.Length; i++)
            RefreshMotionField(i);
    }

    private void RefreshMotionField(int field)
    {
        float value = currentMotionValues[field];
        motionNumbers[field].SetTextWithoutNotify(value.ToString("0.###", CultureInfo.InvariantCulture));
        if (field < motionSliders.Length)
            motionSliders[field].SetValueWithoutNotify(value);
    }

    private void SubmitMotionNumber(int field, string text)
    {
        if (!motionNumbers[field].wasCanceled &&
            text != currentMotionValues[field].ToString("0.###", CultureInfo.InvariantCulture) &&
            float.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
            !float.IsInfinity(value) && !float.IsNaN(value))
        {
            SetMotionValue(field, ClampMotionNumber(field, value));
            SavePendingMotionSettings();
        }
        RefreshMotionField(field);
    }

    private float ClampMotionNumber(int field, float value)
    {
        float minimum = 0f;
        float maximum = float.MaxValue;
        if (motionSliders != null && field < motionSliders.Length && motionSliders[field] != null)
        {
            minimum = motionSliders[field].minValue;
            if (field != (int)MotionField.ResponseTime && field != (int)MotionField.MaxTiltSpeed)
                maximum = motionSliders[field].maxValue;
        }
        return Mathf.Clamp(value, minimum, maximum);
    }

    private void SetMotionValue(int field, float value)
    {
        if (currentMotionValues[field] == value) return;
        currentMotionValues[field] = value;
        MotionField motionField = (MotionField)field;
        ApplyMotionValue(motionField, value);
        PlayerPrefs.SetFloat(MotionPrefsPrefix + motionField, value);
        motionSettingsDirty = true;
        motionSaveTime = Time.unscaledTime + MotionSaveDelay;
        RefreshMotionField(field);
    }

    private void ApplyMotionValue(MotionField field, float value)
    {
        switch (field)
        {
            case MotionField.WaveTiltGain: waveTiltGain = value; break;
            case MotionField.TiltLimit: tiltLimit = value; break;
            case MotionField.ResponseTime: responseTime = value; break;
            case MotionField.MaxTiltSpeed: maxTiltSpeed = value; break;
            case MotionField.TurnRollGain: turnRollGain = value; break;
            case MotionField.TurnRollLimit: turnRollLimit = value; break;
            case MotionField.YawGain: yawGain = value; break;
            case MotionField.YawRateLimit: yawRateLimit = value; break;
            case MotionField.YawSlewRate: yawSlewRate = value; break;
            case MotionField.SurgeGain: accelerationGain.z = value; break;
            case MotionField.SurgeLimit: accelerationLimit.z = value; break;
            case MotionField.SwayGain: accelerationGain.x = value; break;
            case MotionField.SwayLimit: accelerationLimit.x = value; break;
            case MotionField.HeaveGain: accelerationGain.y = value; break;
            case MotionField.HeaveLimit: accelerationLimit.y = value; break;
            case MotionField.AccelerationSlewRate: accelerationSlewRate = value; break;
        }
    }
}
