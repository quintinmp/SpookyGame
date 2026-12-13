using UnityEngine;
using UnityEngine.InputSystem;

public class ThrowableHolder : MonoBehaviour
{
    public static ThrowableHolder Instance { get; private set; }

    [Header("References")]
    [SerializeField] private Transform holdAnchor;
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private WeaponEquip weaponEquip;
    [SerializeField] private GunShoot gunShoot;
    private Collider[] _playerColliders;
    [SerializeField] private RumblePulse throwRumble = new RumblePulse(0.1f, 0.25f, 0.08f);

    [Header("Feel")]
    [SerializeField] private float raiseSpeed = 10f;
    [SerializeField] private float raiseStartDrop = 0.3f;
    [SerializeField] private float dropForwardDistance = 0.6f;

    [Header("Input")]
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private CharacterController characterController;

    [Header("Throw")]
    [SerializeField] private float tossForce = 5f;          // Shoot without aiming
    [SerializeField] private float throwForce = 14f;        // fully wound up
    [SerializeField] private float windupTime = 0.4f;
    [SerializeField] private float arcLift = 0.15f;         // aims slightly above crosshair
    [SerializeField] private float spin = 8f;
    [SerializeField] private Vector3 windupOffset = new Vector3(0.05f, 0.1f, -0.15f);
    [SerializeField] private float playerIgnoreTime = 0.3f;
    [SerializeField] private LayerMask throwBlockLayers = ~0;

    [Header("Audio")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip pickupClip;
    [SerializeField] private AudioClip throwClip;
    [SerializeField, Range(0f, 1f)] private float pickupVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float throwVolume = 1f;


    private InputAction _shootAction;
    private InputAction _aimAction;
    private float _windup;

    private ThrowablePickup _held;

    public bool IsHolding => _held != null;
    public ThrowablePickup Held => _held;

    private void Awake()
    {
        Instance = this;
        _playerColliders = GetComponentsInChildren<Collider>(true);
    }

    private void Start()
    {
        _shootAction = playerInput.actions["Shoot"];
        _aimAction = playerInput.actions["Aim"];
    }

    public void PickUp(ThrowablePickup item)
    {
        if (gunShoot != null && gunShoot.IsReloading) return;

        if (_held != null) Drop();                       // swap
        if (weaponEquip.IsEquipped) weaponEquip.Unequip();

        _held = item;
        item.SetHeld(true);
        item.transform.SetParent(holdAnchor, false);
        item.transform.localPosition = item.HoldOffset + Vector3.down * raiseStartDrop;
        item.transform.localRotation = Quaternion.Euler(item.HoldRotation);
        PlaySfx(pickupClip, pickupVolume);
    }

    public void Drop()
    {
        if (_held == null) return;

        ThrowablePickup item = Release();
        item.transform.position = cameraRoot.position + cameraRoot.forward * dropForwardDistance
                                  + Vector3.down * 0.3f;
    }

    // Detaches the held item and hands it back to physics. Throw will use this too.
    public ThrowablePickup Release()
    {
        ThrowablePickup item = _held;
        _held = null;

        item.transform.SetParent(null, true);
        item.SetHeld(false);
        return item;
    }

    private void Update()
    {
        if (_held == null)
        {
            _windup = 0f;
            return;
        }

        bool inputActive = playerInput.enabled && playerInput.inputIsActive;
        bool aiming = inputActive && _aimAction.IsPressed();

        _windup = Mathf.MoveTowards(_windup, aiming ? 1f : 0f, Time.deltaTime / windupTime);

        // Raise into view, pull back while winding up
        Vector3 targetPos = _held.HoldOffset + windupOffset * Mathf.SmoothStep(0f, 1f, _windup);
        float t = 1f - Mathf.Exp(-raiseSpeed * Time.deltaTime);
        _held.transform.localPosition = Vector3.Lerp(_held.transform.localPosition, targetPos, t);

        if (inputActive && _shootAction.WasPressedThisFrame())
            Throw();
    }

    private void Throw()
    {
        float force = Mathf.Lerp(tossForce, throwForce, _windup);
        Vector3 dir = (cameraRoot.forward + Vector3.up * arcLift).normalized;
        Vector3 spawn = _held.transform.position;

        // If the hand is poking through a wall, release on this side of it
        Vector3 toHand = spawn - cameraRoot.position;
        if (Physics.Raycast(cameraRoot.position, toHand.normalized, out RaycastHit hit, toHand.magnitude,
                            throwBlockLayers, QueryTriggerInteraction.Ignore))
        {
            spawn = hit.point - toHand.normalized * 0.1f;
        }

        ThrowablePickup item = Release();
        item.transform.position = spawn;
        item.IgnoreCollisionFor(_playerColliders, playerIgnoreTime);
        item.Launch(dir * force + characterController.velocity, Random.insideUnitSphere * spin);

        PlaySfx(throwClip, throwVolume);

        if (Rumble.Instance != null)
        {
            float k = Mathf.Lerp(0.5f, 1f, _windup);
            Rumble.Instance.Play(new RumblePulse(throwRumble.low * k, throwRumble.high * k, throwRumble.duration));
        }
        _windup = 0f;
    }

    private void PlaySfx(AudioClip clip, float volume)
    {
        if (sfxSource != null && clip != null)
            sfxSource.PlayOneShot(clip, volume);
    }
}