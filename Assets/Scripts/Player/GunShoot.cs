using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public class GunShoot : MonoBehaviour
{
    [SerializeField] private Transform recoilPivot;
    [SerializeField] private float recoilAngle = 10f;
    [SerializeField] private float recoilDuration = 0.05f;
    [SerializeField] private float returnDuration = 0.1f;
    [SerializeField] private GunSlide gunSlide;
    [SerializeField] private GunEject gunEject;
    [SerializeField] private ParticleSystem muzzleFlash;
    [SerializeField] private Light muzzleLight;
    [SerializeField] private float muzzleLightDuration = 0.05f;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip fireClip;
    [SerializeField] private float fireClipVolume = 1f;
    [SerializeField] private SpriteRenderer muzzleFlashSprite;
    [SerializeField] private float spriteDuration = 0.05f;
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float range = 50f;
    [SerializeField] private GameObject bulletHolePrefab;
    [SerializeField] private float decalOffset = 0.01f;
    [SerializeField] private GameObject hitEffectPrefab;
    [SerializeField] private WeaponEquip weaponEquip;
    [SerializeField] private float gunshotNoiseRadius = 25f;
    [SerializeField] private int damage = 20;
    [SerializeField] private int pellets = 1;   // pistol 1, shotgun ~8
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private RumblePulse fireRumble = new RumblePulse(0.25f, 0.6f, 0.1f);
    [SerializeField] private LayerMask shootMask = ~0;
    [SerializeField] private AudioClip equipClip;
    [SerializeField] private float equipClipVolume = 1f;
    [SerializeField] private float impactPush = 40f;   // how hard a hit swings hanging things (per pellet)

    [Header("Aim")]
    [SerializeField] private float hipSpread = 0.05f;
    [SerializeField] private float aimSpread = 0.015f;
    [SerializeField] private AimDownSights aimDownSights;

    [Header("Ammo")]
    [SerializeField] private GunReload gunReload;
    [SerializeField] private AmmoType ammoType = AmmoType.Pistol;
    [SerializeField] private int magazineSize = 15;
    [SerializeField] private int roundsInMag = 0;       // set above 0 to start loaded for testing
    [SerializeField] private float reloadDuration = 1.5f;
    [SerializeField] private AudioClip dryFireClip;
    [SerializeField] private AudioClip reloadClip;
    [SerializeField] private Renderer topRound;
    [SerializeField] private ReloadTimingBar reloadBar;
    [SerializeField] private float clearJamDuration = 1f;
    [SerializeField] private bool loadPerRound;              // shotgun: one bar per shell
    [SerializeField] private float roundBarDuration = 0.6f;  // bar sweep time per shell
    [SerializeField] private AudioClip clearJamClip;
    [SerializeField] private AudioClip[] jamClips;
    [SerializeField] private float clearJamVolume = 1f;
    [SerializeField] private AudioSource voiceSource;

    [Header("Action")]
    [SerializeField] private float fireCooldown = 0f;   // min time between shots
    [SerializeField] private AudioClip pumpClip;        // set = pump action (racks after shots and reloads)
    [SerializeField] private float pumpClipVolume = 1f;
    [SerializeField] private float pumpDelay = 0.25f;   // time after the shot before the pump racks
    [SerializeField] private int headBurstPellets = 0;   // 0 = never bursts heads; shotgun 2-3
    [SerializeField] private float autoFireRate = 10f;   // shots per second with the AutoFire dev cheat

    [Header("Suppressor")]
    [SerializeField] private GameObject suppressorObject;      // preplaced on the gun; empty = can't be suppressed
    [SerializeField] private AudioClip suppressedFireClip;
    [SerializeField] private float suppressedFireVolume = 1f;
    [SerializeField] private float suppressedNoiseRadius = 2f;
    [SerializeField] private Transform suppressorTip;            // empty at the end of the suppressor
    [SerializeField] private float suppressedSpriteScale = 0.4f; // multiplies the normal sprite size
    [SerializeField] private int suppressorUses = 5;
    [SerializeField] private AudioClip suppressorBreakClip;   // optional
    [SerializeField] private GameObject suppressorBreakEffect;
    [SerializeField] private Key suppressorTestKey = Key.Y;    // TEMP: testing only


    [Header("Debug")]
    [SerializeField] private bool debugBloodDecals;
    [SerializeField] private GameObject debugBloodPrefab;
    [SerializeField] private bool debugHits;

    public event System.Action DryFired;   // trigger pulled with nothing to fire (empty or jammed)
    public event System.Action Jammed;     // a reload just jammed the gun
    public AudioClip EquipClip => equipClip;
    public float EquipClipVolume => equipClipVolume;
    public AmmoType AmmoType => ammoType;

    private bool _galleryMode;
    public bool IsEquipped => weaponEquip.IsEquipped;
    private bool AutoFire => DevCheats.IsOn(DevCheat.AutoFire);
    public bool FiringLocked { get; set; }   // set by things like the gallery; blocks shoot and reload
    private Coroutine _recoilCurrent;
    private InputAction _shootAction;
    private InputAction _reloadAction;
    private bool _reloading;
    private float _recoil;
    private Vector3 _spriteBaseScale;
    private Quaternion _spriteBaseRot;
    private bool _cancelReload;
    private float _nextFireTime;
    private readonly Dictionary<Hitbox, int> _headHits = new Dictionary<Hitbox, int>();
    private bool _suppressed;
    private Vector3 _spriteBasePos;
    private Vector3 _flashBasePos;
    private int _suppressorUsesLeft;
    public bool IsSuppressed => _suppressed;
    public int SuppressorShotsLeft => _suppressorUsesLeft;
    public static GunShoot Suppressible { get; private set; }   // the gun that can take a suppressor (pistol)

    private void Awake()
    {
        _spriteBasePos = muzzleFlashSprite.transform.localPosition;
        _flashBasePos = muzzleFlash.transform.localPosition;
        SetSuppressed(false);
        if (suppressorObject != null) Suppressible = this;
    }

    private void Start()
    {
        _shootAction = playerInput.actions["Shoot"];
        _reloadAction = playerInput.actions["Reload"];
        _spriteBaseScale = muzzleFlashSprite.transform.localScale;
        _spriteBaseRot = muzzleFlashSprite.transform.localRotation;
        UpdateTopRound();

    }

    private void Update()
    {
        FillIfNoReload();
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;

        if (inputActive && weaponEquip.IsEquipped && !FiringLocked && !PlayerShove.IsShoving)
        {
            // TEMP: test toggle, remove once the suppressor is a pickup
            if (Keyboard.current != null && Keyboard.current[suppressorTestKey].wasPressedThisFrame)
                SetSuppressed(!_suppressed);
            if (_reloadAction.WasPressedThisFrame())
            {
                if (!_galleryMode) TryReload();
            }
            else if (_shootAction.WasPressedThisFrame())
                TryShoot(false);
            else if (AutoFire && _shootAction.IsPressed())
                TryShoot(true);
        }
    }

    private void Shoot()
    {
        if (_recoilCurrent != null) StopCoroutine(_recoilCurrent);
        _recoilCurrent = StartCoroutine(Recoil());
        if (pumpClip != null) StartCoroutine(PumpAfterShot());
        else
        {
            gunSlide.Pull(!_galleryMode && roundsInMag == 0);
            gunEject.Eject();
        }
        _nextFireTime = Time.time + (AutoFire ? 1f / Mathf.Max(autoFireRate, 0.01f) : fireCooldown);
        muzzleFlash.Play();
        if (Rumble.Instance != null) Rumble.Instance.Play(fireRumble);
        StartCoroutine(MuzzleLight());
        StartCoroutine(MuzzleSprite());
        if (audioSource != null)
        {
            AudioClip clip = _suppressed ? suppressedFireClip : fireClip;
            float volume = _suppressed ? suppressedFireVolume : fireClipVolume;
            audioSource.pitch = Random.Range(0.96f, 1.04f);
            if (clip != null) audioSource.PlayOneShot(clip, volume + Random.Range(-.1f, .1f));
        }

        if (!_galleryMode && !DevCheats.IsOn(DevCheat.Invisible))
            NoiseSystem.Emit(transform.position, _suppressed ? suppressedNoiseRadius : gunshotNoiseRadius);

        if (_suppressed && !_galleryMode)
        {
            _suppressorUsesLeft--;
            if (_suppressorUsesLeft <= 0) StartCoroutine(BreakSuppressor());
        }

        float spread = Mathf.Lerp(hipSpread, aimSpread, aimDownSights.Blend);
        _headHits.Clear();
        for (int i = 0; i < pellets; i++)
            FirePellet(spread);

        if (headBurstPellets > 0)
        {
            foreach (var pair in _headHits)
                if (pair.Value >= headBurstPellets && pair.Key.IsDead)
                    pair.Key.HeadBurst(playerCamera.transform.forward);
        }

    }

    private IEnumerator PumpAfterShot()
    {
        bool empty = !_galleryMode && roundsInMag == 0;
        yield return new WaitForSeconds(pumpDelay);
        PlayClip(pumpClip, pumpClipVolume);
        gunSlide.Pull(empty);
        gunEject.Eject();
    }
    private void FirePellet(float spread)
    {
        Transform cam = playerCamera.transform;
        Vector2 offset = Random.insideUnitCircle * spread;
        Vector3 direction = (cam.forward + cam.right * offset.x + cam.up * offset.y).normalized;

        Vector3 origin = cam.position;
        float remaining = range;
        RaycastHit hit;

        while (true)
        {
            if (!Physics.Raycast(origin, direction, out hit, remaining, shootMask, QueryTriggerInteraction.Ignore))
                return;

            if (debugHits)
                Debug.Log($"[GunShoot] Hit '{GetPath(hit.collider.transform)}' at {hit.distance:0.00}m, layer {LayerMask.LayerToName(hit.collider.gameObject.layer)}", hit.collider);

            HangingSway sway = hit.collider.GetComponentInParent<HangingSway>();
            if (sway != null) sway.Push(direction, impactPush);

            Breakable breakable = hit.collider.GetComponentInParent<Breakable>();
            if (breakable == null) break;   // normal hit, handled below

            breakable.Break();
            if (breakable.StopsBullets) return;

            // carry on from just past the hit
            origin = hit.point + direction * 0.01f;
            remaining -= hit.distance + 0.01f;
        }

        Vector3 position = hit.point + hit.normal * decalOffset;
        GameObject effectPrefab = hitEffectPrefab;

        IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
        if (damageable != null)
        {
            if (damageable.HitEffectPrefab != null)
                effectPrefab = damageable.HitEffectPrefab;

            if (hit.collider.TryGetComponent(out Hitbox hitbox))
            {
                if (headBurstPellets > 0 && hitbox.IsHead)
                    _headHits[hitbox] = _headHits.TryGetValue(hitbox, out int count) ? count + 1 : 1;

                hitbox.TakeHit(damage, hit.point, direction);
                if (hitbox.HitEffectOverride != null)
                    effectPrefab = hitbox.HitEffectOverride;
            }
            else
            {
                damageable.TakeDamage(damage, hit.point, direction);
            }
        }
        else
        {
            Quaternion rotation = Quaternion.LookRotation(-hit.normal);
            rotation *= Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            GameObject decalPrefab = debugBloodDecals && debugBloodPrefab != null ? debugBloodPrefab : bulletHolePrefab;
            GameObject hole = DecalPool.Spawn(decalPrefab, position, rotation);

            if (hit.collider.TryGetComponent(out Renderer hitRenderer)
                && hole.TryGetComponent(out DecalProjector projector))
                projector.renderingLayerMask = hitRenderer.renderingLayerMask;

            DecalSplitter.SplitAcrossSurfaces(hole, hit.collider, ~0);
            hole.transform.SetParent(hit.collider.transform, true);
        }

        Instantiate(effectPrefab, position, Quaternion.LookRotation(hit.normal));
    }

    private IEnumerator Recoil()
    {
        // kick (starts from wherever it is, so rapid shots stack smoothly)
        float start = _recoil;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / recoilDuration;
            _recoil = Mathf.Lerp(start, recoilAngle, t);
            ApplyRecoil();
            yield return null;
        }

        // return
        t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / returnDuration;
            _recoil = Mathf.Lerp(recoilAngle, 0f, t);
            ApplyRecoil();
            yield return null;
        }

        _recoil = 0f;
        ApplyRecoil();
    }

    private void ApplyRecoil()
    {
        recoilPivot.localRotation = Quaternion.Euler(-_recoil, 0f, 0f);   // negative X = muzzle up
    }

    private IEnumerator MuzzleLight()
    {
        muzzleLight.enabled = true;
        yield return new WaitForSeconds(muzzleLightDuration);
        muzzleLight.enabled = false;
    }

    private IEnumerator MuzzleSprite()
    {
        Transform t = muzzleFlashSprite.transform;
        t.localScale = _suppressed ? _spriteBaseScale * suppressedSpriteScale : _spriteBaseScale;
        t.localRotation = _spriteBaseRot * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        Color c = muzzleFlashSprite.color;
        c.a = 1f;
        muzzleFlashSprite.color = c;
        yield return new WaitForSeconds(spriteDuration);
        c.a = 0f;
        muzzleFlashSprite.color = c;
    }
    private void TryShoot(bool held)
    {
        if (_galleryMode)
        {
            if (Time.time < _nextFireTime) return;
            Shoot();
            return;
        }

        if (_jammed)
        {
            if (held) return;
            PlayClip(dryFireClip);
            DryFired?.Invoke();
            return;
        }

        if (_reloading) { if (!held) _cancelReload = true; return; }
        if (Time.time < _nextFireTime) return;

        if (roundsInMag <= 0)
        {
            if (held) return;
            PlayClip(dryFireClip);
            DryFired?.Invoke();
            return;
        }

        if (!DevCheats.IsOn(DevCheat.NoReload)) roundsInMag--;
        UpdateTopRound();
        Shoot();
    }

    private void TryReload()
    {
        if (Time.time < _nextFireTime) return;
        if (_jammed)
        {
            StartCoroutine(ClearJam());
            return;
        }
        if (_reloading) return;
        if (roundsInMag >= magazineSize) return;
        if (ReserveAmmo() <= 0) return;

        StartCoroutine(loadPerRound ? ReloadPerRound() : Reload());
    }

    private IEnumerator Reload()
    {
        _reloading = true;
        PlayClip(reloadClip);

        yield return gunReload.PlayOut();

        bool hit = false;
        yield return reloadBar.Run(_reloadAction, result => hit = result);

        if (!hit) PlayVoice(jamClips);

        yield return gunReload.PlayIn();

        int taken = TakeReserve(magazineSize - roundsInMag);
        roundsInMag += taken;
        if (hit)
        {
            UpdateTopRound();
            if (taken > 0) gunSlide.Release();
        }
        else
        {
            _jammed = true;
            Jammed?.Invoke();
            UpdateTopRound();
            gunSlide.Jam();
            gunReload.SetJamVisual(true);
        }

        _reloading = false;
    }

    private IEnumerator ReloadPerRound()
    {
        int loaded = 0;
        _reloading = true;
        _cancelReload = false;

        yield return gunReload.Raise();

        bool jammed = false;
        while (roundsInMag < magazineSize && ReserveAmmo() > 0)
        {
            PlayClip(reloadClip);

            bool hit = false;
            yield return reloadBar.Run(_reloadAction, r => hit = r, roundBarDuration, () => _cancelReload);
            if (_cancelReload) break;

            // the shell goes in either way; a miss jams on it
            roundsInMag += TakeReserve(1);
            UpdateTopRound();
            loaded++;

            if (!hit)
            {
                PlayVoice(jamClips);
                jammed = true;
                break;
            }
        }

        yield return gunReload.Lower();

        if (jammed)
        {
            _jammed = true;
            Jammed?.Invoke();
            gunSlide.Jam();
            gunReload.SetJamVisual(true);
        }
        else if (loaded > 0)
        {
            if (gunSlide.IsLocked) gunSlide.Release();   // was empty: pump goes forward
            else gunSlide.Pull();                        // already had shells: full rack
            PlayClip(pumpClip);
        }

        _reloading = false;
    }

    public void LoadRounds(int count)
    {
        roundsInMag = Mathf.Clamp(count, 0, magazineSize);
        UpdateTopRound();
    }

    private void PlayClip(AudioClip clip, float volume = 1f)
    {
        if (clip == null || audioSource == null) return;
        audioSource.pitch = 1f;   // Shoot() randomizes pitch, reset for these
        audioSource.PlayOneShot(clip, volume);
    }

    private void PlayVoice(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0 || voiceSource == null) return;
        voiceSource.PlayOneShot(clips[Random.Range(0, clips.Length)]);
    }
    private IEnumerator ClearJam()
    {
        _reloading = true;
        PlayClip(clearJamClip);

        yield return new WaitForSeconds(clearJamDuration);

        gunReload.SetJamVisual(false);
        if (!DevCheats.IsOn(DevCheat.NoReload)) roundsInMag--;                     // the jammed round is lost
        gunSlide.Pull(roundsInMag == 0);     // rack; locks back if that was the last round
        gunEject.Eject();
        UpdateTopRound();

        _jammed = false;
        _reloading = false;
    }
    private void UpdateTopRound()
    {
        if (topRound != null) topRound.enabled = roundsInMag > 0;
    }
    public void BeginGallery()
    {
        _galleryMode = true;
        if (gunSlide.IsLocked) gunSlide.Release();   // empty mag going in: slide forward for the game
    }

    public void EndGallery()
    {
        _galleryMode = false;
        if (roundsInMag == 0) gunSlide.Pull(true);   // real mag was empty: lock back again
    }

    private static string GetPath(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    // Reserve ammo, or endless with the dev cheat on
    private int ReserveAmmo() =>
        DevCheats.IsOn(DevCheat.InfiniteAmmo) ? magazineSize : PlayerInventory.Instance.GetAmmo(ammoType);

    private int TakeReserve(int count) =>
        DevCheats.IsOn(DevCheat.InfiniteAmmo) ? count : PlayerInventory.Instance.TakeAmmo(ammoType, count);

    // No reload cheat: an empty gun gets filled once, then never drains
    private void FillIfNoReload()
    {
        if (!DevCheats.IsOn(DevCheat.NoReload)) return;
        if (roundsInMag > 0 || _galleryMode || _reloading || _jammed) return;

        LoadRounds(magazineSize);
        if (gunSlide.IsLocked) gunSlide.Release();
    }
    public void SetSuppressed(bool on)
    {
        if (suppressorObject == null) return;
        _suppressed = on;
        _suppressorUsesLeft = on ? suppressorUses : 0;
        suppressorObject.SetActive(on);

        if (on && suppressorTip != null)
        {
            muzzleFlash.transform.position = suppressorTip.position;
            muzzleFlashSprite.transform.position = suppressorTip.position;
        }
        else
        {
            muzzleFlash.transform.localPosition = _flashBasePos;
            muzzleFlashSprite.transform.localPosition = _spriteBasePos;
        }
    }

    private IEnumerator BreakSuppressor()
    {
        yield return new WaitForSeconds(spriteDuration);   // let the last flash finish at the tip
        PlayClip(suppressorBreakClip);

        if (suppressorBreakEffect != null)
            Instantiate(suppressorBreakEffect, suppressorObject.transform.position, suppressorObject.transform.rotation);

        SetSuppressed(false);
    }

    public void RestoreSuppressor(int shots)
    {
        SetSuppressed(shots > 0);
        if (_suppressed) _suppressorUsesLeft = shots;
    }

    public int RoundsInMag => roundsInMag;
    public int MagazineSize => magazineSize;
    public bool IsReloading => _reloading;
    private bool _jammed;
    public bool IsJammed => _jammed;
}