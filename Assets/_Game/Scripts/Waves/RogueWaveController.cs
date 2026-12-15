using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-20)]
[DisallowMultipleComponent]
[RequireComponent(typeof(WaveSystem))]
public class RogueWaveController : MonoBehaviour
{
    public Transform playerShip;
    public Material foamMaterial;
    public Vector2 firstWaveDelay = new Vector2(35f, 55f);
    public Vector2 interval = new Vector2(75f, 120f);
    [Min(1f)] public float height = 6f;
    [Min(5f)] public float halfWidth = 22f;
    [Min(10f)] public float halfSpan = 90f;
    [Min(1f)] public float travelSpeed = 10f;
    [Min(5f)] public float approachDistance = 140f;
    [Min(10f)] public float duration = 28f;
    [Min(0f)] public float pushAcceleration = 2.5f;
    public bool IsActive { get; private set; }
    public float RemainingSeconds => IsActive ? Mathf.Max(0f, duration - age) : countdown;
    private WaveSystem water;
    private System.Random random;
    private Vector3 origin, direction;
    private float age, countdown, nextVisualUpdate;
    private LineRenderer[] ribbons;
    private readonly Vector3[] positions = new Vector3[96];
    private readonly Collider[] colliders = new Collider[96];
    private readonly HashSet<Rigidbody> affected = new();
    private MaterialPropertyBlock properties;
    private static readonly int FlowTime = Shader.PropertyToID("_FlowTime");

    private void OnEnable()
    {
        water = GetComponent<WaveSystem>();
        water.SetRogueWave(this);
    }

    private void Start()
    {
        if (playerShip == null)
        {
            ShipController ship = FindFirstObjectByType<ShipController>();
            if (ship != null) playerShip = ship.transform;
        }
        random = new System.Random(Guid.NewGuid().GetHashCode());
        countdown = Range(firstWaveDelay);
        properties = new MaterialPropertyBlock();
        ribbons = new LineRenderer[3];
        for (int i = 0; i < ribbons.Length; i++)
            ribbons[i] = SeaHazardVisuals.CreateRibbon(transform, foamMaterial, "Rogue wave crest " + i, 1.8f);
    }

    public void LaunchWave(Vector3 start, Vector3 heading)
    {
        origin = start;
        direction = Vector3.ProjectOnPlane(heading, Vector3.up).normalized;
        if (direction.sqrMagnitude < .01f) direction = Vector3.forward;
        age = 0f;
        IsActive = true;
        water.InvalidateDisturbances();
    }

    private float Range(Vector2 range) => Mathf.Lerp(Mathf.Max(1f, range.x), Mathf.Max(range.x, range.y), (float)random.NextDouble());

    private void Update() => Tick(Time.deltaTime);

    private void Tick(float deltaTime)
    {
        if (!GameManager.CanPlay || playerShip == null || random == null || deltaTime <= 0f) return;
        if (!IsActive)
        {
            countdown -= deltaTime;
            if (countdown > 0f) return;
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            Vector3 heading = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            LaunchWave(playerShip.position - heading * approachDistance, heading);
        }
        age += deltaTime;
        if (age >= duration)
        {
            IsActive = false;
            countdown = Range(interval);
            if (ribbons != null) foreach (var line in ribbons) line.enabled = false;
        }
        water.InvalidateDisturbances();
    }

    public SeaDisturbance GetDisturbance()
    {
        float fadeTime = Mathf.Min(4f, duration * .25f);
        float ramp = Mathf.Clamp01(Mathf.Min(age, duration - age) / fadeTime);
        float envelope = ramp * ramp * (3f - 2f * ramp);
        float envelopeVelocity = 0f;
        if (ramp < 1f)
        {
            float rampDirection = age < duration * .5f ? 1f : -1f;
            envelopeVelocity = 6f * ramp * (1f - ramp) / fadeTime * rampDirection;
        }
        Vector3 centre = origin + direction * (travelSpeed * age);
        return new SeaDisturbance { centre = new Vector2(centre.x, centre.z),
            direction = new Vector2(direction.x, direction.z), radius = Mathf.Max(5f, halfWidth),
            span = Mathf.Max(10f, halfSpan), amplitude = height * envelope,
            amplitudeVelocity = height * envelopeVelocity, speed = travelSpeed };
    }

    private void FixedUpdate()
    {
        if (!GameManager.CanPlay || !IsActive) return;
        SeaDisturbance sample = GetDisturbance();
        Vector3 centre = new Vector3(sample.centre.x, water.waterLevel, sample.centre.y);
        Quaternion rotation = Quaternion.LookRotation(direction);
        int count = Physics.OverlapBoxNonAlloc(centre, new Vector3(halfSpan, height + 10f, halfWidth), colliders,
            rotation, ~0, QueryTriggerInteraction.Ignore);
        Collider[] candidates = count == colliders.Length ? Physics.OverlapBox(centre,
            new Vector3(halfSpan, height + 10f, halfWidth), rotation, ~0, QueryTriggerInteraction.Ignore) : colliders;
        if (candidates != colliders) count = candidates.Length;
        affected.Clear();
        for (int i = 0; i < count; i++)
        {
            Rigidbody body = candidates[i].attachedRigidbody;
            if (!SeaHazardVisuals.IsShip(body) || !affected.Add(body)) continue;
            if (Mathf.Abs(body.worldCenterOfMass.y - water.GetHeight(body.worldCenterOfMass)) > 10f) continue;
            sample.Sample(body.worldCenterOfMass, out float crest, out _, out _);
            body.AddForce(direction * (pushAcceleration * Mathf.Clamp01(crest / Mathf.Max(1f, height))), ForceMode.Acceleration);
        }
    }

    private void LateUpdate()
    {
        if (!GameManager.CanPlay || !IsActive || ribbons == null || Time.time < nextVisualUpdate) return;
        nextVisualUpdate = Time.time + 1f / 30f;
        SeaDisturbance sample = GetDisturbance();
        var sampler = water.GetSurfaceSampler();
        Vector3 centre = new Vector3(sample.centre.x, 0f, sample.centre.y);
        Vector3 side = Vector3.Cross(Vector3.up, direction);
        properties.SetFloat(FlowTime, Time.time);
        for (int strip = 0; strip < ribbons.Length; strip++)
        {
            for (int i = 0; i < positions.Length; i++)
            {
                float across = (i / (float)(positions.Length - 1) * 2f - 1f) * halfSpan * .95f;
                float drift = Mathf.Sin(across * .25f + Time.time * .8f + strip) * .4f;
                Vector3 point = centre + side * across + direction * ((strip - 1) * 3f + drift);
                point.y = sampler.GetHeight(point) + .16f;
                positions[i] = point;
            }
            ribbons[strip].enabled = foamMaterial != null && sample.amplitude > .1f;
            ribbons[strip].SetPositions(positions);
            ribbons[strip].SetPropertyBlock(properties);
        }
    }

    private void OnDisable()
    {
        IsActive = false;
        if (water != null) water.SetRogueWave(null);
        if (ribbons != null) foreach (var line in ribbons) if (line != null) line.enabled = false;
    }

    private void OnDestroy() => SeaHazardVisuals.DestroyRibbons(ribbons);
}
