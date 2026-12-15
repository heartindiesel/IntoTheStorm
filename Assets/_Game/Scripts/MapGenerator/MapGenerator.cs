using UnityEngine;
using System.Collections.Generic;

public class MapGenerator : MonoBehaviour
{
    public const int MaximumHazards = 10;
    private const int MaximumWhirlpools = 10;
    [Header("Map")]
    public Vector2 mapSize = new Vector2(200f, 200f);
    public int seed = 0;
    public bool randomizeSeed = true;

    [Header("Islands")]
    public GameObject[] islandPrefabs;
    public int islandCount = 3;
    public float islandHeight = 0f;
    public float islandMinDistance = 40f;
    public float islandMaxRotation = 180f;

    [Header("Environment")]
    public GameObject[] environmentPrefabs;
    public int environmentCount = 30;
    public float environmentHeight = 0f;
    public float environmentMinDistance = 8f;
    public float environmentMaxRotation = 180f;

    [Header("Sea Encounters")]
    public GameObject[] encounterPrefabs;
    [Min(0f)] public float encounterPlayerClearance = 100f;

    [Header("Hazards")]
    public GameObject[] hazardPrefabs;
    [Tooltip("Inclusive spawn count range. X is the minimum, Y is the maximum.")]
    public Vector2Int hazardSpawnCount = new Vector2Int(1, 3);
    [Tooltip("Minimum and maximum multipliers for the prefab's tornado radii.")]
    public Vector2 hazardRadiusScale = new Vector2(.8f, 1.2f);
    [Tooltip("Minimum and maximum multipliers for the prefab's tornado forces.")]
    public Vector2 hazardForceScale = new Vector2(.75f, 1.25f);
    public float hazardHeight = 0f;
    [Min(0f)] public float hazardMinDistance = 150f;
    [Tooltip("Place the first hazard near the player, so it is encountered early. Zero uses random placement.")]
    [Min(0f)] public float firstHazardDistance = 100f;

    [Header("Whirlpools")]
    public GameObject whirlpoolPrefab;
    [Tooltip("Inclusive spawn count range. X is the minimum, Y is the maximum.")]
    public Vector2Int whirlpoolSpawnCount = new Vector2Int(1, 3);
    [Tooltip("Minimum and maximum multipliers for the prefab's whirlpool radius.")]
    public Vector2 whirlpoolRadiusScale = new Vector2(.8f, 1.2f);
    [Tooltip("Minimum and maximum multipliers for the prefab's whirlpool forces.")]
    public Vector2 whirlpoolForceScale = new Vector2(.75f, 1.25f);
    [Min(0f)] public float whirlpoolMinDistance = 200f;

    [Header("Ability Crates")]
    public GameObject abilityCratePrefab;
    public Vector2Int abilityCrateCount = new Vector2Int(5, 15);
    [Min(1f)] public float abilityCrateMinDistance = 80f;

    [Header("Generation")]
    public Transform generatedParent;
    public bool generateOnStart = true;
    [Min(0f)] public float placementPadding = 2f;

    private System.Random random;
    private readonly List<Bounds> occupiedBounds = new();
    private Vector3? playerSpawn;

    public event System.Action MapChanged;

    private void OnValidate()
    {
        hazardSpawnCount = ClampSpawnRange(hazardSpawnCount, MaximumHazards);
        whirlpoolSpawnCount = ClampSpawnRange(whirlpoolSpawnCount, MaximumWhirlpools);
    }

