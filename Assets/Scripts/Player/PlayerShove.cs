using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Quick no-damage shove. The pivot's placed position is the fully extended pose.
public class PlayerShove : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;

    [Header("Motion")]
    [SerializeField] private float pullBackDistance = 0.6f;   // how far back (local Z) is out of view
    [SerializeField] private float pushTime = 0.08f;
    [SerializeField] private float holdTime = 0.06f;
    [SerializeField] private float returnTime = 0.2f;

    [Header("Gun")]
    [SerializeField] private WeaponEquip weaponEquip;
    [SerializeField] private ThrowableHolder throwableHolder;
    [SerializeField] private Transform gunPivot;               // GunShovePivot, sits at 0,0,0
    [SerializeField] private float gunPushDistance = 0.25f;

    [Header("Cost")]
    [SerializeField] private PlayerStamina stamina;
    [SerializeField] private float staminaCost = 1.25f;        // in seconds of sprint
    [SerializeField] private float cooldown = 0.6f;            // after the hands are back

    [Header("Hit")]
    [SerializeField] private Camera playerCamera;
    [SerializeField] private float reach = 1.5f;
    [SerializeField] private float hitRadius = 0.5f;
    [SerializeField] private LayerMask hitMask;                // enemies and props
    [SerializeField] private LayerMask blockMask;              // walls and doors
    [SerializeField] private float enemyKnockback = 1f;        // metres
    [SerializeField] private float weakKnockback = 0.3f;       // when too tired
    [SerializeField] private float propPush = 30f;             // heavier things move less
    [SerializeField] private float swayPush = 40f;             // hanging lights
    [SerializeField] private float lowCheckDrop = 1.2f;        // how far below the camera the floor-level check is

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip shoveClip;
    [SerializeField, Range(0f, 1f)] private float shoveVolume = 0.6f;
    [SerializeField] private AudioClip contactClip;
    [SerializeField, Range(0f, 1f)] private float contactVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float weakContactVolume = 0.4f;   // when too tired to stun

    public static bool IsShoving { get; private set; }

    private readonly HashSet<Object> _alreadyHit = new HashSet<Object>();
    private InputAction _shoveAction;
    private Vector3 _extendedPos;
    private Vector3 _hiddenPos;
    private float _readyTime;
    private bool _madeContact;

    private void Awake()
    {
        _extendedPos = transform.localPosition;
        _hiddenPos = _extendedPos - transform.localRotation * Vector3.forward * pullBackDistance;
        transform.localPosition = _hiddenPos;
        ShowHands(false);
    }

    private void Start()
    {
        _shoveAction = playerInput.actions["Shove"];
    }

    private void OnDisable()
    {
        IsShoving = false;
    }

    private void Update()
    {
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;
        if (!inputActive)
        {
            // Short delay, so the B that closes a menu doesn't also shove
            _readyTime = Mathf.Max(_readyTime, Time.time + 0.2f);
            return;
        }
        if (IsShoving || Time.time < _readyTime) return;
        if (!_shoveAction.WasPressedThisFrame()) return;

        if (throwableHolder.IsHolding)
        {
            throwableHolder.Drop();
            return;
        }

        if (weaponEquip.IsEquipped && weaponEquip.Current.IsReloading) return;

        StartCoroutine(Shove());
    }

    private IEnumerator Shove()
    {
        IsShoving = true;
        bool strong = stamina.TrySpend(staminaCost);

        if (audioSource != null) audioSource.pitch = Random.Range(0.95f, 1.05f);
        Play(shoveClip, shoveVolume);

        bool withGun = weaponEquip.IsEquipped;
        Transform mover = withGun ? gunPivot : transform;
        Vector3 back = withGun ? Vector3.zero : _hiddenPos;
        Vector3 front = withGun ? Vector3.forward * gunPushDistance : _extendedPos;

        if (!withGun) ShowHands(true);

        yield return Move(mover, back, front, pushTime);
        Hit(strong);
        yield return new WaitForSeconds(holdTime);
        yield return Move(mover, front, back, returnTime);

        if (!withGun) ShowHands(false);
        IsShoving = false;
        _readyTime = Time.time + cooldown;
    }

    private void Hit(bool strong)
    {
        Transform cam = playerCamera.transform;
        Vector3 origin = cam.position;
        _alreadyHit.Clear();

        _madeContact = false;

        // Where you're looking
        HitAlong(origin, cam.forward, origin, strong, false);

        // Low to the ground in front of you, enemies only
        Vector3 flat = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        HitAlong(origin + Vector3.down * lowCheckDrop, flat, origin, strong, true);

        if (_madeContact) Play(contactClip, strong ? contactVolume : weakContactVolume);
    }

    private void HitAlong(Vector3 start, Vector3 direction, Vector3 eyes, bool strong, bool enemiesOnly)
    {
        Collider[] hits = Physics.OverlapCapsule(start, start + direction * reach, hitRadius,
            hitMask, QueryTriggerInteraction.Ignore);

        foreach (Collider col in hits)
        {
            IShoveable enemy = col.GetComponentInParent<IShoveable>();
            if (enemy is Behaviour script && !script.enabled) continue;
            if (enemy == null && enemiesOnly) continue;

            HangingSway sway = col.GetComponentInParent<HangingSway>();
            Rigidbody body = col.attachedRigidbody;

            Object thing = enemy != null ? (Object)enemy : sway != null ? sway : (Object)body;
            if (thing == null || _alreadyHit.Contains(thing) || IsBlocked(eyes, col)) continue;
            _alreadyHit.Add(thing);

            if (enemy != null)
            {
                Vector3 away = ((Component)enemy).transform.position - eyes;
                away.y = 0f;
                enemy.GetShoved(away.normalized, strong ? enemyKnockback : weakKnockback, strong);
                _madeContact = true;
            }
            else if (sway != null)
            {
                sway.Push(direction, swayPush);
                _madeContact = true;
            }
            else if (!body.isKinematic)
            {
                body.AddForce(direction * propPush, ForceMode.Impulse);
                _madeContact = true;
            }
        }
    }

    private bool IsBlocked(Vector3 origin, Collider col)
    {
        return Physics.Linecast(origin, col.bounds.ClosestPoint(origin), out RaycastHit hit,
                blockMask, QueryTriggerInteraction.Ignore)
            && hit.collider != col;
    }

    private IEnumerator Move(Transform mover, Vector3 from, Vector3 to, float time)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / time;
            mover.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
    }

    // Toggles the children, so this script keeps running
    private void ShowHands(bool on)
    {
        foreach (Transform child in transform)
            child.gameObject.SetActive(on);
    }
    private void Play(AudioClip clip, float volume)
    {
        if (clip != null && audioSource != null) audioSource.PlayOneShot(clip, volume);
    }
}