using System;
using System.Collections.Generic;
using UnityEngine;


[RequireComponent(typeof(UnityEngine.UI.RawImage))]
[ExecuteAlways]
public class ShipWorldMap : MonoBehaviour
{
    [Header("References")]
    public MapGenerator mapGenerator;
    public Transform playerShip;
    [Tooltip("Opaque depth-writing material so transparent water cannot show through the chart.")]
    public Material chartMaterial;

    [Header("Chart")]
    [Range(128, 1024)] public int resolution = 512;
    [Min(0.05f)] public float refreshInterval = 0.2f;
    [Tooltip("Small environment objects are omitted. Size = largest horizontal dimension in metres.")]
    [Min(0)] public float minimumObstacleSize = 8f;
    [Range(2, 12)] public int gridDivisions = 5;
    [Range(3, 20)] public int playerMarkerSize = 9;
    [Range(1, 8)] public int minimumLandmarkPixels = 3;

    [Header("Nearby Threats")]
    [Min(0f)] public float threatDetectionRadius = 50f;
    public Sprite enemyIcon;
    [Range(8, 96)] public int enemyIconSize = 14;
    public Color enemyColor = new Color(1f, 0.2f, 0.15f);

    [Header("Background")]
    [Tooltip("Optional chart artwork. Imported textures do not need Read/Write enabled.")]
    public Texture2D backgroundTexture;
    public bool showGrid = true;

    [Header("Icons (empty = colour marker)")]
    public Sprite playerIcon;
    public Sprite islandIcon;
    public Sprite capturedIslandIcon;
    public Sprite obstacleIcon;
    public Sprite whirlpoolIcon;
    public Sprite tornadoIcon;
    public Sprite abilityIcon;
    public Color abilityColor = new Color(0.2f, 1f, 0.9f);
    [Range(8, 96)] public int abilityIconSize = 18;
    [Range(8, 96)] public int landmarkIconSize = 28;
    [Range(8, 96)] public int obstacleIconSize = 10;
    [Range(8, 96)] public int playerIconSize = 30;
    public bool rotatePlayerIcon = true;
    public float playerIconAngleOffset;

    [Header("Colours")]
    public Color seaColor = new Color(0.08f, 0.19f, 0.25f);
    public Color gridColor = new Color(0.16f, 0.29f, 0.34f);
    public Color islandColor = new Color(0.87f, 0.72f, 0.38f);
    public Color capturedIslandColor = new Color(0.35f, 0.78f, 0.45f);
    public Color obstacleColor = new Color(0.6f, 0.63f, 0.65f);
    public Color playerColor = new Color(1f, 0.95f, 0.7f);
    public Color outsideMapColor = new Color(1f, 0.4f, 0.2f);

    private sealed class Marker
    {
        public ShipMapLandmark landmark;
        public Bounds bounds;
        public IslandCapture[] captures;
        public bool captured;
        public bool whirlpool;
        public bool visible = true;
        public Vector3 lastPosition;
        public Sprite drawnIcon;
        public UnityEngine.UI.Image iconImage;
    }

    private readonly List<Marker> markers = new();
    private sealed class EnemyMarker
    {
        public EnemyHealth health;
        public UnityEngine.UI.Image icon;
    }

    private sealed class TornadoMarker
    {
        public HazardController hazard;
        public UnityEngine.UI.Image icon;
    }

    private readonly List<TornadoMarker> tornadoMarkers = new();
    private float nextTornadoScan;
    private readonly List<EnemyMarker> enemyMarkers = new();
    private float nextEnemyScan;
    private UnityEngine.UI.RawImage image;
    private Texture2D texture;
    private Color32[] background, pixels;
    private MapGenerator subscribedGenerator;
    private float nextRefresh;
    private bool backgroundDirty = true;
    private Vector2 lastMapSize;
    private Texture2D sampledBackground;
    private Color32[] artworkPixels;
    private int artworkSize;
    private ShipBoundaryZone boundaryZone;
    [SerializeField] private RectTransform iconRootPrefab;
    [SerializeField] private UnityEngine.UI.Image iconPrefab;
    private RectTransform iconRoot;
    private UnityEngine.UI.Image playerImage;

    public Texture2D ChartTexture => texture;