    private void Start()
    {
        if (generateOnStart)
            Generate();
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        Clear();

        if (randomizeSeed)
            seed = System.Guid.NewGuid().GetHashCode();
        random = new System.Random(seed);
        occupiedBounds.Clear();
        playerSpawn = null;
        Physics.SyncTransforms();
        foreach (GameObject sceneRoot in gameObject.scene.GetRootGameObjects())
        foreach (ShipController ship in sceneRoot.GetComponentsInChildren<ShipController>())
        {
            occupiedBounds.Add(GetFootprint(ship.gameObject));
            if (!playerSpawn.HasValue) playerSpawn = ship.transform.position;
        }
        int existingHazards = 0;
        foreach (GameObject sceneRoot in gameObject.scene.GetRootGameObjects())
        foreach (HazardController hazard in sceneRoot.GetComponentsInChildren<HazardController>())
        {
            occupiedBounds.Add(GetFootprint(hazard.gameObject));
            existingHazards++;
        }
        foreach (GameObject sceneRoot in gameObject.scene.GetRootGameObjects())
        foreach (WhirlpoolController whirlpool in sceneRoot.GetComponentsInChildren<WhirlpoolController>())
            occupiedBounds.Add(GetFootprint(whirlpool.gameObject));

        GameObject root = new GameObject("Generated Map");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, gameObject.scene);
        generatedParent = root.transform;

        GenerateObjects(islandPrefabs, islandCount, islandHeight, islandMinDistance,
            islandMaxRotation, ShipMapLandmark.LandmarkKind.Island);
        int remainingHazards = Mathf.Max(0, RollSpawnCount(hazardSpawnCount, MaximumHazards) - existingHazards);
        GenerateObjects(hazardPrefabs, remainingHazards, hazardHeight, hazardMinDistance,
            180f, ShipMapLandmark.LandmarkKind.Obstacle, firstHazardDistance,
            configure: instance => RandomizeSeaHazard(instance, hazardRadiusScale, hazardForceScale));
        if (encounterPrefabs != null)
            foreach (GameObject encounter in encounterPrefabs)
                if (encounter != null)
                    GenerateObjects(new[] { encounter }, 1, environmentHeight, 0f,
                        environmentMaxRotation, ShipMapLandmark.LandmarkKind.Obstacle, 0f, encounterPlayerClearance);
        GenerateObjects(environmentPrefabs, environmentCount, environmentHeight, environmentMinDistance,
            environmentMaxRotation, ShipMapLandmark.LandmarkKind.Obstacle);
        if (whirlpoolPrefab != null)
            GenerateObjects(new[] { whirlpoolPrefab }, RollSpawnCount(whirlpoolSpawnCount, MaximumWhirlpools), hazardHeight,
                whirlpoolMinDistance, 180f, ShipMapLandmark.LandmarkKind.Obstacle, 170f,
                configure: instance => RandomizeSeaHazard(instance, whirlpoolRadiusScale, whirlpoolForceScale));

