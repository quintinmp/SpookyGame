using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Gameplay HUD: D-pad cluster (up flashlight, left pistol, right shotgun, down heal later)
// plus the right panel (ammo + reload button, or the held throwable + throw button).
// The root group is the only place that decides whether the whole HUD shows.
public class GameplayHUD : MonoBehaviour
{
    [System.Serializable]
    private class Arm
    {
        public CanvasGroup icon;
        public TextMeshProUGUI count;
        public CanvasGroup key;   // keyboard key image, shown once this item is owned// optional, child of the icon so it fades with it
        [Range(0f, 1f)] public float inactiveAlpha = 0.3f;

        private int _lastCount = -1;

        public void SetCount(int value)
        {
            if (count == null || value == _lastCount) return;
            count.text = value.ToString();
            _lastCount = value;
        }

        public void Init()
        {
            if (icon != null) icon.alpha = 0f;
            if (key != null) key.alpha = 0f;
        }

        // Hidden if not owned, dimmed if owned but inactive, full if active
        public void Tick(bool owned, bool active, float step)
        {
            if (key != null) key.alpha = Mathf.MoveTowards(key.alpha, owned ? 1f : 0f, step);

            if (icon == null) return;
            float target = !owned ? 0f : active ? 1f : inactiveAlpha;
            icon.alpha = Mathf.MoveTowards(icon.alpha, target, step);
        }
    }

    [System.Serializable]
    private class PulseState
    {
        [Range(0f, 1f)] public float minHealth;   // applies at or above this health
        public float bpm;
        [Range(0f, 1f)] public float irregularity;
        public Color color;
    }

    [SerializeField] private WeaponEquip weaponEquip;
    [SerializeField] private FlashlightToggle flashlightToggle;
    [SerializeField] private CanvasGroup root;
    [SerializeField] private float fadeSpeed = 8f;

    [Header("D-Pad")]
    [SerializeField] private CanvasGroup dpadCross;                   // the cross art, hidden until anything is owned
    [SerializeField] private CanvasGroup keyboardKeys;                // the four key images, replaces the cross on keyboard
    [SerializeField] private Arm flashlightArm;                       // up
    [Tooltip("Slot order, same as WeaponEquip guns: 0 = pistol (left), 1 = shotgun (right)")]
    [SerializeField] private Arm[] gunArms = new Arm[2];
    [SerializeField] private Arm healArm;                             // down

