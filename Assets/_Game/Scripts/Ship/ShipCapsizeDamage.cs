using UnityEngine;

public class ShipCapsizeDamage : MonoBehaviour
{
    [Header("Damage")]
    [SerializeField] private float damagePerSecond = 50f;
    public float DamagePerSecond => damagePerSecond;

    [Header("Capsize detection")]
    [SerializeField, Range(-1f, 0f)]
    private float upsideDownThreshold = -0.3f;

    private Health health;
    public void ReduceDamage(float percent)
    {
        damagePerSecond = Mathf.Max(5f, damagePerSecond * (1f - percent / 100f));
    }

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void Update()
    {
        if (health == null)
            return;

        float uprightAmount = Vector3.Dot(transform.up, Vector3.up);

        bool isCapsized =
            uprightAmount < upsideDownThreshold;

        if (isCapsized)
            health.TakeDamage(damagePerSecond * Time.deltaTime);
    }
}
