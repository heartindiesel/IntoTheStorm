using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerCannonInput : MonoBehaviour
{
    [Header("References")]
    public CannonController cannon;

    [Header("Input")]
    public InputActionReference aimAction;
    public InputActionReference fireAction;
    [Header("Aim Assistance")]
    public bool aimAssistEnabled = true;
    [Range(0f, 1f)] public float aimAssistStrength = 0.35f;
    [Min(0f)] public float aimAssistMultiplier = 2.5f;
    [Range(1f, 12f)] public float aimAssistCone = 6f;
    [Min(1f)] public float aimAssistRange = 80f;
    [Min(0f)] public float aimAssistSpeed = 5f;
    [Range(0f, 1f)] public float aimAssistLead = 0.35f;
    public LayerMask aimAssistObstacleMask = Physics.DefaultRaycastLayers;
    private InputAction aimInput;
    private InputAction fireInput;
    private EnemyHealth[] enemies = System.Array.Empty<EnemyHealth>();
    private readonly RaycastHit[] sightHits = new RaycastHit[32];
    private float nextScan;
    private EnemyHealth assistedTarget;

    private void OnEnable()
    {
        aimInput = GameInputActions.Acquire(aimAction);
        fireInput = GameInputActions.Acquire(fireAction);
        nextScan = 0f;
        if (fireInput != null) fireInput.performed += OnFire;
    }

    private void OnDisable()
    {
        if (fireInput != null) fireInput.performed -= OnFire;
        GameInputActions.Release(aimInput);
        GameInputActions.Release(fireInput);
        aimInput = fireInput = null;
        assistedTarget = null;
        enemies = System.Array.Empty<EnemyHealth>();
    }

    private void Update()
    {
        if (!GameManager.CanPlay || cannon == null ||
            aimAction == null)
            return;

        Vector2 aim =
            aimAction.action.ReadValue<Vector2>();

        cannon.Aim(
            aim.x,
            -aim.y
        );
        UpdateAimAssist(aim);
    }

    private void UpdateAimAssist(Vector2 input)
    {
        if (!aimAssistEnabled || aimAssistStrength <= 0f || cannon.muzzle == null || input.magnitude >= 0.65f)
        {
            assistedTarget = null;
            return;
        }
        if (Time.time >= nextScan)
        {
            enemies = FindObjectsByType<EnemyHealth>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            nextScan = Time.time + 0.25f;
        }
        EnemyHealth best = null;
        Vector3 bestDirection = Vector3.zero;
        float bestScore = float.PositiveInfinity;
        float bestAngle = 0f;
        foreach (EnemyHealth enemy in enemies)
        {
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsDead) continue;
            Vector3 position = enemy.transform.position + Vector3.up;
            var hull = enemy.GetComponent<Collider>();
            if (hull != null && !hull.isTrigger) position = hull.bounds.center;
            Vector3 offset = position - cannon.muzzle.position;
            if (offset.sqrMagnitude > aimAssistRange * aimAssistRange || offset.sqrMagnitude < 1f) continue;
            var body = enemy.GetComponent<Rigidbody>();
            Vector3 velocity = body != null ? body.linearVelocity * aimAssistLead : Vector3.zero;
            if (!cannon.TryGetBallisticAim(position, velocity, out Vector3 direction, out _)) continue;
            float angle = Vector3.Angle(cannon.muzzle.forward, direction);
            if (angle > aimAssistCone || !HasLineOfSight(enemy, position)) continue;
            float score = angle - (enemy == assistedTarget ? 0.75f : 0f);
            if (score >= bestScore) continue;
            bestScore = score;
            best = enemy;
            bestDirection = direction;
            bestAngle = angle;
        }
        assistedTarget = best;
        if (best == null) return;
        float edge = 1f - Mathf.Pow(bestAngle / Mathf.Max(0.01f, aimAssistCone), 2f);
        float manual = 1f - Mathf.Clamp01(input.magnitude / 0.65f);
        cannon.AssistAim(bestDirection, aimAssistStrength * edge * manual, aimAssistSpeed * manual,
            Time.deltaTime * Mathf.Max(0f, aimAssistMultiplier));
    }

    private bool HasLineOfSight(EnemyHealth enemy, Vector3 point)
    {
        Vector3 offset = point - cannon.muzzle.position;
        int count = Physics.RaycastNonAlloc(cannon.muzzle.position, offset.normalized, sightHits,
            offset.magnitude, aimAssistObstacleMask, QueryTriggerInteraction.Ignore);
        if (count == sightHits.Length) return false;
        Health owner = cannon.GetComponentInParent<Health>();
        for (int i = 0; i < count; i++)
        {
            Health hit = sightHits[i].collider.GetComponentInParent<Health>();
            if (hit != enemy && (owner == null || hit != owner)) return false;
        }
        return true;
    }

    private void OnFire(
        InputAction.CallbackContext context)
    {
        if (cannon != null)
            cannon.Fire();
    }
}