    private void OnEnable()
    {
        image = GetComponent<UnityEngine.UI.RawImage>();
        image.raycastTarget = false;
        RefreshMap();
    }

    private void Start()
    {

        RefreshMap();
    }

    private void OnDisable()
    {
        if (subscribedGenerator != null)
            subscribedGenerator.MapChanged -= RefreshMap;
        subscribedGenerator = null;
        ReleaseIcons();
    }

    private void OnDestroy()
    {
        ReleaseTexture();
        ReleaseIcons();
    }

    private void OnValidate()
    {
        backgroundDirty = true;
        nextRefresh = 0;
    }

    private void Update()
    {
        if (Time.unscaledTime < nextRefresh)
            return;
        nextRefresh = Time.unscaledTime + Mathf.Max(0.05f, refreshInterval);
        RenderChart();
    }

    [ContextMenu("Refresh Map")]
    public void RefreshMap()
    {
        ReleaseIcons();
        artworkPixels = null;
        if (mapGenerator == null)
            mapGenerator = FindFirstObjectByType<MapGenerator>();
        if (playerShip == null)
        {
            PlayerHealth player = FindFirstObjectByType<PlayerHealth>();
            if (player != null) playerShip = player.transform;
        }
        if (playerShip != null) boundaryZone = playerShip.GetComponent<ShipBoundaryZone>();
        if (subscribedGenerator != mapGenerator)
        {
            if (subscribedGenerator != null) subscribedGenerator.MapChanged -= RefreshMap;
            subscribedGenerator = mapGenerator;
            if (subscribedGenerator != null) subscribedGenerator.MapChanged += RefreshMap;
        }
        markers.Clear();
        if (mapGenerator != null && mapGenerator.generatedParent != null)
        {
            foreach (ShipMapLandmark landmark in mapGenerator.generatedParent.GetComponentsInChildren<ShipMapLandmark>())
            {
                if (landmark.GetComponentInChildren<HazardController>() != null) continue;
                if (!landmark.TryGetFootprint(out Bounds bounds, out bool solid)) continue;
                if (landmark.kind == ShipMapLandmark.LandmarkKind.Obstacle && !landmark.alwaysShow &&
                    (!solid || Mathf.Max(bounds.size.x, bounds.size.z) < minimumObstacleSize)) continue;
                markers.Add(new Marker { landmark = landmark, bounds = bounds,
                    captures = landmark.GetComponentsInChildren<IslandCapture>(),
                    whirlpool = landmark.GetComponentInChildren<WhirlpoolController>() != null,
                    lastPosition = landmark.transform.position });
            }
        }
        backgroundDirty = true;
        RenderChart();
    }


    public Vector2 WorldToMapUV(Vector3 position)
    {
        Vector2 size = mapGenerator != null ? mapGenerator.mapSize : new Vector2(200, 200);
        return new Vector2(position.x / Mathf.Max(1, size.x) + 0.5f,
            position.z / Mathf.Max(1, size.y) + 0.5f);
    }

    public void RenderChart()
    {
        if (image == null) image = GetComponent<UnityEngine.UI.RawImage>();
        if (chartMaterial != null && image.material != chartMaterial)
            image.material = chartMaterial;
        int size = Mathf.Clamp(resolution, 128, 1024);
        if (texture == null || texture.width != size)
        {
            ReleaseTexture();
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            { name = "Ship chart (runtime)", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave };
            background = new Color32[size * size];
            pixels = new Color32[size * size];
            image.texture = texture;
            backgroundDirty = true;
        }
        if (mapGenerator != null && lastMapSize != mapGenerator.mapSize)
        {
            lastMapSize = mapGenerator.mapSize;
            backgroundDirty = true;
        }
        if (sampledBackground != backgroundTexture)
            backgroundDirty = true;
        for (int i = markers.Count - 1; i >= 0; i--)
        {
            Marker marker = markers[i];
            if (marker.landmark == null)
            {
                if (marker.iconImage != null) DestroyIconObject(marker.iconImage.gameObject);
                markers.RemoveAt(i);
                backgroundDirty = true;
                continue;
            }
            bool visible = marker.landmark.isActiveAndEnabled && !marker.landmark.hideOnMap;
            if (marker.visible != visible) backgroundDirty = true;
            marker.visible = visible;
            bool captured = marker.captures.Length > 0;
            foreach (IslandCapture capture in marker.captures)
                captured &= capture != null && capture.IsCaptured;
            if (marker.captured != captured)
                backgroundDirty = true;
            marker.captured = captured;
            Vector3 movement = marker.landmark.transform.position - marker.lastPosition;
            if (movement.sqrMagnitude > .000001f)
            {
                marker.bounds.center += movement;
                marker.lastPosition = marker.landmark.transform.position;
                if (GetMarkerIcon(marker) == null) backgroundDirty = true;
            }
            Sprite selected = GetMarkerIcon(marker);
            if (marker.drawnIcon != selected)
            {
                marker.drawnIcon = selected;
                backgroundDirty = true;
            }
        }
        if (backgroundDirty)
        {
            DrawBackground(size);
            backgroundDirty = false;
        }
        Array.Copy(background, pixels, background.Length);
        if (playerShip != null)
        {
            DrawBoundary(size);
            DrawPlayer(size);
        }
        UpdateTornadoMarkers(size);
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        UpdateIcons();
    }

