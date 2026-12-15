using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-150)]
public class ScenesManager : MonoBehaviour
{
    public enum SceneRole { Gameplay, MainMenu }
    public static ScenesManager Instance { get; private set; }

    [Header("Scenes — names or full asset paths from Build Settings")]
    [SerializeField] private string gameScene = "MainScene";
    [SerializeField] private string mainMenuScene = "MainMenu";

    public bool IsLoading { get; private set; }
    public float LoadingProgress => operation != null ? Mathf.Clamp01(operation.progress / 0.9f) : 0f;
    public event Action<string> LoadingStarted;
    public event Action<Scene> LoadingFinished;
    public event Action<string> LoadingFailed;

    private AsyncOperation operation;
    private string targetScene;
    private SceneRole targetRole;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    public static ScenesManager GetOrCreate()
    {
        if (Instance == null)
            new GameObject("Scenes Manager").AddComponent<ScenesManager>();
        return Instance;
    }

    public bool LoadGame() => LoadScene(gameScene, SceneRole.Gameplay);
    public bool LoadMainMenu() => LoadScene(mainMenuScene, SceneRole.MainMenu);
    public bool ReloadCurrentScene()
    {
        SceneRole role = GameManager.Instance != null &&
            GameManager.Instance.CurrentState == GameManager.GameState.MainMenu
            ? SceneRole.MainMenu : SceneRole.Gameplay;
        return LoadScene(SceneManager.GetActiveScene().path, role);
    }

    public bool LoadScene(string sceneName, SceneRole role = SceneRole.Gameplay)
    {
        if (IsLoading || (ScreenFade.Instance != null && ScreenFade.Instance.IsTransitioning)) return false;
        if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Fail($"Scene '{sceneName}' must be included in Build Settings.");
            return false;
        }

        GameSettings.Instance?.Save();
        IsLoading = true;
        targetScene = sceneName;
        targetRole = role;
        bool loaded = false;
        bool accepted = ScreenFade.GetOrCreate().Transition(() => LoadRoutine(sceneName, () => loaded = true), () =>
        {
            operation = null;
            IsLoading = false;
            if (loaded) LoadingFinished?.Invoke(SceneManager.GetActiveScene());
        });
        if (!accepted)
        {
            IsLoading = false;
            return false;
        }
        LoadingStarted?.Invoke(sceneName);
        return true;
    }

    private IEnumerator LoadRoutine(string sceneName, Action loaded)
    {
        GameManager manager = GameManager.Instance;
        GameManager.GameState previousState = manager != null ? manager.CurrentState : GameManager.GameState.Preparing;
        float previousTimeScale = Time.timeScale;
        if (manager != null) manager.SetState(GameManager.GameState.Preparing);
        else Time.timeScale = 0f;
        string failure = null;
        try
        {
            operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation == null) throw new InvalidOperationException("Unity did not create a scene loading operation.");
        }
        catch (Exception error)
        {
            operation = null;
            if (manager != null) manager.SetState(previousState);
            Time.timeScale = previousTimeScale;
            failure = error.Message;
        }
        if (failure != null) { Fail(failure); yield break; }
        yield return operation;
        loaded();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!IsLoading || mode != LoadSceneMode.Single || (scene.path != targetScene && scene.name != targetScene))
            return;

        // Scene Awake/OnEnable already ran; Start hasn't run yet.
        // Keep the loading guard during state notifications to prevent nested transitions.
        GameManager manager = GameManager.Instance;
        if (targetRole == SceneRole.Gameplay)
        {
            if (manager != null) manager.BeginNewRun();
            else Time.timeScale = 1f;
        }
        else
        {
            if (manager != null) manager.EnterMainMenu();
            else Time.timeScale = 1f;
        }
    }

    private void Fail(string message)
    {
        Debug.LogError($"ScenesManager: {message}", this);
        LoadingFailed?.Invoke(message);
    }

    private void OnDestroy()
    {
        if (Instance != this) return;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Instance = null;
    }
}
