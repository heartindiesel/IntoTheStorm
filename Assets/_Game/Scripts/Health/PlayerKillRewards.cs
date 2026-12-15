using UnityEngine;

[RequireComponent(typeof(PlayerHealth))]
public class PlayerKillRewards : MonoBehaviour
{
    [Min(0f)] public float healPerKill = 10f;

    public int KillCount { get; private set; }
    public int RareUpgradeBonusPercent => Mathf.Min(KillCount, 25) * 4;

    private PlayerHealth health;
    private GameManager game;

    private void Awake()
    {
        health = GetComponent<PlayerHealth>();
    }

    private void OnEnable() => BindGame();
    private void Start() => BindGame();

    private void BindGame()
    {
        if (game == GameManager.Instance) return;
        if (game != null) game.GameStarted -= ResetRewards;
        game = GameManager.Instance;
        if (game != null) game.GameStarted += ResetRewards;
    }

    public void RegisterKill()
    {
        if (health == null || health.IsDead || !GameManager.CanPlay) return;
        KillCount++;
        health.Heal(healPerKill);
    }

    private void ResetRewards() => KillCount = 0;

    private void OnDisable()
    {
        if (game != null) game.GameStarted -= ResetRewards;
        game = null;
    }
}
