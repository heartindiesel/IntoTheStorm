using UnityEngine;
using Unity.XR.CoreUtils;

public class VRPlayerHeight : MonoBehaviour
{
    [SerializeField] private XROrigin xrOrigin;
    private Transform heightOffset;
    private GameSettings settings;

    private void Awake()
    {
        if (xrOrigin == null) xrOrigin = GetComponent<XROrigin>();
        if (xrOrigin == null || xrOrigin.CameraFloorOffsetObject == null) return;
        Transform floorOffset = xrOrigin.CameraFloorOffsetObject.transform;
        heightOffset = new GameObject("Player Height Offset").transform;
        heightOffset.SetParent(floorOffset.parent, false);
        floorOffset.SetParent(heightOffset, false);
    }

    private void LateUpdate()
    {
        if (settings == null) settings = GameSettings.Instance;
        if (heightOffset == null) return;
        Vector3 worldOffset = Vector3.up * (settings != null ? settings.PlayerHeightOffset : 0f);
        heightOffset.localPosition = heightOffset.parent.InverseTransformVector(worldOffset);
    }

    private void OnDisable()
    {
        if (heightOffset != null) heightOffset.localPosition = Vector3.zero;
    }
}
