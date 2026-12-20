using TMPro;
using UnityEngine;

public class AmmoHUD : MonoBehaviour
{
    [SerializeField] private WeaponEquip weaponEquip;
    [SerializeField] private TextMeshProUGUI magText;
    [SerializeField] private TextMeshProUGUI reserveText;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float fadeSpeed = 8f;

    [Header("Alert")]
    [SerializeField] private Color alertColor = new Color(0.8f, 0.1f, 0.1f);   // jammed / out / 0 reserve

    [Header("Reload Button Image")]
    [SerializeField] private CanvasGroup reloadButtonGroup;   // on the button Image, inside the main group

    [Header("Mag Pulse (out of ammo)")]
    [SerializeField] private float pulseScale = 1.4f;
    [SerializeField] private float pulseDuration = 0.25f;

    private int _lastMag = -1;
    private int _lastReserve = -1;
    private Color _magNormal;
    private Color _reserveNormal;
    private Vector3 _magBaseScale;
    private float _magPulse = -1f;   // elapsed time, -1 = not pulsing

    private void OnEnable() { foreach (GunShoot g in weaponEquip.Guns) g.DryFired += OnDryFired; }
    private void OnDisable() { foreach (GunShoot g in weaponEquip.Guns) g.DryFired -= OnDryFired; }

    private void Start()
    {
        canvasGroup.alpha = 0f;
        reloadButtonGroup.alpha = 0f;
        _magNormal = magText.color;
        _reserveNormal = reserveText.color;
        _magBaseScale = magText.rectTransform.localScale;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        GunShoot gunShoot = weaponEquip.Current;
        // Whole HUD: shown while equipped, hidden in menus
        float target = weaponEquip.IsEquipped && !MenuState.AnyOpen && !HUDState.Hidden ? 1f : 0f;
        canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, target, fadeSpeed * dt);

        int mag = gunShoot.RoundsInMag;
        int reserve = PlayerInventory.Instance.GetAmmo(gunShoot.AmmoType);
        bool jammed = gunShoot.IsJammed;

        if (mag != _lastMag) { magText.text = mag.ToString(); _lastMag = mag; }
        if (reserve != _lastReserve) { reserveText.text = reserve.ToString(); _lastReserve = reserve; }

        // Colors
        magText.color = jammed || IsOutOfAmmo(mag, reserve) ? alertColor : _magNormal;
        reserveText.color = reserve == 0 ? alertColor : _reserveNormal;

        // Reload button: jammed (reload clears it), or room in the mag and ammo to fill it
        bool showButton = !gunShoot.IsReloading &&
                          (jammed || (mag < gunShoot.MagazineSize && reserve > 0));
        reloadButtonGroup.alpha = Mathf.MoveTowards(reloadButtonGroup.alpha, showButton ? 1f : 0f, fadeSpeed * dt);

        // Mag pulse
        magText.rectTransform.localScale = _magBaseScale * TickPulse(ref _magPulse, dt);
    }

    private void OnDryFired()
    {
        GunShoot gunShoot = weaponEquip.Current;
        if (!gunShoot.IsJammed && IsOutOfAmmo(gunShoot.RoundsInMag, PlayerInventory.Instance.GetAmmo(gunShoot.AmmoType)))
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
}