    private void DrawBackground(int size)
    {
        if (backgroundTexture != null)
        {
            if (sampledBackground != backgroundTexture || artworkSize != size || artworkPixels == null)
                SampleArtwork(size);
            Array.Copy(artworkPixels, background, background.Length);
        }
        else
        {
            sampledBackground = null;
            artworkPixels = null;
            Color32 sea = seaColor;
            for (int i = 0; i < background.Length; i++) background[i] = sea;
        }
        int divisions = Mathf.Clamp(gridDivisions, 2, 12);
        for (int i = 0; showGrid && i <= divisions; i++)
        {
            int p = i * (size - 1) / divisions;
            Line(background, size, new Vector2(p, 0), new Vector2(p, size - 1), gridColor);
            Line(background, size, new Vector2(0, p), new Vector2(size - 1, p), gridColor);
        }

        for (int pass = 0; pass < 2; pass++)
        foreach (Marker marker in markers)
        {
            if (marker.landmark == null || !marker.visible) continue;
            if (GetMarkerIcon(marker) != null) continue;
            bool island = marker.landmark.kind == ShipMapLandmark.LandmarkKind.Island;
            if (island != (pass == 1)) continue;
            Vector2 uv = WorldToMapUV(marker.bounds.center);
            Vector2 mapSize = mapGenerator != null ? mapGenerator.mapSize : new Vector2(200, 200);
            float rx = Mathf.Max(minimumLandmarkPixels, marker.bounds.extents.x / Mathf.Max(1, mapSize.x) * (size - 1));
            float ry = Mathf.Max(minimumLandmarkPixels, marker.bounds.extents.z / Mathf.Max(1, mapSize.y) * (size - 1));
            Vector2 centre = uv * (size - 1);
            bool ability = marker.landmark.kind == ShipMapLandmark.LandmarkKind.Ability;
            if (ability) rx = ry = Mathf.Max(4f, abilityIconSize * size / 1024f);
            Color32 color = obstacleColor;
            if (ability)
                color = abilityColor;
            else if (island)
                color = marker.captured ? capturedIslandColor : islandColor;
            for (int y = Mathf.Max(0, Mathf.FloorToInt(centre.y - ry)); y <= Mathf.Min(size - 1, Mathf.CeilToInt(centre.y + ry)); y++)
            for (int x = Mathf.Max(0, Mathf.FloorToInt(centre.x - rx)); x <= Mathf.Min(size - 1, Mathf.CeilToInt(centre.x + rx)); x++)
            {
                float dx = (x - centre.x) / rx, dy = (y - centre.y) / ry;
                if (dx * dx + dy * dy <= 1) background[y * size + x] = color;
            }
        }

        Line(background, size, new Vector2(size / 2f, size - 6), new Vector2(size / 2f, size - 20), playerColor);
        Line(background, size, new Vector2(size / 2f, size - 6), new Vector2(size / 2f - 4, size - 12), playerColor);
        Line(background, size, new Vector2(size / 2f, size - 6), new Vector2(size / 2f + 4, size - 12), playerColor);
    }

