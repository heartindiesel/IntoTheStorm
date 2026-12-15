using System.Collections.Generic;
using UnityEngine;

public class OceanChunkManager : MonoBehaviour
{
    [Header("References")]
    public Transform target;
    public GameObject waterChunkPrefab;
    public WaveSystem waveSystem;

    [Header("Chunk Settings")]
    public float chunkSize = 50f;

    [Min(1)]
    public int viewDistance = 2;

    [Header("Update")]
    public float updateInterval = 0.25f;

    private readonly Dictionary<Vector2Int, GameObject> chunks = new();

    private Vector2Int currentChunk;
    private float updateTimer;

    private void Start()
    {
        if (target == null || waterChunkPrefab == null || waveSystem == null)
        {
            Debug.LogError(
                "OceanChunkManager: assign Target, Water Chunk Prefab and Wave System!"
            );

            return;
        }

        currentChunk = GetChunkCoordinate(target.position);

        UpdateChunks();
    }

    private void Update()
    {
        if (target == null)
            return;

        updateTimer += Time.deltaTime;

        if (updateTimer < updateInterval)
            return;

        updateTimer = 0f;

        Vector2Int newChunk =
            GetChunkCoordinate(target.position);

        if (newChunk != currentChunk)
        {
            currentChunk = newChunk;
            UpdateChunks();
        }
    }

    private Vector2Int GetChunkCoordinate(Vector3 position)
    {
        return new Vector2Int(
            Mathf.FloorToInt(position.x / chunkSize),
            Mathf.FloorToInt(position.z / chunkSize)
        );
    }

    private void UpdateChunks()
    {
        HashSet<Vector2Int> requiredChunks = new();

        for (int x = -viewDistance; x <= viewDistance; x++)
        {
            for (int z = -viewDistance; z <= viewDistance; z++)
            {
                Vector2Int coordinate =
                    currentChunk + new Vector2Int(x, z);

                requiredChunks.Add(coordinate);

                if (!chunks.ContainsKey(coordinate))
                {
                    CreateChunk(coordinate);
                }
            }
        }

        List<Vector2Int> removeList = new();

        foreach (var chunk in chunks)
        {
            if (!requiredChunks.Contains(chunk.Key))
            {
                removeList.Add(chunk.Key);
            }
        }

        foreach (Vector2Int coordinate in removeList)
        {
            Destroy(chunks[coordinate]);
            chunks.Remove(coordinate);
        }
    }

    private void CreateChunk(Vector2Int coordinate)
    {
        Vector3 position = new Vector3(
            coordinate.x * chunkSize,
            0f,
            coordinate.y * chunkSize
        );

        GameObject chunk = Instantiate(
            waterChunkPrefab,
            position,
            Quaternion.identity,
            transform
        );

        chunk.name =
            $"WaterChunk_{coordinate.x}_{coordinate.y}";


        WaterSurface waterSurface =
            chunk.GetComponent<WaterSurface>();

        if (waterSurface != null)
        {
            waterSurface.waveSystem = waveSystem;
        }
        else
        {
            Debug.LogError(
                $"WaterSurface is missing on {chunk.name}!"
            );
        }

        chunks.Add(coordinate, chunk);
    }
}
