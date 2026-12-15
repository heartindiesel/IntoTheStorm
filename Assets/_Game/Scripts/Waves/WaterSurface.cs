using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class WaterSurface : MonoBehaviour
{
    [Header("References")]
    public WaveSystem waveSystem;

    [Header("Water Size")]
    [Min(1f)]
    public float size = 50f;

    [Header("Mesh")]
    [Range(10, 200)]
    public int resolution = 100;

    [Header("Update")]
    public bool updateNormals = true;
    [Min(0f)] public float updateInterval = 1f / 30f;

    [Header("Crest Foam")]
    public Material crestFoamMaterial;

    private Mesh mesh;
    private MeshRenderer foamRenderer;
    private MaterialPropertyBlock foamProperties;
    private static readonly int WaterLevelId = Shader.PropertyToID("_WaterLevel");
    private static readonly int WaveAmplitudeId = Shader.PropertyToID("_WaveAmplitude");

    private Vector3[] vertices;
    private Vector2[] uvs;
    private int[] triangles;
    private Vector3[] normals;
    private float nextUpdateTime;
    private int meshResolution;

    private int RequiredResolution()
    {
        int required = Mathf.Clamp(resolution, 10, 200);
        float wavelength = waveSystem != null ? waveSystem.GetMinimumWavelength() : float.PositiveInfinity;
        if (!float.IsPositiveInfinity(wavelength))
        {
            float scale = Mathf.Max(transform.TransformVector(Vector3.right).magnitude,
                transform.TransformVector(Vector3.forward).magnitude);
            int quality = QualitySettings.GetQualityLevel();
            float samplesPerWave = 3f;
            if (quality == 0)
                samplesPerWave = 2f;
            else if (quality == 1)
                samplesPerWave = 2.5f;
            required = Mathf.Max(required, Mathf.CeilToInt(size * scale * samplesPerWave / wavelength));
        }
        return Mathf.Clamp(required, 10, 200);
    }

    private void Start()
    {
        GenerateMesh();
    }

    private void Update()
    {
        if (Time.timeScale <= 0f || Time.time < nextUpdateTime)
            return;
        int quality = QualitySettings.GetQualityLevel();
        float minimumInterval = quality == 0 ? 1f / 20f : 0f;
        nextUpdateTime = Time.time + Mathf.Max(updateInterval, minimumInterval);
        UpdateWater();
    }

    private void GenerateMesh()
    {
        if (mesh == null)
        {
            mesh = new Mesh();
            mesh.name = "Dynamic Water Mesh";
            mesh.MarkDynamic();
        }
        else mesh.Clear();
        meshResolution = RequiredResolution();

        GetComponent<MeshFilter>().mesh = mesh;

        int vertexCount = meshResolution + 1;

        vertices = new Vector3[vertexCount * vertexCount];
        normals = new Vector3[vertices.Length];
        uvs = new Vector2[vertices.Length];

        triangles = new int[meshResolution * meshResolution * 6];

        int vertexIndex = 0;

        for (int z = 0; z <= meshResolution; z++)
        {
            for (int x = 0; x <= meshResolution; x++)
            {
                float percentX = (float)x / meshResolution;
                float percentZ = (float)z / meshResolution;

                float posX = (percentX - 0.5f) * size;
                float posZ = (percentZ - 0.5f) * size;

                Vector3 position =
                    new Vector3(posX, 0f, posZ);

                vertices[vertexIndex] = position;

                uvs[vertexIndex] =
                    new Vector2(percentX, percentZ);

                vertexIndex++;
            }
        }

        int triangleIndex = 0;

        for (int z = 0; z < meshResolution; z++)
        {
            for (int x = 0; x < meshResolution; x++)
            {
                int current = z * vertexCount + x;

                int nextRow = (z + 1) * vertexCount + x;

                triangles[triangleIndex++] = current;
                triangles[triangleIndex++] = nextRow;
                triangles[triangleIndex++] = current + 1;

                triangles[triangleIndex++] = current + 1;
                triangles[triangleIndex++] = nextRow;
                triangles[triangleIndex++] = nextRow + 1;
            }
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.uv = uvs;

        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (crestFoamMaterial != null && foamRenderer == null)
        {
            var foam = new GameObject("Wave Crest Foam", typeof(MeshFilter), typeof(MeshRenderer));
            foam.layer = gameObject.layer;
            foam.transform.SetParent(transform, false);
            foam.GetComponent<MeshFilter>().sharedMesh = mesh;
            foamRenderer = foam.GetComponent<MeshRenderer>();
            foamRenderer.sharedMaterial = crestFoamMaterial;
            foamRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            foamRenderer.receiveShadows = false;
            foamRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            foamRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            foamProperties = new MaterialPropertyBlock();
        }
    }

    private void UpdateWater()
    {
        if (waveSystem == null)
            return;

        if (mesh == null || RequiredResolution() != meshResolution)
            GenerateMesh();

        Matrix4x4 localToWorld = transform.localToWorldMatrix;
        Matrix4x4 worldToLocal = transform.worldToLocalMatrix;
        Matrix4x4 normalToLocal = localToWorld.transpose;
        var sampler = waveSystem.GetSurfaceSampler();
        float spacing = size / meshResolution;
        sampler.SampleGrid(localToWorld.MultiplyPoint3x4(new Vector3(-size * .5f, 0f, -size * .5f)),
            localToWorld.MultiplyVector(Vector3.right * spacing),
            localToWorld.MultiplyVector(Vector3.forward * spacing), meshResolution + 1,
            vertices, updateNormals ? normals : null);

        for (int i = 0; i < vertices.Length; i++)
        {
            if (updateNormals)
                normals[i] = normalToLocal.MultiplyVector(normals[i]).normalized;
            vertices[i] = worldToLocal.MultiplyPoint3x4(vertices[i]);
        }

        mesh.vertices = vertices;

        if (updateNormals)
        {
            mesh.normals = normals;
        }

        mesh.RecalculateBounds();

        if (foamRenderer != null)
        {
            foamProperties.SetFloat(WaterLevelId, waveSystem.waterLevel);
            foamProperties.SetFloat(WaveAmplitudeId, sampler.WaveAmplitude);
            foamRenderer.SetPropertyBlock(foamProperties);
        }
    }

    private void OnEnable()
    {
        if (foamRenderer != null) foamRenderer.enabled = true;
    }

    private void OnDisable()
    {
        if (foamRenderer != null) foamRenderer.enabled = false;
    }

    private void OnDestroy()
    {
        if (foamRenderer != null)
        {
            if (Application.isPlaying) Destroy(foamRenderer.gameObject);
            else DestroyImmediate(foamRenderer.gameObject);
        }
        if (mesh != null)
        {
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
        }
    }
}
