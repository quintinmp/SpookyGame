using System.Collections;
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
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private RumblePulse fireRumble = new RumblePulse(0.25f, 0.6f, 0.1f);
    [SerializeField] private LayerMask shootMask = ~0;


    [Header("Aim")]
    [SerializeField] private float hipSpread = 0.05f;
    [SerializeField] private float aimSpread = 0.015f;
    [SerializeField] private AimDownSights aimDownSights;

    [Header("Ammo")]
    [SerializeField] private GunReload gunReload;
    [SerializeField] private int magazineSize = 15;
    [SerializeField] private int roundsInMag = 0;       // set above 0 to start loaded for testing
    [SerializeField] private float reloadDuration = 1.5f;
    [SerializeField] private AudioClip dryFireClip;
    [SerializeField] private AudioClip reloadClip;
    [SerializeField] private Renderer topRound;
    [SerializeField] private ReloadTimingBar reloadBar;
    [SerializeField] private float clearJamDuration = 1f;
    [SerializeField] private AudioClip clearJamClip;
    [SerializeField] private AudioClip[] jamClips;
    [SerializeField] private AudioSource voiceSource;

    [Header("Debug")]
    [SerializeField] private bool debugBloodDecals;
    [SerializeField] private GameObject debugBloodPrefab;

    public event System.Action DryFired;   // trigger pulled with nothing to fire (empty or jammed)
    public event System.Action Jammed;     // a reload just jammed the gun

    private Coroutine _recoilCurrent;
    private InputAction _shootAction;
    private InputAction _reloadAction;
    private bool _reloading;
    private float _recoil;

    private void Start()
    {
        _shootAction = playerInput.actions["Shoot"];
        _reloadAction = playerInput.actions["Reload"];
        UpdateTopRound();
    }

    private void Update()
    {
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;

        if (inputActive && weaponEquip.IsEquipped)
        {
            if (_reloadAction.WasPressedThisFrame())
                TryReload();
            else if (_shootAction.WasPressedThisFrame())
                TryShoot();
        }
    }

    private void Shoot()
    {
        if (_recoilCurrent != null) StopCoroutine(_recoilCurrent);
        _recoilCurrent = StartCoroutine(Recoil());
        gunSlide.Pull(roundsInMag == 0);
        gunEject.Eject();
        muzzleFlash.Play();
        if (Rumble.Instance != null) Rumble.Instance.Play(fireRumble);
        StartCoroutine(MuzzleLight());
        StartCoroutine(MuzzleSprite());
        if (audioSource != null)
        {
            float randomVolume = fireClipVolume + Random.Range(-.1f, .1f);
            audioSource.pitch = Random.Range(0.96f, 1.04f);
            audioSource.PlayOneShot(fireClip, randomVolume);
        }

        NoiseSystem.Emit(transform.position, gunshotNoiseRadius);

        Vector3 direction = playerCamera.transform.forward;
        float spread = Mathf.Lerp(hipSpread, aimSpread, aimDownSights.Blend);
        direction += new Vector3(
            Random.Range(-spread, spread),
            Random.Range(-spread, spread),
            0f
        );
        Ray ray = new Ray(playerCamera.transform.position, direction);
        if (Physics.Raycast(ray, out RaycastHit hit, range, shootMask, QueryTriggerInteraction.Ignore))
        {
            Debug.Log("Hit: " + hit.collider.gameObject.name);
            Vector3 position = hit.point + hit.normal * decalOffset;
            GameObject effectPrefab = hitEffectPrefab;

            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null)
            {
                if (damageable.HitEffectPrefab != null)
                    effectPrefab = damageable.HitEffectPrefab;

                if (hit.collider.TryGetComponent(out Hitbox hitbox))
                {
                    hitbox.TakeHit(damage, hit.point, direction.normalized);
                    if (hitbox.HitEffectOverride != null)
                        effectPrefab = hitbox.HitEffectOverride;
                }
                else
                {
                    damageable.TakeDamage(damage, hit.point, direction.normalized);
                }
            }
            else
            {
                Quaternion rotation = Quaternion.LookRotation(-hit.normal);
                rotation *= Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                GameObject decalPrefab = debugBloodDecals && debugBloodPrefab != null ? debugBloodPrefab : bulletHolePrefab;
                GameObject hole = Instantiate(decalPrefab, position, rotation);

                if (hit.collider.TryGetComponent(out Renderer hitRenderer)
                    && hole.TryGetComponent(out DecalProjector projector))
                    projector.renderingLayerMask = hitRenderer.renderingLayerMask;

                DecalSplitter.SplitAcrossSurfaces(hole, hit.collider, ~0);
                hole.transform.SetParent(hit.collider.transform, true);
            }

            Quaternion effectRotation = Quaternion.LookRotation(hit.normal);
            Instantiate(effectPrefab, position, effectRotation);
        }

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
        muzzleFlashSprite.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);
        Color c = muzzleFlashSprite.color;
        c.a = 1f;
        muzzleFlashSprite.color = c;
        muzzleFlashSprite.transform.localRotation = Quaternion.Euler(0f, 90f, Random.Range(0f, 360f));
        yield return new WaitForSeconds(spriteDuration);
        c.a = 0f;
        muzzleFlashSprite.color = c;
    }
    private void TryShoot()
    {
        if (_jammed)
        {
            PlayClip(dryFireClip);
            DryFired?.Invoke();
            return;
        }

        if (_reloading) return;

        if (roundsInMag <= 0)
        {
            PlayClip(dryFireClip);
            DryFired?.Invoke();
            return;
        }

        roundsInMag--;
        UpdateTopRound();
        Shoot();
    }

    private void TryReload()
    {
        if (_jammed)
        {
            StartCoroutine(ClearJam());
            return;
        }
        if (_reloading) return;
        if (roundsInMag >= magazineSize) return;
        if (PlayerInventory.Instance.PistolAmmo <= 0) return;

        StartCoroutine(Reload());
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

        int taken = PlayerInventory.Instance.TakePistolAmmo(magazineSize - roundsInMag);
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

    public void LoadRounds(int count)
    {
        roundsInMag = Mathf.Clamp(count, 0, magazineSize);
        UpdateTopRound();
    }

    private void PlayClip(AudioClip clip)
    {
        if (clip == null || audioSource == null) return;
        audioSource.pitch = 1f;   // Shoot() randomizes pitch, reset for these
        audioSource.PlayOneShot(clip);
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
        roundsInMag--;                       // the jammed round is lost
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
    public int RoundsInMag => roundsInMag;
    public int MagazineSize => magazineSize;
    public bool IsReloading => _reloading;
    private bool _jammed;
    public bool IsJammed => _jammed;
}