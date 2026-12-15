using System;
using System.Collections.Generic;
using UnityEngine;


public class GameProgression : MonoBehaviour
{
    [Serializable]
    public class Stage
    {
        public string name = "Stage";
        [Header("Sea")]
        public WaveSystem.SeaState seaState;
        [Min(0f)] public float transitionTime = 12f;
        [Min(0f)] public float waveHeightMultiplier = 1f;
        [Min(0.01f)] public float waveLengthMultiplier = 1f;
        [Min(0f)] public float waveSpeedMultiplier = 1f;

        [Header("Spawning")]
        [Tooltip("Optional replacement for the default enemy prefab.")]
        public GameObject enemyPrefab;
        [Min(0)] public int maxAlive = 2;
        [Tooltip("0 = unlimited. Counts successful spawns during this stage.")]
        [Min(0)] public int totalSpawnLimit;
        [Min(0f)] public float firstSpawnDelay = 12f;
        [Tooltip("Random interval between spawn attempts, in sailing seconds.")]
        public Vector2 spawnInterval = new Vector2(15f, 25f);
        public Vector2 spawnDistance = new Vector2(45f, 65f);
        [Range(0f, 360f)] public float spawnSectorAngle = 360f;
        [Range(-180f, 180f)] public float spawnSectorOffset;

        [Header("New Enemy Stats (multipliers of prefab values)")]
        [Min(0.01f)] public float healthMultiplier = 1f;
        [Min(0.01f)] public float speedMultiplier = 1f;
        [Min(0f)] public float damageMultiplier = 1f;
        [Min(0.01f)] public float fireRateMultiplier = 1f;
        [Min(1f)] public float desiredCombatDistance = 35f;
    }

    [Header("Scene References")]
    public GameManager gameManager;
    public WaveSystem waveSystem;
    public ShipController playerShip;
    public GameObject defaultEnemyPrefab;

    [Header("Enemy Variety")]
    public EnemySpawnVariation enemyVariation = new EnemySpawnVariation();
    [Range(0f, 1f)] public float rammerChance = 0.35f;

    [Header("Stages — index = captured islands (last stage repeats)")]
    public Stage[] stages =
    {
        new Stage { name = "First island", seaState = WaveSystem.SeaState.Calm, maxAlive = 0 },
        new Stage { name = "Second island", seaState = WaveSystem.SeaState.Normal, maxAlive = 2,
            healthMultiplier = .75f,
            transitionTime = 20f, waveHeightMultiplier = 0.8f,
            waveLengthMultiplier = 1.5f, waveSpeedMultiplier = 0.6f },
        new Stage { name = "Third island", seaState = WaveSystem.SeaState.Rough, maxAlive = 2,
            firstSpawnDelay = 11f, spawnInterval = new Vector2(15f, 24f), healthMultiplier = .8f,
            transitionTime = 22f, waveHeightMultiplier = .5f, waveLengthMultiplier = 1.5f, waveSpeedMultiplier = .55f },
        new Stage { name = "Fourth island", seaState = WaveSystem.SeaState.Rough, maxAlive = 2,
            firstSpawnDelay = 10f, spawnInterval = new Vector2(15f, 23f), healthMultiplier = .85f,
            damageMultiplier = 1.05f, transitionTime = 24f, waveHeightMultiplier = .65f,
            waveLengthMultiplier = 1.55f, waveSpeedMultiplier = .55f },
        new Stage { name = "Final island", seaState = WaveSystem.SeaState.Storm,
            maxAlive = 2, firstSpawnDelay = 10f, spawnInterval = new Vector2(15f, 22f),
            transitionTime = 25f, waveHeightMultiplier = 0.4f,
            waveLengthMultiplier = 1.6f, waveSpeedMultiplier = 0.5f,
            healthMultiplier = .9f, damageMultiplier = 1.1f, fireRateMultiplier = 1.05f }
    };

    [Header("Spawn Safety")]
    [Tooltip("Colliders that block placement. Water, Projectile and UI layers are always ignored.")]
    public LayerMask spawnBlockingMask = ~0;
    [Min(1f)] public float clearanceRadius = 8f;
    [Min(1)] public int placementAttempts = 20;
    [Tooltip("Height of enemy root above the sampled water surface.")]
    public float spawnHeight = 0.5f;
    [Tooltip("0 = keep distant enemies. Otherwise despawn beyond this horizontal distance.")]
    [Min(0f)] public float despawnDistance = 180f;
    [Min(0.1f)] public float blockedSpawnRetryDelay = 3f;

