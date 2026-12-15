using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class GameplayHints : MonoBehaviour
{
    public enum Tip
    {
        LowHealth, Whirlpool, Rammer, Ability, Crate, Combat, Upgrade, Controls, Capture, Chart, Boundary,
        KillRewards, Tornado, RogueWave
    }
    private const string LegacyPreferenceKey = "Storm.GameplayHints.v1";
    private const string PreferenceKey = "Storm.GameplayHints.v2";
    private const string G29Layout = "Logitech G29 Racing Wheel";
    private const int LastTip = (int)Tip.RogueWave;
    [SerializeField, HideInInspector] private string preferenceKey = PreferenceKey;
    [SerializeField] private bool showHints = true;
    [SerializeField] private bool rememberSeenHints = true;
    [SerializeField, Min(2f)] private float displaySeconds = 8f;
    [SerializeField, Min(0f)] private float gapSeconds = 4f;
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text message;
    private PlayerHealth health;
    private ShipAbilityController abilities;
    private ShipBoundaryZone boundary;
    private PlayerKillRewards killRewards;
    private int seen, pending, active = -1;
    private float remaining, gap, sailingTime, scanCountdown;
    private float slowDownUntil;
    private bool showingSlowDown;
    private string notice;
    private float noticeRemaining;
    private bool showingNotice;
    public string CurrentText => active >= 0 && message != null ? message.text : string.Empty;
    public bool IsVisible => panel != null && panel.activeInHierarchy;
    private string SeenPreferenceKey => string.IsNullOrEmpty(preferenceKey) || preferenceKey == LegacyPreferenceKey
        ? PreferenceKey : preferenceKey;

    private void Start()
    {
        health = GetComponent<PlayerHealth>();
        abilities = GetComponent<ShipAbilityController>();
        boundary = GetComponent<ShipBoundaryZone>();
        killRewards = GetComponent<PlayerKillRewards>();
        if (rememberSeenHints) seen = PlayerPrefs.GetInt(SeenPreferenceKey, 0);
        if (panel != null) panel.SetActive(false);
    }

    private void Update()
    {
        var game = GameManager.Instance;
        bool sailing = game != null && game.CurrentState == GameManager.GameState.Sailing && Time.timeScale > 0f;
        if (sailing && showHints)
        {
            sailingTime += Time.deltaTime;
            scanCountdown -= Time.deltaTime;
            if (scanCountdown <= 0f)
            {
                scanCountdown = 1f;
                Scan(game);
            }
        }
        TickPresentation(Time.deltaTime, sailing);
    }

    private void Scan(GameManager game)
    {
        if (sailingTime >= 2f) Request(Tip.Controls);
        if (sailingTime >= 10f) Request(Tip.Capture);
        if (sailingTime >= 22f) Request(Tip.Chart);
        if (game.CapturedIslands > 0) Request(Tip.Upgrade);
        if (killRewards != null && killRewards.KillCount > 0) Request(Tip.KillRewards);
        if (health != null && !health.IsDead && health.CurrentHealth < health.MaxHealth * .5f) Request(Tip.LowHealth);
        if (abilities != null && abilities.HeldAbility != ShipAbilityController.Ability.None) Request(Tip.Ability);
        if (boundary != null && boundary.State != ShipBoundaryZone.ZoneState.Safe) Request(Tip.Boundary);
        if (!WasSeen(Tip.Crate))
            foreach (var crate in FindObjectsByType<AbilityCrate>(FindObjectsSortMode.None))
                if (Near(crate.transform.position, 45f)) { Request(Tip.Crate); break; }
        if (!WasSeen(Tip.Combat) || !WasSeen(Tip.Rammer))
            foreach (var enemy in FindObjectsByType<EnemyShipController>(FindObjectsSortMode.None))
                if (enemy.isActiveAndEnabled && Near(enemy.transform.position, 90f))
                {
                    Request(Tip.Combat);
                    if (enemy.isRammer) Request(Tip.Rammer);
                }
        if (!WasSeen(Tip.Whirlpool))
            foreach (var whirlpool in FindObjectsByType<WhirlpoolController>(FindObjectsSortMode.None))
                if (whirlpool.isActiveAndEnabled && whirlpool.GetComponent<HazardController>() == null &&
                    Near(whirlpool.transform.position, whirlpool.radius + 30f)) { Request(Tip.Whirlpool); break; }
        if (!WasSeen(Tip.Tornado))
            foreach (var hazard in FindObjectsByType<HazardController>(FindObjectsSortMode.None))
                if (hazard.isActiveAndEnabled && Near(hazard.transform.position, hazard.attractionRadius + 35f))
                { Request(Tip.Tornado); break; }
        if (!WasSeen(Tip.RogueWave))
            foreach (var wave in FindObjectsByType<RogueWaveController>(FindObjectsSortMode.None))
                if (wave.isActiveAndEnabled && wave.IsActive) { Request(Tip.RogueWave); break; }
    }

    private bool Near(Vector3 position, float radius)
    {
        Vector3 difference = position - transform.position;
        difference.y = 0f;
        return difference.sqrMagnitude <= radius * radius;
    }

    public bool WasSeen(Tip tip) => (seen & (1 << (int)tip)) != 0;
    public void Request(Tip tip)
    {
        int index = (int)tip;
        if (index < 0 || index > LastTip || WasSeen(tip) || active == index) return;
        pending |= 1 << index;
    }

    private void TickPresentation(float deltaTime, bool sailing)
    {
        if (panel == null || message == null) return;
        if (!sailing) { panel.SetActive(false); return; }
        if (Time.time < slowDownUntil)
        {
            showingSlowDown = true;
            panel.SetActive(true);
            message.text = "Slow down to capture this island.";
            return;
        }
        if (showingSlowDown)
        {
            showingSlowDown = false;
            panel.SetActive(false);
        }
        if (noticeRemaining > 0f)
        {
            showingNotice = true;
            noticeRemaining -= Mathf.Max(0f, deltaTime);
            panel.SetActive(true);
            message.text = notice;
            return;
        }
        if (showingNotice) { showingNotice = false; panel.SetActive(false); }
        if (!showHints) { panel.SetActive(false); return; }
        deltaTime = Mathf.Max(0f, deltaTime);
        if (active >= 0)
        {
            panel.SetActive(true);
            message.text = TextFor((Tip)active);
            remaining -= deltaTime;
            if (remaining > 0f) return;
            seen |= 1 << active;
            if (rememberSeenHints) PlayerPrefs.SetInt(SeenPreferenceKey, seen);
            active = -1;
            gap = gapSeconds;
            panel.SetActive(false);
            return;
        }
        gap = Mathf.Max(0f, gap - deltaTime);
        if (gap > 0f) return;
        pending &= ~seen;
        for (int i = 0; i <= LastTip; i++)
        {
            if ((pending & (1 << i)) == 0) continue;
            pending &= ~(1 << i);
            active = i;
            remaining = Mathf.Max(2f, displaySeconds);
            message.text = TextFor((Tip)i);
            panel.SetActive(true);
            break;
        }
    }

    public void WarnSlowDown() => slowDownUntil = Time.time + 0.3f;
    public void ClearSlowDown() => slowDownUntil = 0f;
    public void ShowNotice(string text, float seconds = 5f)
    {
        notice = text;
        noticeRemaining = Mathf.Max(0f, seconds);
    }

    private string TextFor(Tip tip)
    {
        switch (tip)
        {
            case Tip.Controls: return SailingControls();
            case Tip.Capture: return "Slow down near shore to capture an island.\nCapture every island to win.";
            case Tip.Chart: return ChartControls() + "\nFind islands, crates and nearby enemies.";
            case Tip.Crate: return "Sail into a rainbow crate for a random ability.\nYou can hold only one at a time.";
            case Tip.Ability: return $"Use {AbilityButton()} to spend your ability.\nPause to read what it does.";
            case Tip.Combat: return CombatControls() + "\nAim ahead of moving ships.";
            case Tip.Rammer: return "Red sails mark a rammer.\nDodge its bow and fire as it passes.";
            case Tip.Upgrade: return "First roll: an upgrade for this run.\nSecond roll: how strong its bonuses are.";
            case Tip.LowHealth: return "Low hull health. Get clear of enemy fire.\nUse a repair ability if you have one.";
            case Tip.Whirlpool: return "Give whirlpools a wide berth.\nThe current can drag you in and roll your ship.";
            case Tip.Boundary: return "Turn back inside the edge of the chart.\nStay outside too long and your hull takes damage.";
            case Tip.KillRewards: return "Sinking enemies repairs your hull\nand raises your chance of rare island upgrades.";
            case Tip.Tornado: return "Steer clear of moving tornadoes.\nThe updraft can lift and throw your ship.";
            case Tip.RogueWave: return "Watch for a tall moving crest.\nRogue waves can shove your ship off course.";
            default: return string.Empty;
        }
    }

    private static bool HasMoza
    {
        get
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            return MOZA.MozaWheelInput.IsConnected;
#else
            return false;
#endif
        }
    }

    private static bool HasDevice(string layout)
    {
        foreach (var device in InputSystem.devices)
            if (device.layout == layout) return true;
        return false;
    }

    private static string SailingControls()
    {
        if (HasMoza)
            return "Use the wheel and pedals to sail.\nMOZA button 36: pause.";
        if (HasDevice(G29Layout))
            return "Use the wheel and pedals to sail.\n" +
                (HasQuestControllers ? "Right-hand A: pause." : "Esc: pause.");
        if (HasQuestControllers)
            return "Left stick: steer and set thrust.\nRight-hand A: pause.";
        if (ThrustmasterT16000M.T16000MInput.IsConnected)
            return "A / D: steer. W / S: forward / reverse.\nJoystick button 3: pause.";
        return "A / D: steer. W / S: forward / reverse.\nEsc: pause.";
    }

    private static string CombatControls()
    {
        if (ThrustmasterT16000M.T16000MInput.IsConnected)
            return HasMoza ? "Joystick: aim. Trigger: fire." : "Joystick hat: aim. Trigger: fire.";
        if (HasMoza) return "MOZA D-pad: aim. Button 1: fire.";
        if (HasQuestControllers) return "Right stick: aim. Right trigger: fire.";
        return "Arrow keys: aim. F: fire.";
    }

    private static string ChartControls()
    {
        if (DesktopMapView.HasHeadTracking) return "Look right to check the chart.";
        if (ThrustmasterT16000M.T16000MInput.IsConnected) return "Joystick button 4: look at the chart.";
        if (HasMoza) return "MOZA button 4: look at the chart.";
        return "Press M to look at the chart.";
    }

    private static bool HasQuestControllers
    {
        get
        {
            if (!DesktopMapView.HasHeadTracking) return false;
            foreach (var device in InputSystem.devices)
                if (InputSystem.IsFirstLayoutBasedOnSecond(device.layout, "OculusTouchController")) return true;
            return false;
        }
    }

    public string AbilityButton()
    {
        var action = abilities != null && abilities.useAbilityAction != null ? abilities.useAbilityAction.action : null;
        if (action == null) return "the ability control";
        string layout = ThrustmasterT16000M.T16000MInput.IsConnected ? ShipHardwareInputBridge.ThrustmasterLayout :
            HasMoza ? ShipHardwareInputBridge.MozaLayout :
            HasDevice(G29Layout) ? G29Layout :
            DesktopMapView.HasHeadTracking ? "XRController" :
            Gamepad.current != null ? "Gamepad" : "Keyboard";
        return BindingLabel(action, layout) ?? BindingLabel(action, "Keyboard") ?? "the ability control";
    }

    private static string BindingLabel(InputAction action, string layout)
    {
        for (int i = 0; i < action.bindings.Count; i++)
        {
            string path = action.bindings[i].effectivePath;
            if (string.IsNullOrEmpty(path) || InputControlPath.TryGetDeviceLayout(path) != layout) continue;
            switch (path)
            {
                case "<Keyboard>/e": return "E";
                case "<XRController>{LeftHand}/primaryButton": return "left-hand X";
                case "<Logitech G29 Racing Wheel>/westButton": return "G29 Square";
                case "<StormMozaWheel>/button3": return "MOZA button 3";
                case "<StormT16000M>/button2": return "joystick button 2";
            }
            var label = action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions);
            if (!string.IsNullOrWhiteSpace(label)) return label;
        }
        return null;
    }

    [ContextMenu("Reset Tutorial Hints")]
    public void ResetHints()
    {
        PlayerPrefs.DeleteKey(SeenPreferenceKey);
        showHints = true;
        seen = pending = 0;
        active = -1;
        sailingTime = scanCountdown = gap = 0f;
        if (panel != null) panel.SetActive(false);
    }

    public static void ReplayAll()
    {
        PlayerPrefs.DeleteKey(PreferenceKey);
        foreach (var hints in FindObjectsByType<GameplayHints>(FindObjectsInactive.Include, FindObjectsSortMode.None)) hints.ResetHints();
        PlayerPrefs.Save();
    }

    private void OnDisable() { if (panel != null) panel.SetActive(false); }
}
