using UnityEngine;

[DisallowMultipleComponent]
public class PlayerHitFeedback : MonoBehaviour
{
    private AudioSource source;
    private VRPlayerShipFollow follow;
    private float nextHitTime;
    private bool paused;

    private void Awake()
    {
        var clip = Resources.Load<AudioClip>("PlayerFeedback/HullHit");
        if (clip == null) return;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 0.65f;
        source.outputAudioMixerGroup = GameSettings.Instance != null ? GameSettings.Instance.SfxGroup : null;
        source.clip = clip;
    }

    public void Play(float damage, float maximumHealth)
    {
        if (damage <= 0f || Time.time < nextHitTime) return;
        nextHitTime = Time.time + .3f;
        if (follow == null || follow.ship != transform)
            foreach (var candidate in FindObjectsByType<VRPlayerShipFollow>(FindObjectsSortMode.None))
                if (candidate.ship == transform) { follow = candidate; break; }
        if (follow != null) follow.ShakeOnHit(Mathf.Clamp01(.35f + damage / Mathf.Max(1f, maximumHealth) * 4f));
        SendHaptics("hull_hit", Mathf.Clamp01(.25f + damage / Mathf.Max(1f, maximumHealth) * 3f));
        if (source != null)
        {
            source.outputAudioMixerGroup = GameSettings.Instance != null ? GameSettings.Instance.SfxGroup : null;
            source.Play();
        }
    }

    public void PlayCannonRecoil() => SendHaptics("cannon_recoil", .35f);

    private void SendHaptics(string eventId, float strength)
    {
        if (!GameManager.CanPlay || System.Environment.GetEnvironmentVariable("STORM_DISABLE_HARDWARE") == "1") return;
        foreach (var device in UnityEngine.InputSystem.InputSystem.devices)
            if (device is UnityEngine.InputSystem.XR.XRControllerWithRumble controller)
                controller.SendImpulse(Mathf.Clamp01(strength * .5f), .12f);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        var wheel = LogitechG29.Runtime.LogitechG29.Current;
        if (wheel != null && wheel.IsConnected)
            wheel.PlayFontalCollisionForce(Mathf.Clamp(Mathf.RoundToInt(strength * 35f), 1, 35));
#if STORM_BHAPTICS
        Bhaptics.SDK2.BhapticsLibrary.Play(eventId, intensity: strength, requestId: 1);
#endif
#endif
    }

    private void Update()
    {
        bool shouldPause = GameManager.Instance != null && GameManager.Instance.CurrentState == GameManager.GameState.Paused;
        if (source == null || paused == shouldPause) return;
        if (shouldPause) source.Pause(); else source.UnPause();
        paused = shouldPause;
    }
}
