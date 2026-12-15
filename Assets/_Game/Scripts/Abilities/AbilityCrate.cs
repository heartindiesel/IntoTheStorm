using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class AbilityCrate : MonoBehaviour
{
    public Transform visual;
    public float floatHeight = 1.3f;
    [Range(0f, 30f)] public float displayTilt = 12f;
    private Light glowLight;
    private static readonly int RainbowTime = Shader.PropertyToID("_StormAbilityCrateTime");
    private static int lastGlowFrame = -1;
    private Rigidbody body;
    private WaveSystem water;
    private Vector3 anchor;
    private bool collected;
    private float phase;
    private void Start()
    {
        body = GetComponent<Rigidbody>();
        anchor = transform.position;
        phase = Mathf.Repeat(anchor.x + anchor.z, 6.28f);
        water = FindFirstObjectByType<WaveSystem>();
        glowLight = GetComponent<Light>();
    }
    private void FixedUpdate()
    {
        if (!GameManager.CanPlay) return;
        if (lastGlowFrame != Time.frameCount)
        {
            lastGlowFrame = Time.frameCount;
            Shader.SetGlobalFloat(RainbowTime, Time.time);
        }
        if (glowLight != null)
            glowLight.color = Color.HSVToRGB(Mathf.Repeat(Time.time * 0.12f + phase * 0.15f, 1f), 0.65f, 1f);
        Vector3 p = anchor;
        Vector3 normal = Vector3.up;
        if (water != null) water.GetSurfaceSampler().GetHeightAndGradient(anchor, out p.y, out normal);
        p.y += floatHeight + Mathf.Sin(Time.time * 1.7f + phase) * 0.2f;
        body.MovePosition(p);
        if (visual != null)
            visual.localRotation = Quaternion.RotateTowards(Quaternion.identity,
                Quaternion.FromToRotation(Vector3.up, normal), 12f) * Quaternion.Euler(displayTilt, Time.time * 25f + phase, displayTilt);
    }
    private void OnTriggerEnter(Collider other) => TryCollect(other);
    private void OnTriggerStay(Collider other) => TryCollect(other);
    private void TryCollect(Collider other)
    {
        if (collected || !GameManager.CanPlay) return;
        var player = other.GetComponentInParent<ShipAbilityController>();
        if (player == null || player.HeldAbility != ShipAbilityController.Ability.None) return;
        var ability = ShipAbilityController.RollAbility();
        if (!player.TryCollect(ability)) return;
        collected = true;
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
