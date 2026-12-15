using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>Attach only to the main menu settings, not the pause panel.</summary>
public class GraphicsSettingsPanel : MonoBehaviour
{
    [SerializeField] private TMP_Dropdown graphicsDropdown;
    private GameSettings settings;

    private void OnEnable()
    {
        settings = GameSettings.Instance;
        if (settings == null || graphicsDropdown == null) return;
        graphicsDropdown.ClearOptions();
        graphicsDropdown.AddOptions(new List<string> { "Low", "Normal", "High" });
        if (graphicsDropdown.template != null)
            graphicsDropdown.template.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 240f);
        Refresh();
        settings.Changed += Refresh;
        graphicsDropdown.onValueChanged.AddListener(settings.SetGraphics);
    }

    private void Refresh()
    {
        if (settings != null && graphicsDropdown != null)
            graphicsDropdown.SetValueWithoutNotify(settings.GraphicsOptionIndex);
    }

    private void OnDisable()
    {
        if (settings == null || graphicsDropdown == null) return;
        settings.Changed -= Refresh;
        graphicsDropdown.onValueChanged.RemoveListener(settings.SetGraphics);
        settings.Save();
        settings = null;
    }
}
