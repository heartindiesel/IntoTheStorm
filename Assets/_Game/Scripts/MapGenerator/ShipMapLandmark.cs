using UnityEngine;


public class ShipMapLandmark : MonoBehaviour
{
    public enum LandmarkKind { Island, Obstacle, Ability }
    public LandmarkKind kind;
    public bool hideOnMap;
    [Tooltip("Show even a small obstacle or one without a solid collider.")]
    public bool alwaysShow;
    [Tooltip("Optional world-space footprint in metres (X / Z). Zero uses solid collider bounds.")]
    public Vector2 footprintOverride;
    [Header("Map Icons (optional)")]
    public Sprite mapIcon;
    public Sprite capturedMapIcon;

    public bool TryGetFootprint(out Bounds bounds, out bool hasSolidCollider)
    {
        bounds = new Bounds(transform.position, Vector3.zero);
        hasSolidCollider = false;
        foreach (Collider collider in GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger)
                continue;
            if (!hasSolidCollider) bounds = collider.bounds;
            else bounds.Encapsulate(collider.bounds);
            hasSolidCollider = true;
        }

        if (!hasSolidCollider)
        {
            bool foundRenderer = false;
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>())
            {
                if (!renderer.enabled || renderer is ParticleSystemRenderer)
                    continue;
                if (!foundRenderer) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                foundRenderer = true;
            }
        }
        if (footprintOverride.x > 0 && footprintOverride.y > 0)
            bounds = new Bounds(transform.position, new Vector3(footprintOverride.x, 0, footprintOverride.y));
        return !hideOnMap;
    }
}
