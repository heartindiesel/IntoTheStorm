using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[RequireComponent(typeof(CannonController))]
public class CannonTrajectoryPreview : MonoBehaviour
{
    public Material previewMaterial;
    public WaveSystem waveSystem;
    public Color trajectoryColor = new Color(0.55f, 0.9f, 1f, 0.85f);
    public Color impactColor = new Color(1f, 0.75f, 0.25f, 1f);
    [Min(0.01f)] public float lineWidth = 0.06f;
    [Min(0.01f)] public float dashLength = 1.2f;
    [Min(0.01f)] public float gapLength = 0.8f;
    [Min(0.1f)] public float crossSize = 1.5f;
    [Min(0.01f)] public float crossWidth = 0.1f;

    public bool HasImpact { get; private set; }
    public Vector3 ImpactPoint { get; private set; }
    public Vector3 ImpactNormal { get; private set; }

    private CannonController cannon;
    private Transform owner;
    private Rigidbody projectileBody;
    private LineRenderer crossA, crossB;
    private readonly RaycastHit[] hits = new RaycastHit[64];
    private MaterialPropertyBlock dashProperties, crossProperties;
    private static readonly int Dashed = Shader.PropertyToID("_Dashed");
    private static readonly int PatternLength = Shader.PropertyToID("_PatternLength");
    private static readonly int DashFraction = Shader.PropertyToID("_DashFraction");

    private void Awake()
    {
        cannon = GetComponent<CannonController>();
        Rigidbody body = GetComponentInParent<Rigidbody>();
        Health health = GetComponentInParent<Health>();
        if (body != null)
            owner = body.transform;
        else if (health != null)
            owner = health.transform;
        else
            owner = transform.root;
        if (cannon.projectilePrefab != null)
            projectileBody = cannon.projectilePrefab.GetComponent<Rigidbody>();
        dashProperties = new MaterialPropertyBlock();
        crossProperties = new MaterialPropertyBlock();
        crossProperties.SetFloat(Dashed, 0f);
        crossA = CreateCrossStroke("Impact cross A");
        crossB = CreateCrossStroke("Impact cross B");
    }

    private void Start()
    {
        if (waveSystem == null) waveSystem = FindFirstObjectByType<WaveSystem>();
    }

    private LineRenderer CreateCrossStroke(string strokeName)
    {
        var stroke = new GameObject(strokeName).AddComponent<LineRenderer>();
        stroke.transform.SetParent(transform, false);
        stroke.positionCount = 2;
        stroke.useWorldSpace = true;
        stroke.enabled = false;
        stroke.shadowCastingMode = ShadowCastingMode.Off;
        stroke.receiveShadows = false;
        stroke.numCapVertices = 2;
        return stroke;
    }

