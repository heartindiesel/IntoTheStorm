using UnityEngine;

public class ShipRegeneration : MonoBehaviour
{
    public float healthPerSecond;
    public float loweredCenter;
    private Health health;
    private void Awake() { health = GetComponent<Health>(); }
    private void Update()
    {
        if (GameManager.CanPlay && health != null && !health.IsDead)
            health.Heal(Mathf.Clamp(healthPerSecond, 0f, 2f) * Time.deltaTime);
    }
}