    private void DrawPlayer(int size)
    {
        if (playerIcon != null) return;
        Vector2 uv = WorldToMapUV(playerShip.position);
        bool outside = uv.x < 0 || uv.x > 1 || uv.y < 0 || uv.y > 1;
        int radius = Mathf.Clamp(playerMarkerSize, 3, 20);
        Vector2 centre = new Vector2(Mathf.Clamp(uv.x * (size - 1), radius + 1, size - radius - 2),
            Mathf.Clamp(uv.y * (size - 1), radius + 1, size - radius - 2));
        Vector2 forward = new Vector2(playerShip.forward.x, playerShip.forward.z);
        if (mapGenerator != null)
        {
            forward.x /= Mathf.Max(1, mapGenerator.mapSize.x);
            forward.y /= Mathf.Max(1, mapGenerator.mapSize.y);
        }
        forward = forward.sqrMagnitude > 0.0000001f ? forward.normalized : Vector2.up;
        Vector2 right = new Vector2(forward.y, -forward.x);
        Color32 color = outside ? outsideMapColor : playerColor;

        for (int i = 0; i <= radius * 2; i++)
        {
            float t = i / (radius * 2f);
            Vector2 row = centre + forward * Mathf.Lerp(-radius * .6f, radius, t);
            float halfWidth = radius * .65f * (1 - t);
            Line(pixels, size, row - right * halfWidth, row + right * halfWidth, color);
        }
    }

    private void DrawBoundary(int size)
    {
        if (mapGenerator == null || playerShip == null) return;
        float distance = ShipBoundaryZone.SignedDistance(playerShip.position, mapGenerator.mapSize);
        float warning = boundaryZone != null ? boundaryZone.warningDistance : 20f;
        if (distance < -warning) return;
        Color32 color = outsideMapColor;
        // An inset outline remains visible even with a clamped player marker at the edge.
        for (int inset = 2; inset <= 5; inset++)
        {
            float last = size - 1 - inset;
            Line(pixels, size, new Vector2(inset, inset), new Vector2(last, inset), color);
            Line(pixels, size, new Vector2(last, inset), new Vector2(last, last), color);
            Line(pixels, size, new Vector2(last, last), new Vector2(inset, last), color);
            Line(pixels, size, new Vector2(inset, last), new Vector2(inset, inset), color);
        }
    }

