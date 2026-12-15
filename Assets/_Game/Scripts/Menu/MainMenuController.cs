using UnityEngine;

public class MainMenuController : MonoBehaviour
{
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject settingsPanel;
    private readonly KeyboardMenuNavigation menuNavigation = new();

    private void OnEnable() => menuNavigation.Enable(BackFromSettings);
    private void OnDisable() => menuNavigation.Disable();

    private void Start()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.EnterMainMenu();
        else
            Time.timeScale = 1f;
        ConfigureMainPanelNavigation();
        CloseSettings();
    }

    private void ConfigureMainPanelNavigation()
    {
        if (mainPanel == null) return;
        var play = mainPanel.transform.Find("Play Button")?.GetComponent<UnityEngine.UI.Button>();
        var settings = mainPanel.transform.Find("Settings Button")?.GetComponent<UnityEngine.UI.Button>();
        var quit = mainPanel.transform.Find("Quit Button")?.GetComponent<UnityEngine.UI.Button>();
        if (play == null || settings == null || quit == null) return;
        SetVerticalNeighbors(play, quit, settings);
        SetVerticalNeighbors(settings, play, quit);
        SetVerticalNeighbors(quit, settings, play);
    }

    private static void SetVerticalNeighbors(UnityEngine.UI.Button button, UnityEngine.UI.Button up, UnityEngine.UI.Button down)
    {
        var navigation = button.navigation;
        navigation.mode = UnityEngine.UI.Navigation.Mode.Explicit;
        navigation.selectOnUp = up;
        navigation.selectOnDown = down;
        button.navigation = navigation;
    }

    public void OpenSettings()
    {
        if (settingsPanel == null) return;
        if (mainPanel != null) mainPanel.SetActive(false);
        settingsPanel.SetActive(true);
        KeyboardMenuNavigation.SelectFirst(settingsPanel);
    }

    public void CloseSettings()
    {
        if (settingsPanel != null) settingsPanel.SetActive(false);
        if (mainPanel != null) mainPanel.SetActive(true);
        KeyboardMenuNavigation.SelectFirst(mainPanel);
        GameSettings.Instance?.Save();
    }

    private void BackFromSettings()
    {
        if (settingsPanel != null && settingsPanel.activeInHierarchy)
            CloseSettings();
    }

    private void Update()
    {
        menuNavigation.Process(settingsPanel != null && settingsPanel.activeInHierarchy ? settingsPanel : mainPanel);
    }

    public void Play()
    {
        ScenesManager.GetOrCreate().LoadGame();
    }

    public void Quit()
    {
        GameSettings.Instance?.Save();
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
