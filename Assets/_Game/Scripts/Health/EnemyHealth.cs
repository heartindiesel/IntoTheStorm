using UnityEngine;

public class EnemyHealth : Health
{
    [Header("Destruction VFX")]
    [SerializeField] private GameObject destructionEffectPrefab;
    [SerializeField] private Vector3 destructionEffectOffset = Vector3.up;
    [SerializeField, Min(0.1f)] private float destructionEffectLifetime = 8f;

    [Header("Sinking")]
    [SerializeField, Min(0.1f)] private float sinkingSpeed = 1.5f;
    [SerializeField, Min(0.1f)] private float sinkingAcceleration = 0.75f;
    [SerializeField, Min(0.1f)] private float submersionDepth = 1f;
    [SerializeField, Min(0.1f)] private float submersionDuration = 1f;
    private bool deathStarted;
    private Rigidbody sinkingBody;
    private Renderer[] sinkingRenderers;
    private WaveSystem sinkingWater;
    private Vector3 driftVelocity;
    private float currentSinkingSpeed;
    private float submergedTime;

    protected override void Die()
    {
        if (deathStarted)
            return;
        deathStarted = true;

        base.Die();

        if (destructionEffectPrefab != null)
        {
            Quaternion rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            GameObject effect = Instantiate(destructionEffectPrefab,
                transform.position + rotation * destructionEffectOffset, rotation);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(effect, gameObject.scene);
            Destroy(effect, Mathf.Max(0.1f, destructionEffectLifetime));
        }

        EnemyShipController controller =
            GetComponent<EnemyShipController>();

        if (controller != null)
            controller.enabled = false;

        foreach (EnemyCannonTargeting cannonTargeting in GetComponentsInChildren<EnemyCannonTargeting>())
            cannonTargeting.enabled = false;

        foreach (EnemyShipNavigation navigation in GetComponentsInChildren<EnemyShipNavigation>())
            navigation.enabled = false;

        foreach (BuoyancyPoint point in GetComponentsInChildren<BuoyancyPoint>(true))
        {
            if (sinkingWater == null && point.waveSystem != null)
                sinkingWater = point.waveSystem;
            point.enabled = false;
        }

        if (sinkingWater == null)
            sinkingWater = FindFirstObjectByType<WaveSystem>();

        sinkingRenderers = GetComponentsInChildren<Renderer>(true);
        sinkingBody = GetComponent<Rigidbody>();
        if (sinkingBody != null)
        {
            driftVelocity = sinkingBody.isKinematic ? Vector3.zero :
                Vector3.ProjectOnPlane(sinkingBody.linearVelocity, Vector3.up);
            sinkingBody.isKinematic = true;
        }

        foreach (Collider shipCollider in GetComponentsInChildren<Collider>(true))
            shipCollider.enabled = false;

        var capsizeDamage = GetComponent<ShipCapsizeDamage>();
        if (capsizeDamage != null)
            capsizeDamage.enabled = false;
    }

    private void FixedUpdate()
    {
        if (!deathStarted || !GameManager.CanPlay)
            return;

        float step = Time.fixedDeltaTime;
        currentSinkingSpeed = Mathf.MoveTowards(currentSinkingSpeed,
            Mathf.Max(0.1f, sinkingSpeed), Mathf.Max(0.1f, sinkingAcceleration) * step);
        driftVelocity *= Mathf.Exp(-step);
        Vector3 displacement = (driftVelocity - Vector3.up * currentSinkingSpeed) * step;
        if (sinkingBody != null)
            sinkingBody.MovePosition(sinkingBody.position + displacement);
        else
            transform.position += displacement;

        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;
        foreach (Renderer shipRenderer in sinkingRenderers)
        {
            if (shipRenderer == null || !shipRenderer.enabled || !shipRenderer.gameObject.activeInHierarchy ||
                !(shipRenderer is MeshRenderer || shipRenderer is SkinnedMeshRenderer))
                continue;
            if (hasBounds)
                bounds.Encapsulate(shipRenderer.bounds);
            else
            {
                bounds = shipRenderer.bounds;
                hasBounds = true;
            }
        }

        float waterHeight = 0f;
        if (sinkingWater != null)
        {
            var water = sinkingWater.GetSurfaceSampler();
            waterHeight = water.GetHeight(bounds.center);
            waterHeight = Mathf.Min(waterHeight, water.GetHeight(new Vector3(bounds.min.x, bounds.center.y, bounds.min.z)));
            waterHeight = Mathf.Min(waterHeight, water.GetHeight(new Vector3(bounds.min.x, bounds.center.y, bounds.max.z)));
            waterHeight = Mathf.Min(waterHeight, water.GetHeight(new Vector3(bounds.max.x, bounds.center.y, bounds.min.z)));
            waterHeight = Mathf.Min(waterHeight, water.GetHeight(new Vector3(bounds.max.x, bounds.center.y, bounds.max.z)));
        }

        submergedTime = bounds.max.y < waterHeight - Mathf.Max(0.1f, submersionDepth)
            ? submergedTime + step : 0f;
        if (submergedTime >= Mathf.Max(0.1f, submersionDuration))
            Destroy(gameObject);
    }
}
