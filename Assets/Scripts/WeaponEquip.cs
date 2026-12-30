using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponEquip : MonoBehaviour
{
    [SerializeField] private float unequipAngle = 40f;   // pitch down when lowered (X)
    [SerializeField] private float unequipDrop = 0.3f;   // how far down when lowered
    [SerializeField] private float duration = 0.3f;

    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip equipSound;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private ThrowableHolder throwableHolder;

    [Header("Guns")]
    [SerializeField] private GunShoot[] guns;   // slot order: 0 = pistol, 1 = shotgun

    private bool _equipped;
    private Coroutine _current;
    private float _angle;   // tracked internally, never read back from the transform
    private float _drop;
    private Vector3 _restPos;
    private InputAction _toggleAction;
    private InputAction[] _slotActions;
    private int _slot;
    private int _prevSlot;
    private bool _prevEquipped;

    public bool SwitchingLocked { get; private set; }

    public bool IsEquipped => _equipped;
    public GunShoot Current => guns[_slot];
    public IReadOnlyList<GunShoot> Guns => guns;
    public int CurrentSlot => _slot;

    private void Start()
    {
        _restPos = transform.localPosition;
        _toggleAction = playerInput.actions["ToggleWeapon"];
        _slotActions = new[] { playerInput.actions["WeaponSlot1"], playerInput.actions["WeaponSlot2"] };

        SetGun(0);

        // start lowered, no animation
        _angle = unequipAngle;
        _drop = unequipDrop;
        Apply();
    }

    private void Update()
    {
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;
        if (!inputActive) return;
        if (SwitchingLocked) return;

        if (PlayerInventory.Instance.HasWeapon(_slot) && _toggleAction.WasPressedThisFrame())
            Toggle();

        for (int i = 0; i < _slotActions.Length; i++)
            if (_slotActions[i].WasPressedThisFrame()) PressSlot(i);
    }

    public void Equip()
    {
        Run(Move(0f, 0f));
        _equipped = true;
        PlayEquipSound();
    }

    public void Unequip()
    {
        Run(Move(unequipAngle, unequipDrop));
        _equipped = false;
    }

    private void Toggle()
    {
        if (Current.IsReloading) return;

        // Holding something: drop it and draw the gun
        if (throwableHolder != null && throwableHolder.IsHolding)
        {
            throwableHolder.Drop();
            Equip();
            return;
        }

        if (_equipped) Unequip();
        else Equip();
    }

    private void PressSlot(int slot)
    {
        if (slot >= guns.Length || !PlayerInventory.Instance.HasWeapon(slot)) return;
        if (Current.IsReloading) return;

        bool holding = throwableHolder != null && throwableHolder.IsHolding;
        if (holding) throwableHolder.Drop();

        if (_equipped && !holding)
        {
            if (slot == _slot) Unequip();
            else Run(Swap(slot));
            return;
        }

        SetGun(slot);
        Equip();
    }

    private IEnumerator Swap(int slot)
    {
        _equipped = false;
        yield return Move(unequipAngle, unequipDrop);
        SetGun(slot);
        _equipped = true;
        PlayEquipSound();
        yield return Move(0f, 0f);
    }

    private void SetGun(int slot)
    {
        _slot = slot;
        for (int i = 0; i < guns.Length; i++)
            guns[i].gameObject.SetActive(i == slot);
    }

    private void PlayEquipSound()
    {
        AudioClip clip = Current.EquipClip != null ? Current.EquipClip : equipSound;
        float clipVolume = Current.EquipClipVolume;
        if (clip != null && audioSource != null)
            audioSource.PlayOneShot(clip, clipVolume);
    }

    private void Run(IEnumerator routine)
    {
        if (_current != null) StopCoroutine(_current);
        _current = StartCoroutine(routine);
    }

    private IEnumerator Move(float targetAngle, float targetDrop)
    {
        float startAngle = _angle;
        float startDrop = _drop;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            _angle = Mathf.Lerp(startAngle, targetAngle, t);
            _drop = Mathf.Lerp(startDrop, targetDrop, t);
            Apply();
            yield return null;
        }
        _angle = targetAngle;
        _drop = targetDrop;
        Apply();
    }

    private void Apply()
    {
        transform.localRotation = Quaternion.Euler(_angle, 0f, 0f);
        transform.localPosition = _restPos + Vector3.down * _drop;
    }
    // Draws the gun in this slot and locks switching. Remembers what you had out.
    public void ForceGun(GunShoot gun)
    {
        int slot = System.Array.IndexOf(guns, gun);
        if (slot < 0) return;

        _prevSlot = _slot;
        _prevEquipped = _equipped;
        SwitchingLocked = true;

        if (throwableHolder != null && throwableHolder.IsHolding) throwableHolder.Drop();

        if (_equipped && slot == _slot) return;
        if (_equipped) Run(Swap(slot));
        else
        {
            SetGun(slot);
            Equip();
        }
    }
    // Puts away whatever is out and locks switching
    public void ForceHolster()
    {
        _prevEquipped = _equipped;
        SwitchingLocked = true;
        if (throwableHolder != null && throwableHolder.IsHolding) throwableHolder.Drop();
        if (_equipped) Unequip();
    }

    public void ReleaseHolster()
    {
        SwitchingLocked = false;
        if (_prevEquipped) Equip();
    }

    // Unlocks switching and puts back whatever you had before
    public void ReleaseForcedGun()
    {
        SwitchingLocked = false;

        if (_prevEquipped)
        {
            if (_prevSlot != _slot) Run(Swap(_prevSlot));
        }
        else Run(LowerTo(_prevSlot));
    }

    private IEnumerator LowerTo(int slot)
    {
        _equipped = false;
        yield return Move(unequipAngle, unequipDrop);
        SetGun(slot);
    }
}