using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;

public class PauseMenuController : MonoBehaviour
{
    private struct MenuItem
    {
        public Selectable selectable;
        public float x;
    }

    [SerializeField] private GameObject pausePanel;
    [SerializeField] private InputActionReference pauseAction;
    [SerializeField] private bool escapeKeyFallback = true;
    private GameManager manager;
    private InputAction sharedPauseAction;
    private InputAction defaultPauseAction;
    private InputAction controllerPauseAction;
    [SerializeField] private TMPro.TextMeshProUGUI abilityDetails;
    private bool navigationReady;
    private readonly KeyboardMenuNavigation menuNavigation = new();

    public static bool ShowsRoom(GameManager.GameState state)
    {
        return state == GameManager.GameState.Paused || state == GameManager.GameState.Victory ||
            state == GameManager.GameState.GameOver;
    }

    private void OnEnable()
    {
        menuNavigation.Enable(Resume);
        manager = GameManager.Instance;
        if (manager != null) manager.StateChanged += Refresh;
        if (pauseAction != null)
        {
            sharedPauseAction = GameInputActions.Acquire(pauseAction);
            if (sharedPauseAction != null) sharedPauseAction.performed += OnPause;
        }
        else
        {
            defaultPauseAction = new InputAction("Pause", InputActionType.Button, "<XRController>{LeftHand}/menuButton");
            defaultPauseAction.performed += OnPause;
            defaultPauseAction.Enable();
        }
        controllerPauseAction = new InputAction("Controller Pause", InputActionType.Button);
        controllerPauseAction.AddBinding("<Gamepad>/start");
        controllerPauseAction.AddBinding("<LogitechG29>/optionsButton");
        controllerPauseAction.performed += OnPause;
        controllerPauseAction.Enable();
        Refresh(manager != null ? manager.CurrentState : GameManager.GameState.Preparing);
    }

