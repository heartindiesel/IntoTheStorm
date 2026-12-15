using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(ShipController), typeof(PlayerHealth))]
public class ShipAbilityController : MonoBehaviour
{
    public enum Ability { None, Repair, Shield, Boost, Shockwave, Mine, BoardingHarpoon, AreaBlast, EmergencyKit, EscapeBurst }
    public InputActionReference useAbilityAction;
    [HideInInspector] public TMPro.TMP_Text abilityLabel;
    public UnityEngine.UI.Image abilityImage;
    public Sprite[] abilityIcons = new Sprite[8];
    public SeaAbilityMine minePrefab;
    public AbilityPulse pulsePrefab;
    public BoardingHarpoon harpoonPrefab;
    public AbilityPulse areaBlastPulsePrefab;
    public GameObject areaBlastEffectPrefab;
    public GameSoundEffect areaBlastSound = new();
    [Min(0.1f)] public float areaBlastEffectLifetime = 8f;
    [Range(0f, 1f)] public float repairFraction = 0.3f;
    [Min(0f)] public float shieldCapacity = 35f;
    [Min(0f)] public float shieldDuration = 8f;
    [Min(0f)] public float boostDuration = 4f;
    [Min(1f)] public float shockwaveRadius = 35f;
    [Min(0f)] public float shockwaveDamage = 25f;
    [Min(0f)] public float shockwaveImpulse = 2.5f;
    [Header("Boarding Harpoon")]
    [Min(1f)] public float harpoonRange = 75f;
    [Range(1f, 180f)] public float harpoonCone = 70f;
    [Header("Area Blast")]
    [Min(1f)] public float areaBlastRadius = 28f;
    [Min(0f)] public float areaBlastDamage = 80f;
    [Range(0f, 1f)] public float areaBlastEdgeDamage = 0.5f;
    [SerializeField] private Ability heldAbility;
    private PlayerHealth health;
    private InputAction useInput;
    private BoardingHarpoon activeHarpoon;
    private readonly RaycastHit[] harpoonHits = new RaycastHit[48];
    private float shield, shieldEnd, boostEnd, nextLabelRefresh;
    private float targetNoticeEnd;
    [SerializeField] private TMPro.TextMeshProUGUI abilityBadge;
    [SerializeField] private TMPro.TextMeshProUGUI abilityNameLabel;
    public Ability HeldAbility => heldAbility;
    public float ShieldRemaining => Time.time < shieldEnd ? shield : 0f;
    public float BoostStrength => Time.time < boostEnd ? Mathf.Clamp01((boostEnd - Time.time) / 0.5f) : 0f;
    public BoardingHarpoon ActiveHarpoon => activeHarpoon;
    public static Ability RollAbility() => (Ability)Random.Range(1, (int)Ability.EscapeBurst + 1);
    public static string GetAbilityName(Ability ability)
    {
        switch (ability)
        {
            case Ability.Boost: return "Powder Boost";
            case Ability.Shockwave: return "Repulsor";
            case Ability.BoardingHarpoon: return "Boarding Harpoon";
            case Ability.AreaBlast: return "Area Blast";
            case Ability.EmergencyKit: return "Emergency Kit";
            case Ability.EscapeBurst: return "Escape Burst";
            default: return ability.ToString();
        }
    }

    public string GetAbilityDescription(Ability ability)
    {
        switch (ability)
        {
            case Ability.Repair: return $"Restore {repairFraction * 100:0}% of maximum hull health.";
            case Ability.Shield: return $"Absorb up to {shieldCapacity:0} damage for {shieldDuration:0.#} seconds.";
            case Ability.Boost: return $"Boost thrust and speed for {boostDuration:0.#} seconds.";
            case Ability.Shockwave: return $"Damage and push enemies within {shockwaveRadius:0} m.";
            case Ability.Mine: return "Drop a mine behind the ship. It explodes near enemies.";
            case Ability.BoardingHarpoon: return $"Pull an enemy ahead within {harpoonRange:0} m.";
            case Ability.AreaBlast: return $"Blast enemies within {areaBlastRadius:0} m. Damage falls with distance.";
            case Ability.EmergencyKit: return $"Restore {repairFraction * 50:0}% hull and gain {shieldCapacity * .5f:0.#} shield.";
            case Ability.EscapeBurst: return "Boost speed and push nearby enemies away.";
            default: return "Collect a rainbow crate to get an ability.";
        }
    }

    private void Notify(string text, float seconds = 5f) => GetComponent<GameplayHints>()?.ShowNotice(text, seconds);