    private void LateUpdate()
    {
        if (!GameManager.CanPlay || cannon.trajectoryLine == null || cannon.muzzle == null || previewMaterial == null)
        {
            Hide();
            return;
        }

        LineRenderer line = cannon.trajectoryLine;
        line.enabled = true;
        line.useWorldSpace = true;
        line.sharedMaterial = previewMaterial;
        line.textureMode = LineTextureMode.Tile;
        line.widthMultiplier = 1f;
        line.startWidth = line.endWidth = lineWidth;
        line.startColor = line.endColor = trajectoryColor;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        dashProperties.SetFloat(Dashed, 1f);
        dashProperties.SetFloat(PatternLength, Mathf.Max(0.02f, dashLength + gapLength));
        dashProperties.SetFloat(DashFraction, dashLength / Mathf.Max(0.02f, dashLength + gapLength));
        line.SetPropertyBlock(dashProperties);
        HasImpact = false;
        crossA.enabled = crossB.enabled = false;

        Vector3 start = cannon.muzzle.position;
        Vector3 velocity = cannon.muzzle.forward * cannon.projectileSpeed;
        Vector3 gravity = projectileBody == null || projectileBody.useGravity ? Physics.gravity : Vector3.zero;
        Vector3 previous = start;
        int points = Mathf.Clamp(cannon.trajectoryPoints, 2, 201);
        float step = Mathf.Max(0.01f, cannon.trajectoryStep);
        line.positionCount = points;
        line.SetPosition(0, start);
        WaveSystem.SurfaceSampler water = waveSystem != null ? waveSystem.GetSurfaceSampler() : default;
        for (int i = 1; i < points; i++)
        {
            float time = i * step;
            Vector3 position = start + velocity * time + 0.5f * gravity * time * time;
            Vector3 movement = position - previous;
            float distance = movement.magnitude;
            float nearest = float.PositiveInfinity;
            Vector3 point = position, normal = Vector3.up;
            int count = Physics.RaycastNonAlloc(previous, movement.normalized, hits, distance,
                cannon.trajectoryCollisionMask, QueryTriggerInteraction.Ignore);
            RaycastHit[] candidates = count == hits.Length ? Physics.RaycastAll(previous, movement.normalized,
                distance, cannon.trajectoryCollisionMask, QueryTriggerInteraction.Ignore) : hits;
            if (candidates != hits) count = candidates.Length;
            for (int h = 0; h < count; h++)
            {
                RaycastHit hit = candidates[h];
                if (hit.transform.IsChildOf(owner) || hit.collider.GetComponentInParent<CannonProjectile>() != null ||
                    hit.distance >= nearest) continue;
                nearest = hit.distance;
                point = hit.point;
                normal = hit.normal;
            }
            if (waveSystem != null && water.TryIntersectSegment(previous, position, out Vector3 waterPoint, out Vector3 waterNormal))
            {
                float waterDistance = Vector3.Distance(previous, waterPoint);
                if (waterDistance < nearest)
                {
                    nearest = waterDistance;
                    point = waterPoint;
                    normal = waterNormal;
                }
            }
            if (!float.IsPositiveInfinity(nearest))
            {
                line.positionCount = i + 1;
                line.SetPosition(i, point);
                ShowImpact(point, normal);
                return;
            }
            line.SetPosition(i, position);
            previous = position;
        }
    }

    private void ShowImpact(Vector3 point, Vector3 normal)
    {
        HasImpact = true;
        ImpactPoint = point;
        ImpactNormal = normal;
        Vector3 tangent = Vector3.ProjectOnPlane(cannon.muzzle.right, normal).normalized;
        if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.Cross(normal, Vector3.forward).normalized;
        if (tangent.sqrMagnitude < 0.01f) tangent = Vector3.right;
        Vector3 bitangent = Vector3.Cross(normal, tangent).normalized;
        Vector3 centre = point + normal * 0.08f;
        SetCrossStroke(crossA, centre, (tangent + bitangent).normalized * crossSize * 0.5f);
        SetCrossStroke(crossB, centre, (tangent - bitangent).normalized * crossSize * 0.5f);
    }

    private void SetCrossStroke(LineRenderer stroke, Vector3 centre, Vector3 offset)
    {
        stroke.enabled = true;
        stroke.sharedMaterial = previewMaterial;
        stroke.startWidth = stroke.endWidth = crossWidth;
        stroke.startColor = stroke.endColor = impactColor;
        stroke.SetPropertyBlock(crossProperties);
        stroke.SetPosition(0, centre - offset);
        stroke.SetPosition(1, centre + offset);
    }

    private void Hide()
    {
        HasImpact = false;
        if (cannon != null && cannon.trajectoryLine != null) cannon.trajectoryLine.enabled = false;
        if (crossA != null) crossA.enabled = false;
        if (crossB != null) crossB.enabled = false;
    }

    private void OnDisable() => Hide();

    private void OnDestroy()
    {
        if (crossA != null) Destroy(crossA.gameObject);
        if (crossB != null) Destroy(crossB.gameObject);
    }
}
