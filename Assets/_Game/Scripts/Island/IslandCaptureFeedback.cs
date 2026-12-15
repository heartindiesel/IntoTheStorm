using UnityEngine;

public class IslandCaptureFeedback : MonoBehaviour
{
    private const float Duration = 1.4f;
    private LineRenderer ring;
    private Material ringMaterial;
    private AudioSource sound;
    private Vector3 center;
    private float radius;
    private float elapsed;
    private bool soundPaused;

    public static void Play(Vector3 position, Collider captureZone)
    {
        var instance = new GameObject("Island Capture Feedback");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(instance, captureZone.gameObject.scene);
        var feedback = instance.AddComponent<IslandCaptureFeedback>();
        feedback.Initialize(position, captureZone);
    }

    private void Initialize(Vector3 position, Collider captureZone)
    {
        var water = FindFirstObjectByType<WaveSystem>();
        center = new Vector3(position.x, water != null ? water.waterLevel + 1f : position.y, position.z);
        radius = Mathf.Clamp(Mathf.Max(captureZone.bounds.extents.x, captureZone.bounds.extents.z), 8f, 70f);
        var shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            ringMaterial = new Material(shader);
            ring = gameObject.AddComponent<LineRenderer>();
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = 64;
            ring.widthMultiplier = 0.8f;
            ring.sharedMaterial = ringMaterial;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
        }
        var clip = Resources.Load<AudioClip>("IslandFeedback/Capture");
        if (clip != null)
        {
            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;
            sound.volume = 0.7f;
            sound.outputAudioMixerGroup = GameSettings.Instance != null ? GameSettings.Instance.SfxGroup : null;
            sound.clip = clip;
            sound.Play();
        }
        Draw(0f);
    }

    private void Update()
    {
        var game = GameManager.Instance;
        if (game != null && game.CurrentState == GameManager.GameState.Paused)
        {
            if (!soundPaused && sound != null && sound.isPlaying) sound.Pause();
            soundPaused = true;
            return;
        }
        if (soundPaused && sound != null) sound.UnPause();
        soundPaused = false;
        elapsed += Time.unscaledDeltaTime;
        Draw(Mathf.Clamp01(elapsed / Duration));
        if (elapsed >= Duration && (sound == null || !sound.isPlaying)) Destroy(gameObject);
    }

    private void Draw(float progress)
    {
        if (ring == null) return;
        float expansion = Mathf.Lerp(radius * 0.6f, radius * 1.2f, progress);
        float alpha = Mathf.Sin(progress * Mathf.PI) * 0.85f;
        ring.startColor = ring.endColor = new Color(0.55f, 0.95f, 1f, alpha);
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / ring.positionCount;
            ring.SetPosition(i, center + new Vector3(Mathf.Cos(angle) * expansion, progress * 1.5f, Mathf.Sin(angle) * expansion));
        }
    }

    private void OnDestroy()
    {
        if (ringMaterial != null) Destroy(ringMaterial);
    }
}
