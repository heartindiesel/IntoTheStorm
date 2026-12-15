using System;
using System.Collections;
using UnityEngine;

public class ScreenFade : MonoBehaviour
{
    public static ScreenFade Instance { get; private set; }
    [SerializeField, Min(0f)] private float fadeDuration = .3f;
    [SerializeField, Min(0.1f)] private float cameraWaitTimeout = 5f;
    [SerializeField] private Canvas canvas;
    [SerializeField] private CanvasGroup group;
    public bool IsTransitioning { get; private set; }
    public float Alpha => group != null ? group.alpha : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        var fade = GetOrCreate();
        fade.IsTransitioning = true;
        fade.StartCoroutine(fade.Reveal());
    }

    public static ScreenFade GetOrCreate()
    {
        if (Instance == null)
            Instantiate(Resources.Load<ScreenFade>("Screen Fade"));
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        FollowCamera();
        Application.onBeforeRender += FollowCamera;
    }

    public bool Transition(Func<IEnumerator> action, Action completed = null)
    {
        if (IsTransitioning || action == null) return false;
        IsTransitioning = true;
        StartCoroutine(Run(action, completed));
        return true;
    }

    private IEnumerator Run(Func<IEnumerator> action, Action completed)
    {
        try
        {
            yield return FadeTo(1f);
            yield return null;
            yield return action();
            yield return WaitForScene();
            yield return FadeTo(0f);
        }
        finally
        {
            group.alpha = 0f;
            IsTransitioning = false;
            completed?.Invoke();
        }
    }

    private IEnumerator Reveal()
    {
        try
        {
            yield return WaitForScene();
            yield return FadeTo(0f);
        }
        finally
        {
            group.alpha = 0f;
            IsTransitioning = false;
        }
    }

    private IEnumerator WaitForScene()
    {
        float deadline = Time.realtimeSinceStartup + Mathf.Max(0.1f, cameraWaitTimeout);
        while (Camera.main == null && Time.realtimeSinceStartup < deadline) yield return null;
        if (Camera.main == null)
        {
            Debug.LogWarning("ScreenFade: no active MainCamera; releasing the transition.", this);
            yield break;
        }
        FollowCamera();
        yield return null;
        yield return null;
        yield return new WaitForSecondsRealtime(.1f);
    }

    private IEnumerator FadeTo(float target)
    {
        float start = group.alpha;
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            group.alpha = Mathf.Lerp(start, target, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / fadeDuration)));
            FollowCamera();
            yield return null;
        }
        group.alpha = target;
    }

    private void LateUpdate() => FollowCamera();

    private void FollowCamera()
    {
        var camera = Camera.main;
        if (camera == null || canvas == null) return;
        float distance = Mathf.Max(.15f, camera.nearClipPlane + .05f);
        canvas.worldCamera = camera;
        canvas.transform.SetPositionAndRotation(camera.transform.position + camera.transform.forward * distance, camera.transform.rotation);
        canvas.transform.localScale = Vector3.one;
        ((RectTransform)canvas.transform).sizeDelta = Vector2.one * distance * 20f;
    }

    private void OnDestroy()
    {
        Application.onBeforeRender -= FollowCamera;
        if (Instance == this) Instance = null;
    }
}
