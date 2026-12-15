using UnityEngine;

public class PlayerHealth : Health
{
    private PlayerHitFeedback hitFeedback;

    protected override void Awake()
    {
        base.Awake();
        hitFeedback = GetComponent<PlayerHitFeedback>();
        if (hitFeedback == null) hitFeedback = gameObject.AddComponent<PlayerHitFeedback>();
    }

    public override void TakeDamage(float damage)
    {
        float before = CurrentHealth;
        base.TakeDamage(damage);
        float lost = before - CurrentHealth;
        if (lost > 0f && hitFeedback != null) hitFeedback.Play(lost, MaxHealth);
    }

    protected override void Die()
    {
        Debug.Log("PLAYER DIED");

        base.Die();
        if (GameManager.Instance != null)
            GameManager.Instance.GameOver();
    }
}
