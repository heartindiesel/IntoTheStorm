using System;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AudioSource))]
public class GameplayAudioEmitter : MonoBehaviour
{
    public enum PlaybackMode { Loop, RandomCalls, RogueWave }
    public PlaybackMode playbackMode;
    public RogueWaveController rogueWave;
    [Min(.1f)] public float minimumCallInterval = 12f;
    [Min(.1f)] public float maximumCallInterval = 25f;
    private AudioSource source;
    private System.Random random;
    private float nextCall;
    private bool paused;
    private WaveSystem waveWater;

    internal static bool IsFinished => GameManager.Instance != null &&
        (GameManager.Instance.CurrentState == GameManager.GameState.GameOver ||
         GameManager.Instance.CurrentState == GameManager.GameState.Victory ||
         GameManager.Instance.CurrentState == GameManager.GameState.Preparing ||
         GameManager.Instance.CurrentState == GameManager.GameState.MainMenu);

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        random = new System.Random(Guid.NewGuid().GetHashCode());
        if (playbackMode == PlaybackMode.RogueWave && rogueWave == null)
            rogueWave = GetComponentInParent<RogueWaveController>();
        if (rogueWave != null) waveWater = rogueWave.GetComponent<WaveSystem>();
    }

    private void OnEnable()
    {
        paused = false;
        if (random != null) nextCall = NextDelay() * .5f;
    }

    private float NextDelay() => Mathf.Lerp(Mathf.Max(.1f, minimumCallInterval),
        Mathf.Max(minimumCallInterval, maximumCallInterval), (float)random.NextDouble());

    private void Update()
    {
        if (IsFinished)
        {
            source.Stop();
            paused = false;
            return;
        }
        if (!GameManager.CanPlay)
        {
            if (!paused) source.Pause();
            paused = true;
            return;
        }
        if (paused)
        {
            source.UnPause();
            paused = false;
        }
        if (playbackMode == PlaybackMode.RogueWave)
        {
            if (rogueWave == null || !rogueWave.IsActive)
            {
                source.Stop();
                return;
            }
            SeaDisturbance wave = rogueWave.GetDisturbance();
            transform.position = new Vector3(wave.centre.x, waveWater.waterLevel + wave.amplitude, wave.centre.y);
        }
        if (source.clip == null) return;
        if (playbackMode == PlaybackMode.RandomCalls)
        {
            source.loop = false;
            nextCall -= Time.deltaTime;
            if (nextCall <= 0f && !source.isPlaying)
            {
                source.Play();
                nextCall = NextDelay();
            }
        }
        else
        {
            source.loop = true;
            if (!source.isPlaying) source.Play();
        }
    }

    private void OnDisable()
    {
        if (source != null) source.Stop();
        paused = false;
    }
}