        if (Application.isPlaying && GameManager.Instance != null)
        {
            int totalIslands = 0;
            foreach (GameObject sceneRoot in gameObject.scene.GetRootGameObjects())
                if (sceneRoot.activeInHierarchy)
                    totalIslands += sceneRoot.GetComponentsInChildren<IslandCapture>(true).Length;
            GameManager.Instance.SetTotalIslands(totalIslands);
        }
        if (abilityCratePrefab != null)
        {
            int minimum = Mathf.Clamp(Mathf.Min(abilityCrateCount.x, abilityCrateCount.y), 5, 15);
            int maximum = Mathf.Clamp(Mathf.Max(abilityCrateCount.x, abilityCrateCount.y), minimum, 15);
            GenerateObjects(new[] { abilityCratePrefab }, random.Next(minimum, maximum + 1), 0f,
                abilityCrateMinDistance, 180f, ShipMapLandmark.LandmarkKind.Ability);
        }
        MapChanged?.Invoke();
    }

    private static Vector2Int ClampSpawnRange(Vector2Int range, int limit)
    {
        return new Vector2Int(Mathf.Clamp(Mathf.Min(range.x, range.y), 0, limit),
            Mathf.Clamp(Mathf.Max(range.x, range.y), 0, limit));
    }

    private int RollSpawnCount(Vector2Int range, int limit)
    {
        range = ClampSpawnRange(range, limit);
        return range.x == range.y ? range.x : random.Next(range.x, range.y + 1);
    }

    private void RandomizeSeaHazard(GameObject instance, Vector2 radiusRange, Vector2 forceRange)
    {
        float radiusScale = RollSpawnScale(radiusRange);
        float forceScale = RollSpawnScale(forceRange);

        foreach (HazardController tornado in instance.GetComponentsInChildren<HazardController>(true))
        {
            tornado.attractionRadius = Mathf.Max(.1f, tornado.attractionRadius * radiusScale);
            tornado.launchRadius = Mathf.Min(tornado.launchRadius * radiusScale, tornado.attractionRadius);
            tornado.pullAcceleration *= forceScale;
            tornado.swirlAcceleration *= forceScale;
            tornado.liftAcceleration *= forceScale;
        }

        foreach (WhirlpoolController whirlpool in instance.GetComponentsInChildren<WhirlpoolController>(true))
        {
            whirlpool.radius = Mathf.Max(5f, whirlpool.radius * radiusScale);
            whirlpool.pullAcceleration *= forceScale;
            whirlpool.swirlAcceleration *= forceScale;
            whirlpool.outwardResistance *= forceScale;
            whirlpool.rollAcceleration *= forceScale;
            whirlpool.spinAcceleration *= forceScale;
        }
    }

    private float RollSpawnScale(Vector2 range)
    {
        float minimum = Mathf.Max(.1f, Mathf.Min(range.x, range.y));
        float maximum = Mathf.Max(minimum, Mathf.Max(range.x, range.y));
        return minimum == maximum ? minimum : RandomRange(minimum, maximum);
    }

    private void GenerateObjects(GameObject[] prefabs, int count, float height,
        float minDistance, float maxRotation, ShipMapLandmark.LandmarkKind kind, float nearPlayerDistance = 0f,
        float minPlayerDistance = 0f, System.Action<GameObject> configure = null)
    {
        if (prefabs == null || count <= 0)
            return;
        List<GameObject> validPrefabs = new();
        foreach (GameObject prefab in prefabs)
            if (prefab != null) validPrefabs.Add(prefab);
        if (validPrefabs.Count == 0)
            return;

        Vector3[] positions = new Vector3[count];
        int placed = 0;
        int attempts = 0;
        int maxAttempts = count * 100;

        while (placed < count && attempts < maxAttempts)
        {
            attempts++;

            Vector3 position = GetRandomPosition(height);
            if (playerSpawn.HasValue && minPlayerDistance > 0f)
            {
                Vector3 fromPlayer = position - playerSpawn.Value;
                fromPlayer.y = 0f;
                if (fromPlayer.sqrMagnitude < minPlayerDistance * minPlayerDistance) continue;
            }
            if (placed == 0 && attempts <= 100 && playerSpawn.HasValue && nearPlayerDistance > 0f)
            {
                float angle = RandomRange(-Mathf.PI, Mathf.PI);
                position = playerSpawn.Value + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * nearPlayerDistance;
                position.y = height;
                if (Mathf.Abs(position.x) > mapSize.x * 0.5f || Mathf.Abs(position.z) > mapSize.y * 0.5f)
                    continue;
            }

            if (!IsPositionValid(position, positions, placed, minDistance))
                continue;

            GameObject prefab = validPrefabs[random.Next(validPrefabs.Count)];

            GameObject instance = Instantiate(
                prefab,
                position,
                Quaternion.Euler(0f, RandomRange(-maxRotation, maxRotation), 0f),
                generatedParent
            );
            configure?.Invoke(instance);
            Physics.SyncTransforms();
            Bounds footprint = GetFootprint(instance);
            Bounds mapFootprint = footprint;
            if (kind == ShipMapLandmark.LandmarkKind.Island)
                foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
                    if (renderer.enabled && !(renderer is ParticleSystemRenderer))
                        mapFootprint.Encapsulate(renderer.bounds);
            if ((kind == ShipMapLandmark.LandmarkKind.Island && !IsFootprintInsideMap(mapFootprint)) ||
                !IsFootprintFree(footprint))
            {
                RemoveObject(instance);
                continue;
            }
            RegisterLandmark(instance, kind);
            int hazardIndex = 0;
            foreach (HazardController hazard in instance.GetComponentsInChildren<HazardController>())
                hazard.ConfigureRoaming(mapSize, unchecked(seed + placed * 397 + hazardIndex++));
            occupiedBounds.Add(footprint);

            positions[placed] = position;
            placed++;
        }
        if (placed < count)
            Debug.LogWarning($"MapGenerator: placed {placed}/{count} {kind} objects; no more safe positions found.", this);
    }

    private static Bounds GetFootprint(GameObject instance)
    {
        // Use actual solid colliders, not chart overrides or capture triggers.
        Bounds bounds = new Bounds(instance.transform.position, Vector3.one);
        bool found = false;
        foreach (Collider collider in instance.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger) continue;
            if (!found) bounds = collider.bounds;
            else bounds.Encapsulate(collider.bounds);
            found = true;
        }
        if (!found)
        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || renderer is ParticleSystemRenderer) continue;
            if (!found) bounds = renderer.bounds;
            else bounds.Encapsulate(renderer.bounds);
            found = true;
        }
        foreach (HazardController hazard in instance.GetComponentsInChildren<HazardController>())
            bounds.Encapsulate(new Bounds(hazard.transform.position,
                new Vector3(hazard.attractionRadius * 2f, 1f, hazard.attractionRadius * 2f)));
        foreach (WhirlpoolController whirlpool in instance.GetComponentsInChildren<WhirlpoolController>())
            bounds.Encapsulate(new Bounds(whirlpool.transform.position,
                new Vector3(whirlpool.radius * 2f, 1f, whirlpool.radius * 2f)));
        return bounds;
    }

    private bool IsFootprintFree(Bounds candidate)
    {
        float padding = Mathf.Max(0f, placementPadding);
        foreach (Bounds occupied in occupiedBounds)
        {
            if (candidate.min.x <= occupied.max.x + padding && candidate.max.x >= occupied.min.x - padding &&
                candidate.min.z <= occupied.max.z + padding && candidate.max.z >= occupied.min.z - padding)
                return false;
        }
        return true;
    }

    private bool IsFootprintInsideMap(Bounds footprint)
    {
        return footprint.min.x >= -mapSize.x * 0.5f && footprint.max.x <= mapSize.x * 0.5f &&
            footprint.min.z >= -mapSize.y * 0.5f && footprint.max.z <= mapSize.y * 0.5f;
    }

    private float RandomRange(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

    private static void RemoveObject(GameObject instance)
    {
        if (Application.isPlaying)
        {
            instance.SetActive(false);
            Destroy(instance);
        }
        else
            DestroyImmediate(instance);
    }

    private Vector3 GetRandomPosition(float height)
    {
        float x = RandomRange(-mapSize.x * 0.5f, mapSize.x * 0.5f);
        float z = RandomRange(-mapSize.y * 0.5f, mapSize.y * 0.5f);

        return new Vector3(x, height, z);
    }

    private static void RegisterLandmark(GameObject instance, ShipMapLandmark.LandmarkKind kind)
    {
        ShipMapLandmark landmark = instance.GetComponent<ShipMapLandmark>();
        if (landmark == null)
            landmark = instance.AddComponent<ShipMapLandmark>();
        landmark.kind = kind;
    }

    private bool IsPositionValid(
        Vector3 position,
        Vector3[] positions,
        int count,
        float minDistance)
    {
        for (int i = 0; i < count; i++)
        {
            if (Vector3.Distance(position, positions[i]) < minDistance)
                return false;
        }

        return true;
    }

    [ContextMenu("Clear")]
    public void Clear()
    {
        if (generatedParent == null)
            return;

        RemoveObject(generatedParent.gameObject);
        generatedParent = null;
        MapChanged?.Invoke();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.DrawWireCube(
            Vector3.zero,
            new Vector3(mapSize.x, 0f, mapSize.y)
        );
    }
}
