using System;
using UnityEngine;
using UnityEngine.Audio;

[Serializable]
public class GameSoundEffect
{
    public AudioClip clip;
    [Tooltip("Optional AudioSource template. Assign its AudioClip and 3D settings in the Inspector. Playback survives destruction of the owner.")]
    public AudioSource source;
    [Range(0f, 1f)] public float volume = 0.8f;
    [Range(0.1f, 3f)] public float pitch = 1f;
    [Min(0.1f)] public float minDistance = 2f;
    [Min(1f)] public float maxDistance = 100f;
    public AudioMixerGroup outputGroup;

    public AudioSource PlayAt(Vector3 position, float volumeScale = 1f)
    {
        AudioClip playbackClip = clip;
        if (playbackClip == null && source != null)
            playbackClip = source.clip;
        float playbackVolume = source != null ? source.volume : volume;
        if (playbackClip == null || playbackVolume <= 0f || volumeScale <= 0f)
            return null;

        var sound = new GameObject(playbackClip.name + " Sound", typeof(AudioSource));
        sound.transform.position = position;
        var playback = sound.GetComponent<AudioSource>();
        playback.playOnAwake = false;
        playback.clip = playbackClip;
        playback.volume = Mathf.Clamp01(playbackVolume * volumeScale);
        playback.pitch = Mathf.Clamp(source != null ? source.pitch : pitch, 0.1f, 3f);
        playback.spatialBlend = source != null ? source.spatialBlend : 1f;
        playback.dopplerLevel = source != null ? source.dopplerLevel : 0f;
        playback.rolloffMode = source != null ? source.rolloffMode : AudioRolloffMode.Logarithmic;
        playback.minDistance = Mathf.Max(0.1f, source != null ? source.minDistance : minDistance);
        playback.maxDistance = Mathf.Max(playback.minDistance, source != null ? source.maxDistance : maxDistance);
        playback.outputAudioMixerGroup = source != null && source.outputAudioMixerGroup != null ? source.outputAudioMixerGroup : outputGroup;
        if (source != null)
        {
            playback.priority = source.priority;
            playback.spread = source.spread;
            playback.spatialize = source.spatialize;
            playback.panStereo = source.panStereo;
            playback.reverbZoneMix = source.reverbZoneMix;
            if (source.rolloffMode == AudioRolloffMode.Custom)
                playback.SetCustomCurve(AudioSourceCurveType.CustomRolloff, source.GetCustomCurve(AudioSourceCurveType.CustomRolloff));
        }
        playback.Play();
        sound.AddComponent<AudioOneShot>().ReleaseAfter(playbackClip.length / playback.pitch + 0.1f);
        return playback;
    }
}