    [Header("Runtime (read only)")]
    [SerializeField] private int currentStageIndex = -1;
    [SerializeField] private int aliveEnemies;
    [SerializeField] private int spawnedThisStage;
    [SerializeField] private float spawnCountdown;

    private readonly List<EnemyHealth> spawnedEnemies = new();
    private GameManager subscribedManager;
    public int CurrentStageIndex => currentStageIndex;
    public int AliveEnemies => aliveEnemies;
    public int SpawnedThisStage => spawnedThisStage;

    private void OnEnable()
    {
        if (GameManager.Instance != null)
            gameManager = GameManager.Instance;
        subscribedManager = gameManager;
        if (subscribedManager != null)
        {
            subscribedManager.StateChanged += OnStateChanged;
            subscribedManager.GameStarted += ResetRun;
        }
    }

    private void Start()
    {
        if (gameManager == null || waveSystem == null || playerShip == null)
        {
            Debug.LogError("GameProgression: assign Game Manager, Wave System and Player Ship.", this);
            enabled = false;
            return;
        }
        if (gameManager.CurrentState == GameManager.GameState.Sailing)
            ApplyStage();
    }

    private void OnDisable()
    {
        if (subscribedManager != null)
        {
            subscribedManager.StateChanged -= OnStateChanged;
            subscribedManager.GameStarted -= ResetRun;
        }
        subscribedManager = null;
    }

    private void OnStateChanged(GameManager.GameState state)
    {
        if (state == GameManager.GameState.Sailing)
            ApplyStage();
    }

    private void ResetRun()
    {
        foreach (EnemyHealth enemy in spawnedEnemies)
            if (enemy != null)
                Destroy(enemy.gameObject);
        spawnedEnemies.Clear();
        aliveEnemies = 0;
        spawnedThisStage = 0;
        currentStageIndex = -1;
    }

    public static int GetStageIndex(int capturedIslands, int stageCount)
    {
        return stageCount <= 0 ? -1 : Mathf.Clamp(capturedIslands, 0, stageCount - 1);
    }

    private void ApplyStage()
    {
        int index = GetStageIndex(gameManager.CapturedIslands, stages != null ? stages.Length : 0);
        if (index < 0 || stages[index] == null || index == currentStageIndex)
            return;
        currentStageIndex = index;
        spawnedThisStage = 0;
        Stage stage = stages[index];
        spawnCountdown = Mathf.Max(0f, stage.firstSpawnDelay);
        if (waveSystem != null)
            waveSystem.SetSeaState(stage.seaState, stage.transitionTime,
                stage.waveHeightMultiplier, stage.waveLengthMultiplier, stage.waveSpeedMultiplier);
        Debug.Log($"Progression: {stage.name}, captured islands: {gameManager.CapturedIslands}", this);
    }

    private void Update()
    {
        if (gameManager == null || gameManager.CurrentState != GameManager.GameState.Sailing ||
            playerShip == null || currentStageIndex < 0 || stages == null ||
            currentStageIndex >= stages.Length)
            return;

        UpdateEnemies();
        Stage stage = stages[currentStageIndex];
        if (stage == null || stage.maxAlive <= 0 ||
            (stage.totalSpawnLimit > 0 && spawnedThisStage >= stage.totalSpawnLimit))
            return;

        spawnCountdown = Mathf.Max(0f, spawnCountdown - Time.deltaTime);
        if (spawnCountdown > 0f || aliveEnemies >= stage.maxAlive)
            return;

        if (TrySpawn(stage))
        {
            spawnedThisStage++;
            aliveEnemies++;
            float min = Mathf.Max(0.1f, Mathf.Min(stage.spawnInterval.x, stage.spawnInterval.y));
            float max = Mathf.Max(min, Mathf.Max(stage.spawnInterval.x, stage.spawnInterval.y));
            spawnCountdown = UnityEngine.Random.Range(min, max);
        }
        else
            spawnCountdown = Mathf.Max(0.1f, blockedSpawnRetryDelay);
    }

    private void UpdateEnemies()
    {
        aliveEnemies = 0;
        for (int i = spawnedEnemies.Count - 1; i >= 0; i--)
        {
            EnemyHealth enemy = spawnedEnemies[i];
            if (enemy == null)
            {
                spawnedEnemies.RemoveAt(i);
                continue;
            }
            Vector3 distance = enemy.transform.position - playerShip.transform.position;
            distance.y = 0f;
            if (!enemy.IsDead && despawnDistance > 0f && distance.sqrMagnitude > despawnDistance * despawnDistance)
            {
                Destroy(enemy.gameObject);
                spawnedEnemies.RemoveAt(i);
            }
            else if (!enemy.IsDead)
                aliveEnemies++;
        }
    }

