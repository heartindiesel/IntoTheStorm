using UnityEngine;

/// <summary>Soft world-XZ boundary, matching MapGenerator and the ship chart.</summary>
[RequireComponent(typeof(PlayerHealth))]
public class ShipBoundaryZone : MonoBehaviour
{
    [SerializeField] private MapGenerator mapGenerator;
    [Min(0f)] public float warningDistance = 20f;
    [Min(0f)] public float graceSeconds = 5f;
    [Range(0f, 1f)] public float minimumDamageFraction = .03f;
    [Range(0f, 1f)] public float maximumDamageFraction = .1f;
    [Min(1f)] public float maximumDamageDistance = 100f;

    public enum ZoneState { Safe, Warning, Returning, Damaging }
    public ZoneState State { get; private set; }
    public float OutsideSeconds { get; private set; }
    public float ReturnSeconds => Mathf.Max(0f, graceSeconds - OutsideSeconds);
    public float OutsideDistance { get; private set; }
    public float DamageFraction { get; private set; }
    private PlayerHealth health;
    private float pendingDamage, damageSeconds;

    private void Awake() => health = GetComponent<PlayerHealth>();
    private void Start()
    {
        if (mapGenerator == null) mapGenerator = FindFirstObjectByType<MapGenerator>();
        if (mapGenerator == null)
            Debug.LogWarning("ShipBoundaryZone: assign a MapGenerator to enable the boundary.", this);
    }

    private void Update() => Tick(Time.deltaTime, GameManager.CanPlay);

    // Signed distance: negative inside, zero on the edge, positive outside (including corners).
    public static float SignedDistance(Vector3 position, Vector2 mapSize)
    {
        float x = Mathf.Abs(position.x) - Mathf.Max(1f, mapSize.x) * .5f;
        float z = Mathf.Abs(position.z) - Mathf.Max(1f, mapSize.y) * .5f;
        return new Vector2(Mathf.Max(x, 0f), Mathf.Max(z, 0f)).magnitude + Mathf.Min(Mathf.Max(x, z), 0f);
    }

    private void Tick(float deltaTime, bool canPlay)
    {
        // Do not reset the grace period when pausing or entering the roulette.
        if (!canPlay || mapGenerator == null || health == null || health.IsDead) return;
        float distance = SignedDistance(transform.position, mapGenerator.mapSize);
        OutsideDistance = Mathf.Max(0f, distance);
        if (distance <= 0f)
        {
            OutsideSeconds = pendingDamage = damageSeconds = DamageFraction = 0f;
            State = distance >= -Mathf.Max(0f, warningDistance) ? ZoneState.Warning : ZoneState.Safe;
        }
        else
        {
            float previous = OutsideSeconds;
            OutsideSeconds += Mathf.Max(0f, deltaTime);
            State = OutsideSeconds < graceSeconds ? ZoneState.Returning : ZoneState.Damaging;
            DamageFraction = Mathf.Lerp(minimumDamageFraction,
                Mathf.Max(minimumDamageFraction, maximumDamageFraction),
                Mathf.Clamp01(distance / Mathf.Max(1f, maximumDamageDistance)));
            float damagingTime = Mathf.Max(0f, OutsideSeconds - Mathf.Max(previous, graceSeconds));
            pendingDamage += health.MaxHealth * DamageFraction * damagingTime;
            damageSeconds += damagingTime;
            // Batch damage to avoid Health's per-hit logging every frame.
            if (damageSeconds >= .5f)
            {
                health.TakeDamage(pendingDamage);
                pendingDamage = damageSeconds = 0f;
            }
        }
        UIManager.Instance?.ShowBoundary(this);
    }

    private void OnDisable()
    {
        State = ZoneState.Safe;
        OutsideSeconds = OutsideDistance = DamageFraction = pendingDamage = damageSeconds = 0f;
        UIManager.Instance?.HideBoundary();
    }
}