    private void Update()
    {
        if (escapeKeyFallback && pauseAction == null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            TogglePause();
        if (pausePanel != null && pausePanel.activeInHierarchy && !navigationReady)
        {
            navigationReady = ConfigureNavigation();
        }
        else if (pausePanel == null || !pausePanel.activeInHierarchy) navigationReady = false;
        menuNavigation.Process(pausePanel);
    }

    private bool ConfigureNavigation()
    {
        var events = UnityEngine.EventSystems.EventSystem.current;
        if (events == null) return false;

        var itemsByRow = new Dictionary<int, List<MenuItem>>();
        var rowHeights = new List<int>();
        foreach (Selectable item in pausePanel.GetComponentsInChildren<Selectable>())
        {
            if (!item.IsActive() || !item.IsInteractable()) continue;
            Vector3 position = pausePanel.transform.InverseTransformPoint(item.transform.position);
            int height = Mathf.RoundToInt(position.y);
            if (!itemsByRow.TryGetValue(height, out var row))
            {
                row = new List<MenuItem>();
                itemsByRow.Add(height, row);
                rowHeights.Add(height);
            }

            int insertAt = row.Count;
            while (insertAt > 0 && row[insertAt - 1].x > position.x)
                insertAt--;
            row.Insert(insertAt, new MenuItem { selectable = item, x = position.x });
        }
        rowHeights.Sort();
        rowHeights.Reverse();

        for (int y = 0; y < rowHeights.Count; y++)
        {
            List<MenuItem> row = itemsByRow[rowHeights[y]];
            for (int x = 0; x < row.Count; x++)
            {
                Selectable item = row[x].selectable;
                float positionX = row[x].x;
                var navigation = item.navigation;
                navigation.mode = Navigation.Mode.Explicit;
                navigation.selectOnUp = y > 0 ? ClosestInRow(itemsByRow[rowHeights[y - 1]], positionX) : null;
                navigation.selectOnDown = y + 1 < rowHeights.Count ? ClosestInRow(itemsByRow[rowHeights[y + 1]], positionX) : null;
                navigation.selectOnLeft = x > 0 ? row[x - 1].selectable : null;
                navigation.selectOnRight = x + 1 < row.Count ? row[x + 1].selectable : null;
                item.navigation = navigation;
            }
        }

        var resume = pausePanel.transform.Find("Resume Button")?.GetComponent<Selectable>();
        if (resume != null && resume.IsActive() && resume.IsInteractable())
            events.SetSelectedGameObject(resume.gameObject);
        else if (rowHeights.Count > 0)
            events.SetSelectedGameObject(itemsByRow[rowHeights[0]][0].selectable.gameObject);
        return true;
    }

    private static Selectable ClosestInRow(List<MenuItem> row, float x)
    {
        MenuItem closest = row[0];
        float closestDistance = Mathf.Abs(closest.x - x);
        for (int i = 1; i < row.Count; i++)
        {
            float distance = Mathf.Abs(row[i].x - x);
            if (distance >= closestDistance) continue;
            closest = row[i];
            closestDistance = distance;
        }
        return closest.selectable;
    }

    private void OnPause(InputAction.CallbackContext context) => TogglePause();
    public void TogglePause()
    {
        if (manager == null) return;
        if (manager.CurrentState == GameManager.GameState.Paused) Resume();
        else Pause();
    }
    public void Pause()
    {
        if (manager == null || (manager.CurrentState != GameManager.GameState.Sailing && manager.CurrentState != GameManager.GameState.Upgrading)) return;
        ScreenFade.GetOrCreate().Transition(() => ChangePause(true));
    }
    public void Resume()
    {
        if (manager == null || manager.CurrentState != GameManager.GameState.Paused) return;
        ScreenFade.GetOrCreate().Transition(() => ChangePause(false));
    }
    private IEnumerator ChangePause(bool paused)
    {
        if (manager != null)
        {
            if (paused) manager.PauseGame();
            else { GameSettings.Instance?.Save(); manager.ResumeGame(); }
        }
        yield break;
    }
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

    private void Refresh(GameManager.GameState state)
    {
        if (pausePanel == null) return;
        bool terminal = state == GameManager.GameState.Victory || state == GameManager.GameState.GameOver;
        var title = pausePanel.transform.Find("Title")?.GetComponent<TMPro.TMP_Text>();
        if (title != null)
        {
            title.text = "PAUSED";
            if (state == GameManager.GameState.Victory) title.text = "VICTORY";
            if (state == GameManager.GameState.GameOver) title.text = "GAME OVER";
        }
        var hint = pausePanel.transform.Find("Hint")?.GetComponent<TMPro.TMP_Text>();
        if (hint != null) hint.text = terminal ? "Restart or return to the main menu" : "Select Resume or press your pause button again";
        if (abilityDetails != null)
        {
            bool paused = state == GameManager.GameState.Paused;
            if (paused)
            {
                var ability = FindFirstObjectByType<ShipAbilityController>();
                abilityDetails.text = "NO ABILITY HELD\nSail into a rainbow crate to get one.";
                if (ability != null && ability.HeldAbility != ShipAbilityController.Ability.None)
                {
                    var hints = ability.GetComponent<GameplayHints>();
                    string buttonName = hints != null ? hints.AbilityButton() : "ability button";
                    abilityDetails.text = ShipAbilityController.GetAbilityName(ability.HeldAbility) + "\n" +
                        ability.GetAbilityDescription(ability.HeldAbility) + "\nUse: " + buttonName;
                }
            }
            abilityDetails.transform.parent.gameObject.SetActive(paused);
        }
        foreach (var button in pausePanel.GetComponentsInChildren<UnityEngine.UI.Button>(true))
        {
            for (int i = 0; i < button.onClick.GetPersistentEventCount(); i++)
                if (button.onClick.GetPersistentMethodName(i) == nameof(Resume))
                {
                    button.gameObject.SetActive(!terminal);
                    break;
                }
        }
        pausePanel.SetActive(ShowsRoom(state));
        navigationReady = false;
    }

    private void OnDisable()
    {
        menuNavigation.Disable();
        if (manager != null) manager.StateChanged -= Refresh;
        if (sharedPauseAction != null)
        {
            sharedPauseAction.performed -= OnPause;
            GameInputActions.Release(sharedPauseAction);
        }
        sharedPauseAction = null;
        if (controllerPauseAction != null)
        {
            controllerPauseAction.performed -= OnPause;
            controllerPauseAction.Dispose();
            controllerPauseAction = null;
        }
        if (defaultPauseAction != null)
        {
            defaultPauseAction.performed -= OnPause;
            defaultPauseAction.Dispose();
            defaultPauseAction = null;
        }
    }
}
