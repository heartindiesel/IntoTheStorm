using UnityEngine;

[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public enum GameState
    {
        Preparing,
        Sailing,
        Paused,
        Victory,
        GameOver,
        Upgrading,
        MainMenu
    }

    [Header("Game State")]
    [SerializeField] private GameState currentState;

    [Header("Island Progress")]
    [SerializeField] private int capturedIslands = 0;
    [SerializeField] private int totalIslands = 3;

    public GameState CurrentState => currentState;
    public int CapturedIslands => capturedIslands;
    public int TotalIslands => totalIslands;
    private bool AllIslandsCaptured => totalIslands > 0 && capturedIslands >= totalIslands;
    public static bool CanPlay => Instance == null || Instance.currentState == GameState.Sailing;
    private GameState stateBeforePause;
    private bool runStarted;
    public event System.Action<GameState> StateChanged;
    public event System.Action GameStarted;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        // ScenesManager may already have started the run in sceneLoaded.
        if (!runStarted && currentState != GameState.MainMenu)
            BeginNewRun();
    }

    public void StartGame()
    {
        if (ScenesManager.Instance != null && ScenesManager.Instance.IsLoading)
            return;

        if (runStarted)
        {
            ScenesManager.GetOrCreate().ReloadCurrentScene();
            return;
        }

        BeginNewRun();
    }

    public void EnterMainMenu()
    {
        runStarted = false;
        SetState(GameState.MainMenu);
    }

    public void BeginNewRun()
    {
        runStarted = true;
        capturedIslands = 0;
        stateBeforePause = GameState.Sailing;
        GameStarted?.Invoke();
        SetState(GameState.Sailing);
    }

    public void StartSailing()
    {
        if (currentState == GameState.GameOver || currentState == GameState.Victory)
            return;

        if (AllIslandsCaptured)
        {
            CompleteGame();
            return;
        }

        SetState(GameState.Sailing);
    }

    public void ReachIsland()
    {
        if (currentState != GameState.Sailing)
            return;

        capturedIslands++;
        if (AllIslandsCaptured)
        {
            UpgradeManager.Instance?.SetRewardIsland(null);
            CompleteGame();
            return;
        }

        SetState(GameState.Upgrading);
        if (UpgradeManager.Instance == null || !UpgradeManager.Instance.OpenRoulette())
            StartSailing();
    }

    public void SetTotalIslands(int count)
    {
        totalIslands = Mathf.Max(0, count);
    }


    public void FinishUpgrade()
    {
        StartSailing();
    }

    public void PauseGame()
    {
        if (currentState == GameState.Paused || currentState == GameState.GameOver ||
            currentState == GameState.Victory || currentState == GameState.Preparing || currentState == GameState.MainMenu)
            return;

        stateBeforePause = currentState;
        SetState(GameState.Paused);
    }

    public void ResumeGame()
    {
        if (currentState != GameState.Paused)
            return;

        SetState(stateBeforePause);
    }

    public void GameOver()
    {
        SetState(GameState.GameOver);
    }

    public void CompleteGame()
    {
        SetState(GameState.Victory);
    }

    public void SetState(GameState newState)
    {
        currentState = newState;
        Time.timeScale = newState == GameState.Sailing || newState == GameState.MainMenu ? 1f : 0f;
        StateChanged?.Invoke(newState);
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;
        Instance = null;
        Time.timeScale = 1f;
    }
}