    [Header("Health")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private ECGGraphic ecg;
    [Tooltip("Highest health first. The first state whose Min Health is met is used.")]
    [SerializeField]
    private PulseState[] pulseStates =
    {
        new PulseState { minHealth = 0.66f, bpm = 70f,  irregularity = 0f,   color = new Color(0.3f, 0.9f, 0.4f) },
        new PulseState { minHealth = 0.33f, bpm = 110f, irregularity = 0.1f, color = new Color(0.95f, 0.8f, 0.2f) },
        new PulseState { minHealth = 0f,    bpm = 150f, irregularity = 0.5f, color = new Color(0.9f, 0.15f, 0.15f) },
    };

    [Header("Heal Prompt")]
    [SerializeField] private CanvasGroup healPrompt;                  // parent of the text and the button image
    [Tooltip("Shows below this health, while carrying a heal")]
    [SerializeField, Range(0f, 1f)] private float healPromptHealth = 0.33f;
    [SerializeField] private float healPromptPulseTime = 1.2f;        // seconds per full pulse
    [SerializeField, Range(0f, 1f)] private float healPromptMinAlpha = 0.3f;

    [Header("Stamina")]
    [SerializeField] private PlayerStamina playerStamina;
    [SerializeField] private Image staminaFill;                       // Image Type: Filled, Horizontal
    [SerializeField] private Color staminaColor = Color.white;
    [SerializeField] private Color exhaustedColor = new Color(0.8f, 0.1f, 0.1f);

    [Header("Right Panel - Ammo")]
    [SerializeField] private CanvasGroup ammoGroup;
    [SerializeField] private TextMeshProUGUI magText;
    [SerializeField] private TextMeshProUGUI reserveText;
    [SerializeField] private CanvasGroup reloadButtonGroup;           // inside ammoGroup
    [SerializeField] private Color alertColor = new Color(0.8f, 0.1f, 0.1f);   // jammed / out / 0 reserve
    [SerializeField] private float pulseScale = 1.4f;
    [SerializeField] private float pulseDuration = 0.25f;

    [Header("Right Panel - Throwable")]
    [SerializeField] private CanvasGroup throwableGroup;
    [SerializeField] private Image throwableIcon;                     // sprite set from the held throwable
    [SerializeField] private CanvasGroup throwButtonGroup;            // inside throwableGroup

    [Header("After a scene loads")]
    [SerializeField] private float appearDelay = 1f;       // once the black is fully gone
    [SerializeField] private float appearDuration = 1.5f;

    private int _lastMag = -1;
    private int _lastReserve = -1;
    private Color _magNormal;
    private Color _reserveNormal;
    private Vector3 _magBaseScale;
    private float _magPulse = -1f;   // elapsed time, -1 = not pulsing
    private ThrowablePickup _lastHeld;
    private int _pulseIndex = -1;   // -2 = dead
    private float _lastHealth = -1f;
    private float _appearTimer;
    private bool _slowAppear;
    private float _healPromptFade;    // overall show/hide, the pulse is applied on top
    private float _healPromptPhase;   // 0..1 through the current pulse

    private void OnEnable() { foreach (GunShoot g in weaponEquip.Guns) g.DryFired += OnDryFired; }
    private void OnDisable() { foreach (GunShoot g in weaponEquip.Guns) g.DryFired -= OnDryFired; }

    private void Start()
    {
        root.alpha = 0f;
        flashlightArm.Init();
        foreach (Arm arm in gunArms) arm.Init();
        healArm.Init();
        dpadCross.alpha = 0f;
        keyboardKeys.alpha = 0f;

        ammoGroup.alpha = 0f;
        reloadButtonGroup.alpha = 0f;
        throwableGroup.alpha = 0f;
        throwButtonGroup.alpha = 0f;
        healPrompt.alpha = 0f;

        _magNormal = magText.color;
        _reserveNormal = reserveText.color;
        _magBaseScale = magText.rectTransform.localScale;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;   // still fades while paused
        float step = fadeSpeed * dt;

        BootstrapLoader loader = BootstrapLoader.Instance;
        bool sceneLoading = loader != null
            && (loader.IsInMainMenu || (loader.IsLoading && !ScreenFade.Instance.IsClear));

        if (sceneLoading)
        {
            _appearTimer = appearDelay;
            _slowAppear = true;
        }
        else if (_appearTimer > 0f) _appearTimer -= dt;

        bool showHUD = !sceneLoading && _appearTimer <= 0f && !MenuState.AnyOpen && !HUDState.Hidden;
        float rootStep = showHUD && _slowAppear ? dt / Mathf.Max(appearDuration, 0.01f) : step;
        root.alpha = Mathf.MoveTowards(root.alpha, showHUD ? 1f : 0f, rootStep);
        if (root.alpha >= 1f) _slowAppear = false;

        ThrowablePickup held = ThrowableHolder.Instance != null ? ThrowableHolder.Instance.Held : null;
        bool holding = held != null;
        bool gunOut = weaponEquip.IsEquipped && !holding;

        TickDPad(gunOut, step);
        TickStamina();
        TickHealth();
        TickHealPrompt(dt, step);
        TickAmmo(gunOut, dt, step);
        TickThrowable(held, step);
    }

    // ---------- D-pad ----------

    private void TickDPad(bool gunOut, float step)
    {
        PlayerInventory inv = PlayerInventory.Instance;

        flashlightArm.Tick(inv.HasFlashlight, flashlightToggle.IsOn, step);

        // Guns: count is the total for that gun (loaded + reserve)
        for (int i = 0; i < gunArms.Length; i++)
        {
            GunShoot gun = weaponEquip.Guns[i];
            gunArms[i].SetCount(gun.RoundsInMag + inv.GetAmmo(gun.AmmoType));
            gunArms[i].Tick(inv.HasWeapon(i), gunOut && weaponEquip.CurrentSlot == i, step);
        }

        // Heal: shown at full while carrying any, hidden at 0
        int heals = inv.Heals;
        healArm.SetCount(heals);
        healArm.Tick(heals > 0, true, step);

        // Cross: shown while anything on the D-pad is owned
        bool anyOwned = inv.HasFlashlight || heals > 0;
        for (int i = 0; i < gunArms.Length; i++) anyOwned |= inv.HasWeapon(i);
        InputDeviceWatcher watcher = InputDeviceWatcher.Instance;
        bool onGamepad = watcher != null && watcher.Current == GlyphDevice.Xbox;
        dpadCross.alpha = Mathf.MoveTowards(dpadCross.alpha, anyOwned && onGamepad ? 1f : 0f, step);
        keyboardKeys.alpha = Mathf.MoveTowards(keyboardKeys.alpha, anyOwned && !onGamepad ? 1f : 0f, step);
    }

    // ---------- Health ----------

    private void TickHealth()
    {
        // Spike on damage only (heals and the first frame don't)
        float health = playerHealth.HealthPercent;
        if (_lastHealth >= 0f && health < _lastHealth) ecg.Spike();
        _lastHealth = health;

        int index = playerHealth.IsDead ? -2 : PickPulseState(health);
        if (index == _pulseIndex) return;
        _pulseIndex = index;

        ecg.Flatline = index == -2;
        if (index < 0) return;   // dead: keep the last color, line goes flat

        PulseState state = pulseStates[index];
        ecg.BeatsPerMinute = state.bpm;
        ecg.Irregularity = state.irregularity;
        ecg.color = state.color;
    }

    private int PickPulseState(float health)
    {
        for (int i = 0; i < pulseStates.Length; i++)
            if (health >= pulseStates[i].minHealth) return i;
        return pulseStates.Length - 1;
    }

    // ---------- Heal prompt ----------

    private void TickHealPrompt(float dt, float step)
    {
        bool show = !playerHealth.IsDead
            && playerHealth.HealthPercent < healPromptHealth
            && PlayerInventory.Instance.Heals > 0;

        // Start each appearance at the bright end of the pulse
        if (show && _healPromptFade <= 0f) _healPromptPhase = 0f;

        _healPromptFade = Mathf.MoveTowards(_healPromptFade, show ? 1f : 0f, step);
        _healPromptPhase = Mathf.Repeat(_healPromptPhase + dt / Mathf.Max(healPromptPulseTime, 0.01f), 1f);

        float wave = 0.5f + 0.5f * Mathf.Cos(_healPromptPhase * Mathf.PI * 2f);
        healPrompt.alpha = _healPromptFade * Mathf.Lerp(healPromptMinAlpha, 1f, wave);
    }

    // ---------- Stamina ----------

    private void TickStamina()
    {
        staminaFill.fillAmount = playerStamina.Stamina01;
        staminaFill.color = playerStamina.IsExhausted ? exhaustedColor : staminaColor;
    }

    // ---------- Ammo ----------

    private void TickAmmo(bool gunOut, float dt, float step)
    {
        ammoGroup.alpha = Mathf.MoveTowards(ammoGroup.alpha, gunOut ? 1f : 0f, step);

        GunShoot gun = weaponEquip.Current;
        int mag = gun.RoundsInMag;
        int reserve = PlayerInventory.Instance.GetAmmo(gun.AmmoType);
        bool jammed = gun.IsJammed;

        if (mag != _lastMag) { magText.text = mag.ToString(); _lastMag = mag; }
        if (reserve != _lastReserve) { reserveText.text = reserve.ToString(); _lastReserve = reserve; }

        magText.color = jammed || IsOutOfAmmo(mag, reserve) ? alertColor : _magNormal;
        reserveText.color = reserve == 0 ? alertColor : _reserveNormal;

        // Reload button: jammed (reload clears it), or room in the mag and ammo to fill it
        bool showButton = !gun.IsReloading && (jammed || (mag < gun.MagazineSize && reserve > 0));
        reloadButtonGroup.alpha = Mathf.MoveTowards(reloadButtonGroup.alpha, showButton ? 1f : 0f, step);

        magText.rectTransform.localScale = _magBaseScale * TickPulse(ref _magPulse, dt);
    }

    private void OnDryFired()
    {
        GunShoot gun = weaponEquip.Current;
        if (!gun.IsJammed && IsOutOfAmmo(gun.RoundsInMag, PlayerInventory.Instance.GetAmmo(gun.AmmoType)))
            _magPulse = 0f;
    }

    private static bool IsOutOfAmmo(int mag, int reserve) => mag == 0 && reserve == 0;

    // Quick scale bump up and back down; returns the current multiplier
    private float TickPulse(ref float elapsed, float dt)
    {
        if (elapsed < 0f) return 1f;

        elapsed += dt;
        if (elapsed >= pulseDuration)
        {
            elapsed = -1f;
            return 1f;
        }

        return 1f + (pulseScale - 1f) * Mathf.Sin(elapsed / pulseDuration * Mathf.PI);
    }

    // ---------- Throwable ----------

    private void TickThrowable(ThrowablePickup held, float step)
    {
        // Swap the icon only while holding, so it stays during the fade-out after a throw
        if (held != null && held != _lastHeld)
        {
            throwableIcon.sprite = held.HudIcon;
            _lastHeld = held;
        }

        float target = held != null ? 1f : 0f;
        throwableGroup.alpha = Mathf.MoveTowards(throwableGroup.alpha, target, step);
        throwButtonGroup.alpha = Mathf.MoveTowards(throwButtonGroup.alpha, target, step);
    }
}