    private static void Line(Color32[] buffer, int size, Vector2 from, Vector2 to, Color32 color)
    {
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to)));
        for (int i = 0; i <= steps; i++)
        {
            Vector2 p = Vector2.Lerp(from, to, i / (float)steps);
            int x = Mathf.RoundToInt(p.x), y = Mathf.RoundToInt(p.y);
            if (x >= 0 && x < size && y >= 0 && y < size) buffer[y * size + x] = color;
        }
    }

    private void ReleaseTexture()
    {
        if (texture == null) return;
        if (image != null && image.texture == texture) image.texture = null;
        if (Application.isPlaying) Destroy(texture);
        else DestroyImmediate(texture);
        texture = null;
    }

    private Sprite GetMarkerIcon(Marker marker)
    {
        if (marker.captured && marker.landmark.capturedMapIcon != null)
            return marker.landmark.capturedMapIcon;
        if (marker.landmark.mapIcon != null) return marker.landmark.mapIcon;
        if (marker.landmark.kind == ShipMapLandmark.LandmarkKind.Ability) return abilityIcon;
        if (marker.landmark.kind == ShipMapLandmark.LandmarkKind.Island)
            return marker.captured ? capturedIslandIcon : islandIcon;
        if (marker.whirlpool) return whirlpoolIcon;
        return obstacleIcon;
    }

    private UnityEngine.UI.Image CreateIcon(string label)
    {
        if (iconPrefab == null || iconRootPrefab == null) return null;
        if (iconRoot == null)
        {
            iconRoot = Instantiate(iconRootPrefab, transform, false);
            iconRoot.gameObject.name = "ChartIcons";
            iconRoot.gameObject.layer = gameObject.layer;
            iconRoot.gameObject.hideFlags = HideFlags.HideAndDontSave;
        }
        var icon = Instantiate(iconPrefab, iconRoot, false);
        icon.gameObject.name = label;
        icon.gameObject.layer = gameObject.layer;
        icon.gameObject.hideFlags = HideFlags.HideAndDontSave;
        return icon;
    }

    private void PositionIcon(UnityEngine.UI.Image icon, Vector2 uv, int pixelsAt512, float angle)
    {
        var rect = image.rectTransform.rect;
        Vector2 dimensions = new Vector2(rect.width, rect.height) * (Mathf.Clamp(pixelsAt512, 8, 96) / 512f);
        Vector2 margin = new Vector2(dimensions.x / Mathf.Max(1, rect.width),
            dimensions.y / Mathf.Max(1, rect.height)) * .71f;
        Vector2 anchor = new Vector2(Mathf.Clamp(uv.x, margin.x, 1 - margin.x),
            Mathf.Clamp(uv.y, margin.y, 1 - margin.y));
        icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = anchor;
        icon.rectTransform.anchoredPosition = Vector2.zero;
        icon.rectTransform.sizeDelta = dimensions;
        icon.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
    }

    private void UpdateIcons()
    {
        foreach (Marker marker in markers)
        {
            Sprite sprite = GetMarkerIcon(marker);
            if (sprite != null && marker.iconImage == null)
                marker.iconImage = CreateIcon("LandmarkIcon");
            if (marker.iconImage == null) continue;
            Vector2 uv = WorldToMapUV(marker.bounds.center);
            bool visible = marker.visible && sprite != null && uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1;
            marker.iconImage.gameObject.SetActive(visible);
            if (!visible) continue;
            marker.iconImage.sprite = sprite;
            marker.iconImage.color = marker.captured && marker.landmark.capturedMapIcon == null &&
                marker.landmark.mapIcon != null ? capturedIslandColor : Color.white;
            int iconSize = marker.landmark.kind == ShipMapLandmark.LandmarkKind.Island ||
                marker.whirlpool ? landmarkIconSize : obstacleIconSize;
            if (marker.landmark.kind == ShipMapLandmark.LandmarkKind.Ability) iconSize = abilityIconSize;
            PositionIcon(marker.iconImage, uv, iconSize, 0);
        }
        UpdateEnemyIcons();
        if (playerShip != null && playerIcon != null && playerImage == null)
            playerImage = CreateIcon("PlayerIcon");
        if (playerImage == null) return;
        playerImage.gameObject.SetActive(playerShip != null && playerIcon != null);
        if (playerShip == null || playerIcon == null) return;
        Vector2 playerUV = WorldToMapUV(playerShip.position);
        playerImage.sprite = playerIcon;
        playerImage.color = playerUV.x < 0 || playerUV.x > 1 || playerUV.y < 0 || playerUV.y > 1
            ? outsideMapColor : Color.white;
        Vector2 heading = WorldToMapUV(playerShip.position + playerShip.forward) - playerUV;
        float angle = playerIconAngleOffset - (rotatePlayerIcon ? Mathf.Atan2(heading.x, heading.y) * Mathf.Rad2Deg : 0f);
        PositionIcon(playerImage, playerUV, playerIconSize, angle);
        playerImage.transform.SetAsLastSibling();
    }

    private void ReleaseIcons()
    {
        if (iconRoot != null) DestroyIconObject(iconRoot.gameObject);
        iconRoot = null;
        playerImage = null;
        foreach (Marker marker in markers) marker.iconImage = null;
        enemyMarkers.Clear();
        tornadoMarkers.Clear();
        nextEnemyScan = 0f;
        nextTornadoScan = 0f;
    }

    public bool IsWithinThreatRadius(Vector3 position)
    {
        if (playerShip == null) return false;
        Vector3 difference = position - playerShip.position;
        float radius = Mathf.Max(0f, threatDetectionRadius);
        return difference.x * difference.x + difference.z * difference.z <= radius * radius;
    }

    private void UpdateTornadoMarkers(int size)
    {
        for (int i = tornadoMarkers.Count - 1; i >= 0; i--)
        {
            TornadoMarker marker = tornadoMarkers[i];
            if (marker.hazard != null && marker.hazard.isActiveAndEnabled) continue;
            if (marker.icon != null) DestroyIconObject(marker.icon.gameObject);
            tornadoMarkers.RemoveAt(i);
        }
        if (Time.unscaledTime >= nextTornadoScan)
        {
            nextTornadoScan = Time.unscaledTime + 0.5f;
            foreach (HazardController hazard in FindObjectsByType<HazardController>(FindObjectsSortMode.None))
            {
                if (!hazard.isActiveAndEnabled || hazard.gameObject.scene != gameObject.scene) continue;
                bool known = false;
                foreach (TornadoMarker marker in tornadoMarkers)
                    if (marker.hazard == hazard) { known = true; break; }
                if (!known) tornadoMarkers.Add(new TornadoMarker { hazard = hazard });
            }
        }
        foreach (TornadoMarker marker in tornadoMarkers)
        {
            Vector2 uv = WorldToMapUV(marker.hazard.transform.position);
            bool visible = uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1;
            if (visible && tornadoIcon != null && marker.icon == null)
                marker.icon = CreateIcon("TornadoIcon");
            if (marker.icon != null)
            {
                marker.icon.gameObject.SetActive(visible && tornadoIcon != null);
                if (visible && tornadoIcon != null)
                {
                    marker.icon.sprite = tornadoIcon;
                    marker.icon.color = Color.white;
                    PositionIcon(marker.icon, uv, landmarkIconSize, 0f);
                }
            }
            if (!visible || tornadoIcon != null) continue;
            Vector2 centre = uv * (size - 1);
            int radius = Mathf.Max(3, Mathf.RoundToInt(landmarkIconSize * size / 2048f));
            for (int y = Mathf.Max(0, Mathf.FloorToInt(centre.y - radius)); y <= Mathf.Min(size - 1, Mathf.CeilToInt(centre.y + radius)); y++)
            for (int x = Mathf.Max(0, Mathf.FloorToInt(centre.x - radius)); x <= Mathf.Min(size - 1, Mathf.CeilToInt(centre.x + radius)); x++)
                if ((new Vector2(x, y) - centre).sqrMagnitude <= radius * radius) pixels[y * size + x] = enemyColor;
        }
    }

    private void UpdateEnemyIcons()
    {
        for (int i = enemyMarkers.Count - 1; i >= 0; i--)
        {
            EnemyMarker marker = enemyMarkers[i];
            if (marker.health != null && marker.health.isActiveAndEnabled && !marker.health.IsDead) continue;
            if (marker.icon != null) DestroyIconObject(marker.icon.gameObject);
            enemyMarkers.RemoveAt(i);
        }
        if (Time.unscaledTime >= nextEnemyScan)
        {
            nextEnemyScan = Time.unscaledTime + 0.5f;
            foreach (EnemyHealth health in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
            {
                if (!health.isActiveAndEnabled || health.IsDead) continue;
                bool known = false;
                foreach (EnemyMarker marker in enemyMarkers)
                    if (marker.health == health) { known = true; break; }
                if (!known) enemyMarkers.Add(new EnemyMarker { health = health });
            }
        }
        foreach (EnemyMarker marker in enemyMarkers)
        {
            Transform enemy = marker.health.transform;
            Vector2 uv = WorldToMapUV(enemy.position);
            bool visible = IsWithinThreatRadius(enemy.position) &&
                uv.x >= 0 && uv.x <= 1 && uv.y >= 0 && uv.y <= 1;
            if (visible && marker.icon == null) marker.icon = CreateIcon("EnemyIcon");
            if (marker.icon == null) continue;
            marker.icon.gameObject.SetActive(visible);
            if (!visible) continue;
            marker.icon.sprite = enemyIcon != null ? enemyIcon : playerIcon;
            marker.icon.color = enemyColor;
            Vector2 heading = WorldToMapUV(enemy.position + enemy.forward) - uv;
            float angle = playerIconAngleOffset - Mathf.Atan2(heading.x, heading.y) * Mathf.Rad2Deg;
            PositionIcon(marker.icon, uv, enemyIconSize, angle);
        }
    }

    private static void DestroyIconObject(GameObject target)
    {
        target.SetActive(false);
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }

    private void SampleArtwork(int size)
    {

        RenderTexture previous = RenderTexture.active;
        RenderTexture temporary = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
        Texture2D copy = null;
        try
        {
            Graphics.Blit(backgroundTexture, temporary);
            RenderTexture.active = temporary;
            copy = new Texture2D(size, size, TextureFormat.RGBA32, false);
            copy.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
            artworkPixels = copy.GetPixels32();
            sampledBackground = backgroundTexture;
            artworkSize = size;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(temporary);
            if (copy != null)
            {
                if (Application.isPlaying) Destroy(copy);
                else DestroyImmediate(copy);
            }
        }
    }
}
