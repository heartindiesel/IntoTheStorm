using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class BackgroundMusic : MonoBehaviour
{
    public AudioClip[] songs = new AudioClip[0];
    [Range(0f, 1f)] public float volume = 0.25f;

    private readonly List<AudioClip> playlist = new();
    private AudioSource source;
    private GameManager manager;
    private int nextSong;
    private AudioClip previousSong;
    private bool active;
    private bool paused;
    private bool initialized;

    public AudioClip CurrentSong => source != null ? source.clip : null;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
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
        previousSong = null;
        RefillPlaylist();
        active = playlist.Count > 0;
        PlayNextSong();
    }

    private void RefillPlaylist()
    {
        playlist.Clear();
        if (songs != null)
            foreach (AudioClip song in songs)
                if (song != null && !playlist.Contains(song))
                    playlist.Add(song);

        for (int i = playlist.Count - 1; i > 0; i--)
        {
            int other = Random.Range(0, i + 1);
            AudioClip song = playlist[i];
            playlist[i] = playlist[other];
            playlist[other] = song;
        }
        if (playlist.Count > 1 && playlist[0] == previousSong)
        {
            int other = Random.Range(1, playlist.Count);
            playlist[0] = playlist[other];
            playlist[other] = previousSong;
        }
        nextSong = 0;
    }

    private void PlayNextSong()
    {
        if (!active)
            return;
        if (nextSong >= playlist.Count)
            RefillPlaylist();
        while (nextSong < playlist.Count && playlist[nextSong] == null)
            nextSong++;
        if (nextSong >= playlist.Count)
        {
            active = false;
            return;
        }
        previousSong = playlist[nextSong++];
        source.clip = previousSong;
        source.volume = volume;
        source.Play();
    }

    private void Update()
    {
        source.volume = volume;
        if (active && !paused && !source.isPlaying && !AudioListener.pause)
            PlayNextSong();
    }

    private void OnStateChanged(GameManager.GameState state)
    {
        if (state == GameManager.GameState.GameOver || state == GameManager.GameState.Victory ||
            state == GameManager.GameState.Preparing)
        {
            active = false;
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
        active = false;
        paused = false;
        if (source != null)
            source.Stop();
    }
}
