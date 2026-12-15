using UnityEngine;

/// <summary>Scene-local UI entry point; scene references never survive scene unloading.</summary>
[DefaultExecutionOrder(-50)]
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }
    [SerializeField] private MainMenuController mainMenu;
    [SerializeField] private PauseMenuController pauseMenu;
    [Header("Boundary warning (world-space UI in VR)")]
    [SerializeField] private GameObject boundaryPanel;
    [SerializeField] private TMPro.TMP_Text boundaryText;
    [SerializeField] private UnityEngine.UI.Image boundaryBackground;
    [SerializeField] private Color warningColor = new Color(.35f, .18f, .03f, .95f);
    [SerializeField] private Color dangerColor = new Color(.4f, .04f, .03f, .95f);
    private GameManager game;
    private ShipBoundaryZone boundary;
    private bool settingsOpen;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        if (mainMenu == null) mainMenu = FindFirstObjectByType<MainMenuController>(FindObjectsInactive.Include);
        if (pauseMenu == null) pauseMenu = FindFirstObjectByType<PauseMenuController>(FindObjectsInactive.Include);
        HideBoundary();
    }
    private void Start()
    {
        game = GameManager.Instance;
        if (game != null) game.StateChanged += RefreshState;
        RefreshState(game != null ? game.CurrentState : GameManager.GameState.MainMenu);
    }

    // These methods can also be assigned directly to Button.onClick in the Inspector.
    public void OpenSettings()
    {
        if (mainMenu == null) return;
        settingsOpen = true;
        mainMenu.OpenSettings();
    }
    public void CloseSettings() { settingsOpen = false; mainMenu?.CloseSettings(); }
    public void TogglePause()
    {
        if (GameManager.Instance == null) return;
        if (GameManager.Instance.CurrentState == GameManager.GameState.Paused) Resume();
        else Pause();
    }
    public void Pause()
    {
        if (pauseMenu != null) pauseMenu.Pause();
        else GameManager.Instance?.PauseGame();
    }
    public void Resume()
    {
        if (pauseMenu != null) pauseMenu.Resume();
        else { GameSettings.Instance?.Save(); GameManager.Instance?.ResumeGame(); }
    }
    public void Play() => ScenesManager.GetOrCreate().LoadGame();
    public void Restart() => ScenesManager.GetOrCreate().ReloadCurrentScene();
    public void MainMenu() => ScenesManager.GetOrCreate().LoadMainMenu();
    public void Quit()
    {
        GameSettings.Instance?.Save();
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    public void ShowBoundary(ShipBoundaryZone zone)
    {
        boundary = zone;
        bool visible = zone != null && zone.State != ShipBoundaryZone.ZoneState.Safe && GameManager.CanPlay;
        if (boundaryPanel != null) boundaryPanel.SetActive(visible);
        if (!visible) return;
        if (boundaryBackground != null)
            boundaryBackground.color = zone.State == ShipBoundaryZone.ZoneState.Warning ? warningColor : dangerColor;
        if (boundaryText == null) return;
        switch (zone.State)
        {
            case ShipBoundaryZone.ZoneState.Warning:
                boundaryText.text = "Open Sea\nMap boundary ahead";
                break;
            case ShipBoundaryZone.ZoneState.Returning:
                boundaryText.text = $"Return to the map\nDamage starts in {Mathf.CeilToInt(zone.ReturnSeconds)}s";
                break;
            case ShipBoundaryZone.ZoneState.Damaging:
                boundaryText.text = $"Danger Zone — Turn Back!\nDamage: {zone.DamageFraction * 100f:0.#}% max health/s";
                break;
        }
    }
    public void HideBoundary()
    {
        boundary = null;
        if (boundaryPanel != null) boundaryPanel.SetActive(false);
    }
    private void RefreshState(GameManager.GameState state)
    {
        if (state == GameManager.GameState.Sailing) ShowBoundary(boundary);
        else if (boundaryPanel != null) boundaryPanel.SetActive(false);
        if (state != GameManager.GameState.MainMenu) settingsOpen = false;
    }
    public bool SettingsOpen => settingsOpen;
    private void OnDestroy()
    {
        if (game != null) game.StateChanged -= RefreshState;
        if (Instance == this) Instance = null;
    }
}
