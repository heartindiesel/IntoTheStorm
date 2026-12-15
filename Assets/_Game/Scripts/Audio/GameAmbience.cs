using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class GameAmbience : MonoBehaviour
{
    public AudioClip ambience;
    [Range(0f, 1f)] public float volume = 0.35f;

    private AudioSource source;
    private GameManager manager;
    private bool initialized;
    private bool paused;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;
        source.dopplerLevel = 0f;
        source.Stop();
    }

    private void Start()
    {
        initialized = true;
        StartForCurrentState();
    }

    private void OnEnable()
    {
        if (initialized)
            StartForCurrentState();
    }

    private void StartForCurrentState()
    {
        manager = GameManager.Instance;
        if (manager != null)
        {
            manager.GameStarted += BeginGame;
            manager.StateChanged += OnStateChanged;
        }
        if (manager == null || manager.CurrentState == GameManager.GameState.Sailing ||
            manager.CurrentState == GameManager.GameState.Upgrading || manager.CurrentState == GameManager.GameState.Paused)
        {
            BeginGame();
            if (manager != null)
                OnStateChanged(manager.CurrentState);
        }
    }

    public void BeginGame()
    {
        source.Stop();
        paused = false;
        source.clip = ambience;
        source.volume = volume;
        if (ambience != null)
            source.Play();
    }

    private void Update()
    {
        source.volume = volume;
    }

    private void OnStateChanged(GameManager.GameState state)
    {
        if (state == GameManager.GameState.GameOver || state == GameManager.GameState.Victory ||
            state == GameManager.GameState.Preparing)
        {
            source.Stop();
            return;
        }
        if (state == GameManager.GameState.Paused)
        {
            paused = true;
            source.Pause();
        }
        else if (paused)
        {
            paused = false;
            source.UnPause();
        }
    }

    private void OnDisable()
    {
        if (manager != null)
        {
            manager.GameStarted -= BeginGame;
            manager.StateChanged -= OnStateChanged;
        }
        manager = null;
        paused = false;
        if (source != null)
            source.Stop();
    }
}
