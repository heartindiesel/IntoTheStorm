using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WaveSystem : MonoBehaviour
{
    public enum SeaState
    {
        Calm,
        Normal,
        Rough,
        Storm,
        Extreme
    }

    [System.Serializable]
    public class Wave
    {
        [Header("Wave")]
        [Min(0f)]
        public float height = 0.5f;

        [Min(0.1f)]
        public float length = 10f;

        [Min(0f)]
        public float speed = 2f;

        [Range(-180f, 180f)]
        public float direction = 0f;
    }

    [System.Serializable]
    public class SeaPreset
    {
        public string name;

        [Header("Waves")]
        public Wave[] waves;
    }

    [Header("Water")]
    public float waterLevel = 0f;

    [Header("Current State")]
    public SeaState currentState = SeaState.Calm;

    [Header("Presets")]
    public SeaPreset calm;
    public SeaPreset normal;
    public SeaPreset rough;
    public SeaPreset storm;
    public SeaPreset extreme;

    [Header("Transition")]
    public float defaultTransitionTime = 10f;

    private Wave[] currentWaves;
    private Coroutine transitionCoroutine;

    private void Awake()
    {
        SeaPreset preset = GetPreset(currentState);

        if (preset != null)
        {
            currentWaves = CopyWaves(preset.waves);
        }
    }

    public float GetHeight(Vector3 worldPosition)
    {
        return GetSurfaceSampler().GetHeight(worldPosition);
    }

    internal struct WaveSample
    {
        public float dx, dz, k, phase, height, speed;
    }
    private WaveSample[] samples = System.Array.Empty<WaveSample>();
    private Wave[] sampleSource;
    private float sampleTime = float.NaN;
    private int sampleCount;
    private readonly List<WhirlpoolController> whirlpools = new();
    private RogueWaveController rogueWave;
    private SeaDisturbance[] disturbances = System.Array.Empty<SeaDisturbance>();
    private int disturbanceCount;
    private float disturbanceTime = float.NaN;

    public void RegisterWhirlpool(WhirlpoolController whirlpool)
    {
        if (!whirlpools.Contains(whirlpool)) whirlpools.Add(whirlpool);
        InvalidateDisturbances();
    }

    public void UnregisterWhirlpool(WhirlpoolController whirlpool)
    {
        whirlpools.Remove(whirlpool);
        InvalidateDisturbances();
    }

    public void SetRogueWave(RogueWaveController controller)
    {
        rogueWave = controller;
        InvalidateDisturbances();
    }

    public void InvalidateDisturbances() => disturbanceTime = float.NaN;

    private void PrepareDisturbances()
    {
        if (disturbanceTime == Time.time) return;
        disturbanceTime = Time.time;
        int capacity = whirlpools.Count + 1;
        if (disturbances.Length < capacity) disturbances = new SeaDisturbance[capacity];
        disturbanceCount = 0;
        foreach (WhirlpoolController whirlpool in whirlpools)
            if (whirlpool != null && whirlpool.isActiveAndEnabled)
                disturbances[disturbanceCount++] = whirlpool.GetDisturbance();
        if (rogueWave != null && rogueWave.isActiveAndEnabled && rogueWave.IsActive)
            disturbances[disturbanceCount++] = rogueWave.GetDisturbance();
    }

    public readonly struct SurfaceSampler
    {
        public float WaveAmplitude
        {
            get
            {
                float amplitude = 0f;
                for (int i = 0; i < count; i++) amplitude += Mathf.Abs(waves[i].height);
                return amplitude;
            }
        }

        private readonly WaveSample[] waves;
        private readonly int count;
        private readonly float level;
        private readonly SeaDisturbance[] disturbances;
        private readonly int disturbanceCount;

        internal SurfaceSampler(WaveSample[] waves, int count, float level, SeaDisturbance[] disturbances, int disturbanceCount)
        {
            this.waves = waves;
            this.count = count;
            this.level = level;
            this.disturbances = disturbances;
            this.disturbanceCount = disturbanceCount;
        }

        public float GetHeight(Vector3 position)
        {
            float height = level;
            for (int i = 0; i < count; i++)
            {
                WaveSample wave = waves[i];
                float phase = (position.x * wave.dx + position.z * wave.dz) * wave.k + wave.phase;
                height += Mathf.Sin(phase) * wave.height;
            }
            for (int i = 0; i < disturbanceCount; i++)
            {
                disturbances[i].Sample(position, out float extra, out _, out _);
                height += extra;
            }
            return height;
        }

        public bool TryIntersectSegment(Vector3 start, Vector3 end, out Vector3 point, out Vector3 normal)
        {
            point = default;
            normal = Vector3.up;
            int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(start, end)), 1, 32);
            Vector3 above = start;
            for (int i = 0; i <= steps; i++)
            {
                Vector3 sample = Vector3.Lerp(start, end, i / (float)steps);
                if (sample.y <= GetHeight(sample))
                {
                    Vector3 below = sample;
                    for (int iteration = 0; iteration < 10; iteration++)
                    {
                        Vector3 middle = (above + below) * 0.5f;
                        if (middle.y > GetHeight(middle)) above = middle;
                        else below = middle;
                    }
                    point = (above + below) * 0.5f;
                    GetHeightAndGradient(point, out float height, out normal);
                    point.y = height;
                    normal.Normalize();
                    return true;
                }
                above = sample;
            }
            return false;
        }

        public void GetHeightAndGradient(Vector3 position, out float height, out Vector3 normal)
        {
            height = level;
            float slopeX = 0f, slopeZ = 0f;
            for (int i = 0; i < count; i++)
            {
                WaveSample wave = waves[i];
                float phase = (position.x * wave.dx + position.z * wave.dz) * wave.k + wave.phase;
                height += Mathf.Sin(phase) * wave.height;
                float slope = Mathf.Cos(phase) * wave.height * wave.k;
                slopeX += slope * wave.dx;
                slopeZ += slope * wave.dz;
            }
            for (int i = 0; i < disturbanceCount; i++)
            {
                disturbances[i].Sample(position, out float extra, out Vector2 gradient, out _);
                height += extra;
                slopeX += gradient.x;
                slopeZ += gradient.y;
            }
            normal = new Vector3(-slopeX, 1f, -slopeZ);
        }

        public void SampleGrid(Vector3 origin, Vector3 stepX, Vector3 stepZ, int side,
            Vector3[] positions, Vector3[] normals)
        {
            for (int z = 0; z < side; z++)
            for (int x = 0; x < side; x++)
            {
                int index = z * side + x;
                positions[index] = origin + stepZ * z + stepX * x;
                positions[index].y = level;
                if (normals != null) normals[index] = Vector3.up;
            }
            for (int i = 0; i < count; i++)
            {
                WaveSample wave = waves[i];
                float delta = (stepX.x * wave.dx + stepX.z * wave.dz) * wave.k;
                float sinDelta = Mathf.Sin(delta), cosDelta = Mathf.Cos(delta);
                for (int z = 0; z < side; z++)
                {
                    Vector3 row = origin + stepZ * z;
                    float phase = (row.x * wave.dx + row.z * wave.dz) * wave.k + wave.phase;
                    float sine = 0f, cosine = 0f;
                    for (int x = 0; x < side; x++)
                    {
                        if ((x & 31) == 0)
                        {
                            sine = Mathf.Sin(phase + delta * x);
                            cosine = Mathf.Cos(phase + delta * x);
                        }
                        int index = z * side + x;
                        positions[index].y += sine * wave.height;
                        if (normals != null)
                        {
                            float slope = cosine * wave.height * wave.k;
                            normals[index].x -= slope * wave.dx;
                            normals[index].z -= slope * wave.dz;
                        }
                        float nextSine = sine * cosDelta + cosine * sinDelta;
                        cosine = cosine * cosDelta - sine * sinDelta;
                        sine = nextSine;
                    }
                }
            }
            var bounds = new Bounds(origin, Vector3.zero);
            bounds.Encapsulate(origin + stepX * (side - 1));
            bounds.Encapsulate(origin + stepZ * (side - 1));
            bounds.Encapsulate(origin + (stepX + stepZ) * (side - 1));
            for (int i = 0; i < disturbanceCount; i++)
            {
                SeaDisturbance disturbance = disturbances[i];
                float radius = Mathf.Max(.1f, disturbance.radius);
                float span = Mathf.Max(.1f, disturbance.span);
                Vector2 extent = disturbance.whirlpool ? Vector2.one * radius : new Vector2(
                    Mathf.Abs(disturbance.direction.x) * radius + Mathf.Abs(disturbance.direction.y) * span,
                    Mathf.Abs(disturbance.direction.y) * radius + Mathf.Abs(disturbance.direction.x) * span);
                if (bounds.max.x < disturbance.centre.x - extent.x || bounds.min.x > disturbance.centre.x + extent.x ||
                    bounds.max.z < disturbance.centre.y - extent.y || bounds.min.z > disturbance.centre.y + extent.y) continue;
                for (int index = 0; index < positions.Length; index++)
                {
                    disturbance.Sample(positions[index], out float height, out Vector2 gradient, out _);
                    positions[index].y += height;
                    if (normals == null) continue;
                    normals[index].x -= gradient.x;
                    normals[index].z -= gradient.y;
                }
            }
        }
    }

    public SurfaceSampler GetSurfaceSampler()
    {
        PrepareSamples();
        PrepareDisturbances();
        return new SurfaceSampler(samples, sampleCount, waterLevel, disturbances, disturbanceCount);
    }

    private void PrepareSamples()
    {
        float time = Time.time;
        if (sampleSource == currentWaves && sampleTime == time) return;
        sampleSource = currentWaves;
        sampleTime = time;
        sampleCount = 0;
        if (currentWaves == null) return;
        if (samples.Length < currentWaves.Length) samples = new WaveSample[currentWaves.Length];
        foreach (Wave wave in currentWaves)
        {
            if (wave == null || wave.height == 0f) continue;
            float angle = wave.direction * Mathf.Deg2Rad;
            samples[sampleCount++] = new WaveSample
            {
                dx = Mathf.Cos(angle), dz = Mathf.Sin(angle),
                k = 2f * Mathf.PI / Mathf.Max(0.1f, wave.length),
                phase = time * wave.speed, height = wave.height, speed = wave.speed
            };
        }
    }

    public float GetMinimumWavelength()
    {
        float minimum = float.PositiveInfinity;
        if (currentWaves != null)
            foreach (Wave wave in currentWaves)
                if (wave != null && wave.height > 0.001f)
                    minimum = Mathf.Min(minimum, Mathf.Max(0.1f, wave.length));
        return minimum;
    }

    public void GetSurfaceMotion(Vector3 position, out float height, out float verticalVelocity)
    {
        PrepareSamples();
        PrepareDisturbances();
        height = waterLevel;
        verticalVelocity = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            WaveSample wave = samples[i];
            float phase = (position.x * wave.dx + position.z * wave.dz) * wave.k + wave.phase;
            height += Mathf.Sin(phase) * wave.height;
            verticalVelocity += Mathf.Cos(phase) * wave.height * wave.speed;
        }
        for (int i = 0; i < disturbanceCount; i++)
        {
            disturbances[i].Sample(position, out float extra, out _, out float velocity);
            height += extra;
            verticalVelocity += velocity;
        }
    }

    public Vector3 GetNormal(Vector3 worldPosition)
    {
        GetHeightAndNormal(worldPosition, out _, out Vector3 normal);
        return normal;
    }

    public void GetHeightAndNormal(Vector3 position, out float height, out Vector3 normal)
    {
        GetHeightAndGradient(position, out height, out normal);
        normal.Normalize();
    }

    public void GetHeightAndGradient(Vector3 position, out float height, out Vector3 normal)
    {
        GetSurfaceSampler().GetHeightAndGradient(position, out height, out normal);
    }

    public void SetSeaState(
        SeaState newState,
        float transitionTime
    )
    {
        SetSeaState(newState, transitionTime, 1f, 1f, 1f);
    }

    public void SetSeaState(SeaState newState, float transitionTime,
        float heightMultiplier, float lengthMultiplier, float speedMultiplier)
    {
        SeaPreset targetPreset =
            GetPreset(newState);

        if (targetPreset == null ||
            targetPreset.waves == null)
        {
            Debug.LogWarning(
                $"WaveSystem: preset {newState} is not configured."
            );

            return;
        }

        if (transitionCoroutine != null)
        {
            StopCoroutine(transitionCoroutine);
            transitionCoroutine = null;
        }

        Wave[] waves = CopyWaves(targetPreset.waves);
        foreach (Wave wave in waves)
        {
            wave.height *= Mathf.Max(0f, heightMultiplier);
            wave.length = Mathf.Max(0.1f, wave.length * lengthMultiplier);
            wave.speed *= Mathf.Max(0f, speedMultiplier);
        }

        currentState = newState;
        if (transitionTime <= 0f || currentWaves == null)
        {
            currentWaves = waves;
            return;
        }

        transitionCoroutine =
            StartCoroutine(
                TransitionToPreset(
                    new SeaPreset { waves = waves },
                    transitionTime
                )
            );

    }

    public void SetSeaState(SeaState newState)
    {
        SetSeaState(
            newState,
            defaultTransitionTime
        );
    }

    private IEnumerator TransitionToPreset(
        SeaPreset targetPreset,
        float duration
    )
    {
        if (currentWaves == null)
        {
            currentWaves =
                CopyWaves(targetPreset.waves);

            yield break;
        }

        Wave[] startWaves =
            CopyWaves(currentWaves);

        Wave[] targetWaves =
            CopyWaves(targetPreset.waves);



        Wave[] resultWaves = CreateTransitionWaves(startWaves, targetWaves);

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            float t =
                duration <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        elapsed / duration
                    );


            t = t * t * (3f - 2f * t);

            UpdateTransitionHeights(resultWaves, startWaves, targetWaves, t);

            currentWaves = resultWaves;
            sampleTime = float.NaN;

            yield return null;
        }

        currentWaves =
            CopyWaves(targetWaves);

        transitionCoroutine = null;
    }

    private Wave[] CreateTransitionWaves(Wave[] start, Wave[] target)
    {
        Wave[] result = new Wave[start.Length + target.Length];
        CopyWaves(start).CopyTo(result, 0);
        CopyWaves(target).CopyTo(result, start.Length);
        UpdateTransitionHeights(result, start, target, 0f);
        return result;
    }

    private static void UpdateTransitionHeights(Wave[] result, Wave[] start, Wave[] target, float blend)
    {
        blend = Mathf.Clamp01(blend);
        for (int i = 0; i < start.Length; i++)
            result[i].height = start[i].height * (1f - blend);
        for (int i = 0; i < target.Length; i++)
            result[start.Length + i].height = target[i].height * blend;
    }

    private SeaPreset GetPreset(SeaState state)
    {
        switch (state)
        {
            case SeaState.Calm:
                return calm;

            case SeaState.Normal:
                return normal;

            case SeaState.Rough:
                return rough;

            case SeaState.Storm:
                return storm;

            case SeaState.Extreme:
                return extreme;
        }

        return null;
    }

    private Wave[] CopyWaves(Wave[] source)
    {
        if (source == null)
            return new Wave[0];

        Wave[] result =
            new Wave[source.Length];

        for (int i = 0; i < source.Length; i++)
        {
            result[i] = new Wave
            {
                height = source[i] != null ? source[i].height : 0f,
                length = source[i] != null ? Mathf.Max(0.1f, source[i].length) : 10f,
                speed = source[i] != null ? source[i].speed : 0f,
                direction = source[i] != null ? source[i].direction : 0f
            };
        }

        return result;
    }
}