    private void Awake() => health = GetComponent<PlayerHealth>();
    private void OnEnable()
    {
        useInput = GameInputActions.Acquire(useAbilityAction);
        RefreshLabel();
    }
    private void OnDisable()
    {
        GameInputActions.Release(useInput);
        useInput = null;
        shield = shieldEnd = boostEnd = 0f;
        targetNoticeEnd = 0f;
        if (activeHarpoon != null) Destroy(activeHarpoon.gameObject);
        activeHarpoon = null;
    }
    private void Update()
    {
        if (GameManager.CanPlay && useInput != null && useInput.WasPressedThisFrame())
            TryUse();
        if (Time.unscaledTime >= nextLabelRefresh)
        {
            nextLabelRefresh = Time.unscaledTime + 0.1f;
            RefreshLabel();
        }
    }
    public bool TryCollect(Ability ability)
    {
        if (!isActiveAndEnabled || !GameManager.CanPlay || health == null || health.IsDead ||
            heldAbility != Ability.None || ability <= Ability.None || ability > Ability.EscapeBurst)
            return false;
        heldAbility = ability;
        targetNoticeEnd = 0f;
        Notify(GetAbilityName(ability) + "\n" + GetAbilityDescription(ability));
        RefreshLabel();
        return true;
    }
    public bool TryUse()
    {
        if (!isActiveAndEnabled || !GameManager.CanPlay || health == null || health.IsDead || heldAbility == Ability.None)
            return false;
        switch (heldAbility)
        {
            case Ability.Repair:
                if (health.CurrentHealth >= health.MaxHealth) { Notify("Hull is full. Repair saved.", 2f); return false; }
                health.Heal(health.MaxHealth * repairFraction);
                break;
            case Ability.Shield:
                shield = shieldCapacity;
                shieldEnd = Time.time + shieldDuration;
                break;
            case Ability.Boost:
                boostEnd = Time.time + boostDuration;
                break;
            case Ability.Shockwave:
                Blast(transform.position, shockwaveRadius, shockwaveDamage, shockwaveImpulse, health);
                break;
            case Ability.Mine:
                if (minePrefab == null) return false;
                var mine = Instantiate(minePrefab, transform.position - transform.forward * 10f, Quaternion.identity);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(mine.gameObject, gameObject.scene);
                mine.Owner = health;
                break;
            case Ability.BoardingHarpoon:
                if (harpoonPrefab == null) return false;
                EnemyHealth target = FindHarpoonTarget();
                if (target == null)
                {
                    targetNoticeEnd = Time.unscaledTime + 2f;
                    Notify("No clear target ahead. Harpoon saved.", 2f);
                    RefreshLabel();
                    return false;
                }
                if (activeHarpoon != null) Destroy(activeHarpoon.gameObject);
                activeHarpoon = Instantiate(harpoonPrefab, transform.position, Quaternion.identity);
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(activeHarpoon.gameObject, gameObject.scene);
                activeHarpoon.Attach(health, target);
                break;
            case Ability.AreaBlast:
                Blast(transform.position, areaBlastRadius, areaBlastDamage, 1f, health, areaBlastEdgeDamage);
                if (areaBlastEffectPrefab != null)
                {
                    var effect = Instantiate(areaBlastEffectPrefab, transform.position + Vector3.up * 2f, Quaternion.identity);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(effect, gameObject.scene);
                    effect.transform.localScale *= 1.4f;
                    Destroy(effect, Mathf.Max(0.1f, areaBlastEffectLifetime));
                }
                areaBlastSound?.PlayAt(transform.position);
                break;
            case Ability.EmergencyKit:
                health.Heal(health.MaxHealth * repairFraction * 0.5f);
                shield = shieldCapacity * 0.5f;
                shieldEnd = Time.time + shieldDuration;
                break;
            case Ability.EscapeBurst:
                boostEnd = Time.time + boostDuration;
                Blast(transform.position, shockwaveRadius * 0.6f, 0f, shockwaveImpulse, health);
                break;
        }
        targetNoticeEnd = 0f;
        AbilityPulse selectedPulse = heldAbility == Ability.AreaBlast && areaBlastPulsePrefab != null
            ? areaBlastPulsePrefab : pulsePrefab;
        if (selectedPulse != null)
        {
            var pulse = Instantiate(selectedPulse, transform.position, Quaternion.identity);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(pulse.gameObject, gameObject.scene);
            pulse.radius = 7f;
            if (heldAbility == Ability.AreaBlast)
                pulse.radius = areaBlastRadius;
            else if (heldAbility == Ability.Shockwave)
                pulse.radius = shockwaveRadius;
            else if (heldAbility == Ability.EscapeBurst)
                pulse.radius = shockwaveRadius * 0.6f;
        }
        heldAbility = Ability.None;
        RefreshLabel();
        return true;
    }
    public float AbsorbDamage(float damage)
    {
        if (!isActiveAndEnabled || ShieldRemaining <= 0f) return damage;
        float absorbed = Mathf.Min(shield, Mathf.Max(0f, damage));
        shield -= absorbed;
        return damage - absorbed;
    }
    public static void Blast(Vector3 centre, float radius, float damage, float impulse, PlayerHealth owner,
        float edgeDamageMultiplier = 1f)
    {
        if (!GameManager.CanPlay) return;
        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!enemy.isActiveAndEnabled || enemy.IsDead ||
                (owner != null && enemy.transform.IsChildOf(owner.transform))) continue;
            Vector3 offset = Vector3.ProjectOnPlane(enemy.transform.position - centre, Vector3.up);
            if (offset.sqrMagnitude > radius * radius) continue;
            float falloff = Mathf.Lerp(1f, Mathf.Clamp01(edgeDamageMultiplier),
                offset.magnitude / Mathf.Max(0.01f, radius));
            enemy.TakeDamage(damage * falloff);
            if (enemy.IsDead)
            {
                if (owner != null && !owner.IsDead) owner.GetComponent<PlayerKillRewards>()?.RegisterKill();
            }
            else if (enemy.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic)
                body.AddForce((offset.sqrMagnitude > 0.01f ? offset.normalized : Vector3.forward) * impulse,
                    ForceMode.VelocityChange);
        }
    }
    public EnemyHealth FindHarpoonTarget()
    {
        EnemyHealth best = null;
        float bestScore = float.PositiveInfinity;
        Vector3 origin = transform.position + Vector3.up * 2f;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        int mask = ~LayerMask.GetMask("Water", "UI", "Projectile");
        foreach (EnemyHealth enemy in FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None))
        {
            if (!enemy.isActiveAndEnabled || enemy.IsDead ||
                !enemy.TryGetComponent<Rigidbody>(out var targetBody) || targetBody.isKinematic) continue;
            Vector3 target = enemy.transform.position + Vector3.up * 2f;
            Vector3 direction = target - origin;
            float distance = direction.magnitude;
            Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
            float angle = Vector3.Angle(forward, flat);
            if (distance < 3f || distance > harpoonRange || angle > harpoonCone * 0.5f) continue;
            int hits = Physics.RaycastNonAlloc(origin, direction / distance, harpoonHits, distance, mask,
                QueryTriggerInteraction.Ignore);
            bool blocked = hits == harpoonHits.Length;
            for (int i = 0; i < hits && !blocked; i++)
            {
                Transform hit = harpoonHits[i].collider.transform;
                if (!hit.IsChildOf(transform) && !hit.IsChildOf(enemy.transform)) blocked = true;
            }
            float score = distance + angle * 0.5f;
            if (!blocked && score < bestScore) { best = enemy; bestScore = score; }
        }
        return best;
    }
    private void RefreshLabel()
    {
        string abilityName = heldAbility == Ability.None ? "" : GetAbilityName(heldAbility);
        if (abilityLabel != null) abilityLabel.text = abilityName;
        if (abilityImage == null) return;

        if (abilityNameLabel != null) abilityNameLabel.text = abilityName;
        abilityImage.sprite = GetAbilityIcon(heldAbility);
        abilityImage.enabled = heldAbility != Ability.None && abilityImage.sprite != null;
        abilityImage.color = Time.unscaledTime < targetNoticeEnd ? new Color(1f, 0.4f, 0.4f) : Color.white;

        if (abilityBadge == null) return;
        bool showBadge = heldAbility == Ability.EmergencyKit || heldAbility == Ability.EscapeBurst;
        if (showBadge) abilityBadge.text = heldAbility == Ability.EmergencyKit ? "KIT" : "ESC";
        abilityBadge.gameObject.SetActive(showBadge);
    }
    public Sprite GetAbilityIcon(Ability ability)
    {
        int index = (int)ability;
        if (abilityIcons == null || index >= abilityIcons.Length || abilityIcons[index] == null)
        {
            if (ability == Ability.EmergencyKit) index = (int)Ability.Repair;
            else if (ability == Ability.EscapeBurst) index = (int)Ability.Boost;
        }
        return abilityIcons != null && index > 0 && index < abilityIcons.Length ? abilityIcons[index] : null;
    }
}
