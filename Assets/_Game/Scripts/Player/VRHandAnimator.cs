using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Animator))]
public class VRHandAnimator : MonoBehaviour
{
    [SerializeField] private InputActionReference gripAction;
    [SerializeField] private InputActionReference triggerAction;
    [SerializeField] private InputActionReference indexTouchAction;
    [SerializeField] private InputActionReference thumbTouchAction;
    [SerializeField, Min(0f)] private float animationSpeed = 6f;

    private Animator animator;
    private InputAction grip, trigger, indexTouch, thumbTouch;
    private float flex, pinch, thumb, point;
    private static readonly int Flex = Animator.StringToHash("Flex");
    private static readonly int Pinch = Animator.StringToHash("Pinch");

    private void OnEnable()
    {
        animator = GetComponent<Animator>();
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        grip = GameInputActions.Acquire(gripAction);
        trigger = GameInputActions.Acquire(triggerAction);
        indexTouch = GameInputActions.Acquire(indexTouchAction);
        thumbTouch = GameInputActions.Acquire(thumbTouchAction);
    }

    private void Update()
    {
        UpdatePose(Time.unscaledDeltaTime);
    }

    private void UpdatePose(float deltaTime)
    {
        float step = Mathf.Max(0f, animationSpeed) * Mathf.Max(0f, deltaTime);
        flex = Mathf.MoveTowards(flex, Read(grip), step);
        pinch = Mathf.MoveTowards(pinch, Read(trigger), step);
        bool touchingIndex = Read(indexTouch) > .1f || pinch > .1f;
        bool touchingThumb = Read(thumbTouch) > .1f || flex > .1f;
        point = Mathf.MoveTowards(point, touchingIndex ? 0f : 1f, step);
        thumb = Mathf.MoveTowards(thumb, touchingThumb ? 0f : 1f, step);
        animator.SetFloat(Flex, flex);
        animator.SetFloat(Pinch, pinch);
        if (animator.layerCount > 1) animator.SetLayerWeight(1, thumb);
        if (animator.layerCount > 2) animator.SetLayerWeight(2, point);
    }

    private static float Read(InputAction action) => action != null && action.enabled
        ? Mathf.Clamp01(action.ReadValue<float>()) : 0f;

    private void OnDisable()
    {
        GameInputActions.Release(grip);
        GameInputActions.Release(trigger);
        GameInputActions.Release(indexTouch);
        GameInputActions.Release(thumbTouch);
        grip = trigger = indexTouch = thumbTouch = null;
    }
}
