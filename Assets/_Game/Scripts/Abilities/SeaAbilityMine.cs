using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class SeaAbilityMine : MonoBehaviour
{
    public PlayerHealth Owner { get; set; }
    public AbilityPulse pulsePrefab;
    [Min(0f)] public float armingTime = 1.2f;
    [Min(1f)] public float lifetime = 35f;
    [Min(1f)] public float triggerRadius = 6f;
    [Min(1f)] public float blastRadius = 14f;
    [Min(0f)] public float damage = 40f;
    private float age, nextScan;
    private bool detonated;
    private Rigidbody body;
    private WaveSystem water;
    private Vector3 anchor;
    private void Start()
    {
        body = GetComponent<Rigidbody>();
        anchor = transform.position;
        water = FindFirstObjectByType<WaveSystem>();
    }
    private void FixedUpdate()
    {
        if (!GameManager.CanPlay || detonated) return;
        age += Time.fixedDeltaTime;
        Vector3 p = anchor;
        p.y = (water != null ? water.GetHeight(anchor) : 0f) + 0.4f;
        body.MovePosition(p);
        if (age >= lifetime) { Destroy(gameObject); return; }
        if (age < armingTime || age < nextScan) return;
        nextScan = age + 0.15f;
        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!enemy.isActiveAndEnabled || enemy.IsDead) continue;
            Vector3 offset = Vector3.ProjectOnPlane(enemy.transform.position - p, Vector3.up);
            if (offset.sqrMagnitude > triggerRadius * triggerRadius) continue;
            detonated = true;
            ShipAbilityController.Blast(p, blastRadius, damage, 2f, Owner);
            if (pulsePrefab != null)
            {
                var pulse = Instantiate(pulsePrefab, p, Quaternion.identity);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pulse.gameObject, gameObject.scene);
                pulse.radius = blastRadius;
            }
            Destroy(gameObject);
            break;
        }
    }
}
