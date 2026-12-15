using UnityEngine;

/// <summary>Keep this on an always-active object outside the controlled controller roots.</summary>
public class MenuControllerRig : MonoBehaviour
{
    [SerializeField] private bool mainMenuScene;
    [Tooltip("Controller roots, visuals and UI rays that are disabled during gameplay.")]
    [SerializeField] private GameObject[] controllerObjects;
    [Tooltip("Disabled UI interactors, ray visuals and tracking components to enable in menus.")]
    [SerializeField] private Behaviour[] controllerBehaviours;
    [Tooltip("Model renderers that are disabled separately from their GameObjects.")]
    [SerializeField] private Renderer[] controllerRenderers;
    [Tooltip("Components such as XRInputModalityManager which otherwise hide the controllers automatically.")]
    [SerializeField] private Behaviour[] automaticModeSwitchers;
    private bool[] previousSwitcherStates;

    private void OnEnable()
    {
        previousSwitcherStates = new bool[automaticModeSwitchers != null ? automaticModeSwitchers.Length : 0];
        for (int i = 0; i < previousSwitcherStates.Length; i++)
        {
            Behaviour behaviour = automaticModeSwitchers[i];
            if (behaviour == null || behaviour == this) continue;
            previousSwitcherStates[i] = behaviour.enabled;
            behaviour.enabled = false;
        }
        Apply();
    }

    // XR modality managers can change activation independently of GameManager.
    private void LateUpdate() => Apply();

    private void Apply()
    {
        GameManager manager = GameManager.Instance;
        bool menu = mainMenuScene || (manager != null &&
            (manager.CurrentState == GameManager.GameState.MainMenu || manager.CurrentState == GameManager.GameState.Paused ||
             manager.CurrentState == GameManager.GameState.Upgrading || manager.CurrentState == GameManager.GameState.Victory ||
             manager.CurrentState == GameManager.GameState.GameOver));
        if (controllerObjects != null)
        foreach (GameObject target in controllerObjects)
        {
            if (target == null || transform.IsChildOf(target.transform)) continue;
            if (target.activeSelf != menu) target.SetActive(menu);
        }
        if (controllerBehaviours != null)
        foreach (Behaviour target in controllerBehaviours)
            if (target != null && target != this && target.enabled != menu) target.enabled = menu;
        if (controllerRenderers != null)
        foreach (Renderer target in controllerRenderers)
            if (target != null && target.enabled != menu) target.enabled = menu;
    }

    private void OnDisable()
    {
        if (previousSwitcherStates == null || automaticModeSwitchers == null) return;
        for (int i = 0; i < Mathf.Min(previousSwitcherStates.Length, automaticModeSwitchers.Length); i++)
            if (automaticModeSwitchers[i] != null && automaticModeSwitchers[i] != this)
                automaticModeSwitchers[i].enabled = previousSwitcherStates[i];
    }
}
