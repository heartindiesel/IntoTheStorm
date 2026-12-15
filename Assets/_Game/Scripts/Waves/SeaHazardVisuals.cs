using UnityEngine;
using UnityEngine.Rendering;

internal static class SeaHazardVisuals
{
    public static LineRenderer CreateRibbon(Transform parent, Material material, string name, float width)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(parent, false);
        line.useWorldSpace = true;
        line.sharedMaterial = material;
        line.widthMultiplier = width;
        line.startWidth = line.endWidth = 1f;
        line.positionCount = 96;
        line.textureMode = LineTextureMode.Tile;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(new Color(.75f, .95f, 1f), 0f),
            new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f),
            new GradientAlphaKey(.85f, .15f), new GradientAlphaKey(.85f, .85f), new GradientAlphaKey(0f, 1f) });
        line.colorGradient = gradient;
        return line;
    }

    public static bool IsShip(Rigidbody body) => body != null && !body.isKinematic &&
        (body.GetComponent<ShipController>() != null || body.GetComponent<EnemyShipController>() != null);

    public static void DestroyRibbons(LineRenderer[] ribbons)
    {
        if (ribbons == null) return;
        foreach (var ribbon in ribbons)
            if (ribbon != null) Object.Destroy(ribbon.gameObject);
    }
}
