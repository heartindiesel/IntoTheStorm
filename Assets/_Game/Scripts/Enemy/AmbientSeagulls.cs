using System;
using UnityEngine;

[DisallowMultipleComponent]
public class AmbientSeagulls : MonoBehaviour
{
    public GameObject birdPrefab;
    public Transform playerShip;
    public WaveSystem waveSystem;
    public MapGenerator mapGenerator;
    [Range(1, 24)] public int maximumBirds = 12;
    public Vector2Int flockSize = new Vector2Int(2, 4);
    public Vector2 spawnInterval = new Vector2(18f, 32f);
    public Vector2 lifetime = new Vector2(45f, 70f);
    public Vector2 altitude = new Vector2(14f, 28f);
    public Vector2 spawnDistance = new Vector2(30f, 70f);
    public Vector2 orbitRadius = new Vector2(18f, 30f);
    public Vector2 flightSpeed = new Vector2(5f, 8f);

    private sealed class Bird
    {
        public Transform transform;
        public Animator animator;
        public Vector3 scale;
        public Vector3 centre;
        public float radius, speed, phase, age, duration, bobPhase;
        public bool active;
    }

    private Bird[] birds;
    private System.Random random;
    private float nextFlock = 1f;
    private static readonly int FlyState = Animator.StringToHash("Fly");

    private void Start()
    {
        if (birdPrefab == null)
        {
            enabled = false;
            return;
        }
        if (playerShip == null)
        {
            ShipController ship = FindFirstObjectByType<ShipController>();
            if (ship != null) playerShip = ship.transform;
        }
        if (waveSystem == null) waveSystem = FindFirstObjectByType<WaveSystem>();
        if (mapGenerator == null) mapGenerator = FindFirstObjectByType<MapGenerator>();
        random = new System.Random(Guid.NewGuid().GetHashCode());
        birds = new Bird[Mathf.Clamp(maximumBirds, 1, 24)];
        for (int i = 0; i < birds.Length; i++)
        {
            GameObject instance = Instantiate(birdPrefab, transform);
            instance.name = "Seagull " + (i + 1);
            instance.SetActive(false);
            birds[i] = new Bird
            {
                transform = instance.transform,
                animator = instance.GetComponentInChildren<Animator>(),
                scale = instance.transform.localScale
            };
        }
    }

    private void Update() => Tick(Time.deltaTime);

    private void Tick(float deltaTime)
    {
        if (!GameManager.CanPlay || birds == null || playerShip == null || deltaTime <= 0f)
            return;

        nextFlock -= deltaTime;
        if (nextFlock <= 0f)
        {
            SpawnFlock();
            nextFlock = Range(spawnInterval);
        }
        foreach (Bird bird in birds)
        {
            if (!bird.active) continue;
            bird.age += deltaTime;
            if (bird.age >= bird.duration ||
                Vector3.SqrMagnitude(bird.centre - playerShip.position) > 250f * 250f)
            {
                bird.active = false;
                bird.transform.gameObject.SetActive(false);
                continue;
            }
            PlaceBird(bird);
        }
    }

