using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(1000)]
public class DesktopMapView : MonoBehaviour
{
    [SerializeField] private Transform mapTarget;
    [SerializeField] private InputActionReference mapViewAction;
    [SerializeField, Min(1f)] private float turnSpeed = 180f;

    private TrackedPoseDriver poseDriver;
    private InputAction mapInput;
    private InputActionReference ownedReference;
    private Quaternion forwardRotation;
    private bool ownsRotation;
    private bool driverWasEnabled;
    public bool IsLookingAtMap { get; private set; }

    private void Awake()
    {
        poseDriver = GetComponent<TrackedPoseDriver>();
    }

    private void OnEnable()
    {
        if (mapViewAction == null)
        {
            var follow = GetComponentInParent<VRPlayerShipFollow>();
            var ship = follow != null && follow.ship != null ? follow.ship.GetComponent<ShipController>() : null;
            var source = ship != null ? ship.throttleAction : null;
            var action = source != null && source.action != null
                ? source.action.actionMap.FindAction("Map View", false) : null;
            if (action != null)
            {
                ownedReference = InputActionReference.Create(action);
                mapViewAction = ownedReference;
            }
        }
        mapInput = GameInputActions.Acquire(mapViewAction);
        if (mapInput != null) mapInput.performed += OnMapView;
    }

    private void OnMapView(InputAction.CallbackContext context)
    {
        ToggleMapView();
    }

    internal static bool HasHeadTracking => XRSettings.isDeviceActive ||
        UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.Head).isValid;

    public void ToggleMapView()
    {
        if (!isActiveAndEnabled || !GameManager.CanPlay || HasHeadTracking)
            return;
        if (mapTarget == null)
        {
            var map = FindFirstObjectByType<ShipWorldMap>();
            if (map != null) mapTarget = map.transform;
        }
        if (mapTarget == null)
            return;
        if (!ownsRotation)
        {
            forwardRotation = transform.localRotation;
            driverWasEnabled = poseDriver != null && poseDriver.enabled;
            if (poseDriver != null) poseDriver.enabled = false;
            ownsRotation = true;
        }
        IsLookingAtMap = !IsLookingAtMap;
    }

    private void LateUpdate()
    {
        if (!ownsRotation)
            return;
        if (!GameManager.CanPlay || HasHeadTracking || mapTarget == null)
        {
            ResetView();
            return;
        }
        Quaternion targetRotation = forwardRotation;
        if (IsLookingAtMap)
        {
            Vector3 target = mapTarget is RectTransform rect
                ? rect.TransformPoint(rect.rect.center) : mapTarget.position;
            Vector3 direction = target - transform.position;
            if (direction.sqrMagnitude > 0.0001f)
            {
                Quaternion worldRotation = Quaternion.LookRotation(direction, Vector3.up);
                targetRotation = transform.parent != null
                    ? Quaternion.Inverse(transform.parent.rotation) * worldRotation : worldRotation;
            }
        }
        transform.localRotation = Quaternion.RotateTowards(transform.localRotation,
            targetRotation, Mathf.Max(1f, turnSpeed) * Time.deltaTime);
        if (!IsLookingAtMap && Quaternion.Angle(transform.localRotation, forwardRotation) < 0.01f)
            ResetView();
    }

    public void ResetView()
    {
        if (!ownsRotation)
            return;
        transform.localRotation = forwardRotation;
        if (poseDriver != null) poseDriver.enabled = driverWasEnabled;
        IsLookingAtMap = false;
        ownsRotation = false;
    }

    private void OnDisable()
    {
        if (mapInput != null) mapInput.performed -= OnMapView;
        GameInputActions.Release(mapInput);
        mapInput = null;
        ResetView();
    }

    private void OnDestroy()
    {
        if (ownedReference != null) Destroy(ownedReference);
    }
}