    private bool TrySpawn(Stage stage)
    {
        GameObject prefab = stage.enemyPrefab != null ? stage.enemyPrefab : defaultEnemyPrefab;

        if (prefab == null || !prefab.TryGetComponent(out EnemyHealth prefabHealth) ||
            prefabHealth.shipData == null || prefab.GetComponent<EnemyShipController>() == null)
            return false;

        float min = Mathf.Max(clearanceRadius * 2f, Mathf.Min(stage.spawnDistance.x, stage.spawnDistance.y));
        float max = Mathf.Max(min, Mathf.Max(stage.spawnDistance.x, stage.spawnDistance.y));
        int blockingMask = spawnBlockingMask.value & ~LayerMask.GetMask("Water", "Projectile", "UI");
        Vector3 forward = Vector3.ProjectOnPlane(playerShip.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f)
            forward = Vector3.forward;

        for (int attempt = 0; attempt < Mathf.Max(1, placementAttempts); attempt++)
        {
            float angle = stage.spawnSectorOffset + UnityEngine.Random.Range(
                -stage.spawnSectorAngle * 0.5f, stage.spawnSectorAngle * 0.5f);
            Vector3 position = playerShip.transform.position +
                Quaternion.AngleAxis(angle, Vector3.up) * forward * UnityEngine.Random.Range(min, max);
            position.y = waveSystem.GetHeight(position) + spawnHeight;
            if (Physics.CheckSphere(position, clearanceRadius, blockingMask, QueryTriggerInteraction.Ignore))
                continue;

            Vector3 heading = playerShip.transform.position - position;
            heading.y = 0f;
            GameObject enemy = Instantiate(prefab, position, Quaternion.LookRotation(heading.normalized, Vector3.up));
            enemy.SetActive(true);
            ConfigureEnemy(enemy, stage);
            enemyVariation?.Apply(enemy, UnityEngine.Random.value < rammerChance);
            spawnedEnemies.Add(enemy.GetComponent<EnemyHealth>());
            return true;
        }
        return false;
    }

    private void ConfigureEnemy(GameObject enemy, Stage stage)
    {
        EnemyHealth health = enemy.GetComponent<EnemyHealth>();
        health.SetMaxHealth(health.MaxHealth * Mathf.Max(0.01f, stage.healthMultiplier), true);
        EnemyShipController movement = enemy.GetComponent<EnemyShipController>();
        if (movement.rb == null)
            movement.rb = enemy.GetComponent<Rigidbody>();
        movement.maxSpeed *= Mathf.Max(0.01f, stage.speedMultiplier);
        movement.reverseSpeed *= Mathf.Max(0.01f, stage.speedMultiplier);
        foreach (BuoyancyPoint point in enemy.GetComponentsInChildren<BuoyancyPoint>(true))
        {
            point.waveSystem = waveSystem;
            point.ship = movement.rb;
        }
        foreach (EnemyShipNavigation controller in enemy.GetComponentsInChildren<EnemyShipNavigation>(true))
        {
            controller.ship = movement;
            controller.target = playerShip.transform;
            controller.desiredDistance = Mathf.Max(1f, stage.desiredCombatDistance);
        }
        float fireRate = Mathf.Max(0.01f, stage.fireRateMultiplier);
        foreach (CannonController cannon in enemy.GetComponentsInChildren<CannonController>(true))
        {
            cannon.damageMultiplier *= Mathf.Max(0f, stage.damageMultiplier);
            cannon.reloadTime /= fireRate;
        }
        foreach (EnemyCannonTargeting controller in enemy.GetComponentsInChildren<EnemyCannonTargeting>(true))
        {
            if (controller.cannon == null)
                controller.cannon = controller.GetComponent<CannonController>();
            controller.target = playerShip.transform;
            controller.targetRigidbody = playerShip.rb;
            controller.fireDelay /= fireRate;
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (playerShip == null || stages == null || stages.Length == 0)
            return;
        Stage stage = stages[Mathf.Clamp(currentStageIndex, 0, stages.Length - 1)];
        if (stage == null)
            return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(playerShip.transform.position, stage.spawnDistance.x);
        Gizmos.DrawWireSphere(playerShip.transform.position, stage.spawnDistance.y);
    }
}