    private void SpawnFlock()
    {
        Vector3 heading = Vector3.ProjectOnPlane(playerShip.forward, Vector3.up).normalized;
        if (heading.sqrMagnitude < 0.01f) heading = Vector3.forward;
        float bearing = Range(new Vector2(-180f, 180f));
        Vector3 centre = playerShip.position + Quaternion.Euler(0f, bearing, 0f) * heading * Range(spawnDistance);
        centre.y = (waveSystem != null ? waveSystem.waterLevel : transform.position.y) + Range(altitude);
        float radius = Range(orbitRadius);
        if (mapGenerator != null)
        {
            float extentX = Mathf.Max(0f, mapGenerator.mapSize.x * 0.5f - radius - 5f);
            float extentZ = Mathf.Max(0f, mapGenerator.mapSize.y * 0.5f - radius - 5f);
            centre.x = Mathf.Clamp(centre.x, -extentX, extentX);
            centre.z = Mathf.Clamp(centre.z, -extentZ, extentZ);
        }
        int count = random.Next(Mathf.Max(1, flockSize.x), Mathf.Max(1, Mathf.Max(flockSize.x, flockSize.y)) + 1);
        float phase = Range(new Vector2(0f, Mathf.PI * 2f));
        float speed = Range(flightSpeed) * (random.Next(2) == 0 ? -1f : 1f);
        int spawned = 0;
        foreach (Bird bird in birds)
        {
            if (bird.active) continue;
            bird.centre = centre + Vector3.up * Range(new Vector2(-2f, 2f));
            bird.radius = Mathf.Max(1f, radius + Range(new Vector2(-3f, 3f)));
            bird.speed = speed * Range(new Vector2(0.92f, 1.08f));
            bird.phase = phase + spawned * 0.25f;
            bird.bobPhase = Range(new Vector2(0f, Mathf.PI * 2f));
            bird.age = 0f;
            bird.duration = Range(lifetime);
            bird.active = true;
            PlaceBird(bird);
            bird.transform.gameObject.SetActive(true);
            if (bird.animator != null)
            {
                bird.animator.speed = Range(new Vector2(0.85f, 1.2f));
                bird.animator.Play(FlyState, 0, (float)random.NextDouble());
            }
            if (++spawned >= count) break;
        }
    }

    private static void PlaceBird(Bird bird)
    {
        float angle = bird.phase + bird.age * bird.speed / bird.radius;
        float bob = bird.age * 0.6f + bird.bobPhase;
        Vector3 offset = new Vector3(Mathf.Cos(angle) * bird.radius, Mathf.Sin(bob) * 1.2f,
            Mathf.Sin(angle) * bird.radius);
        Vector3 velocity = new Vector3(-Mathf.Sin(angle) * bird.speed, Mathf.Cos(bob) * 0.72f,
            Mathf.Cos(angle) * bird.speed);
        bird.transform.SetPositionAndRotation(bird.centre + offset,
            Quaternion.LookRotation(velocity) * Quaternion.Euler(0f, 0f, -Mathf.Sign(bird.speed) * 10f));
        float visibility = Mathf.SmoothStep(0f, 1f, Mathf.Min(bird.age / 2f, (bird.duration - bird.age) / 3f));
        bird.transform.localScale = bird.scale * visibility;
    }

    private float Range(Vector2 range) => Mathf.Lerp(range.x, range.y, (float)random.NextDouble());

    private void OnDisable()
    {
        if (birds == null) return;
        foreach (Bird bird in birds)
        {
            bird.active = false;
            if (bird.transform != null) bird.transform.gameObject.SetActive(false);
        }
        nextFlock = 1f;
    }

    private void OnValidate()
    {
        flockSize.x = Mathf.Clamp(flockSize.x, 1, 24);
        flockSize.y = Mathf.Clamp(flockSize.y, flockSize.x, 24);
        spawnInterval.x = Mathf.Max(1f, spawnInterval.x);
        spawnInterval.y = Mathf.Max(spawnInterval.x, spawnInterval.y);
        lifetime.x = Mathf.Max(5f, lifetime.x);
        lifetime.y = Mathf.Max(lifetime.x, lifetime.y);
        altitude.x = Mathf.Max(5f, altitude.x);
        altitude.y = Mathf.Max(altitude.x, altitude.y);
        spawnDistance.x = Mathf.Max(10f, spawnDistance.x);
        spawnDistance.y = Mathf.Max(spawnDistance.x, spawnDistance.y);
        orbitRadius.x = Mathf.Max(2f, orbitRadius.x);
        orbitRadius.y = Mathf.Max(orbitRadius.x, orbitRadius.y);
        flightSpeed.x = Mathf.Max(1f, flightSpeed.x);
        flightSpeed.y = Mathf.Max(flightSpeed.x, flightSpeed.y);
    }
}
