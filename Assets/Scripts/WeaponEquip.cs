using System.Collections;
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
    [SerializeField] private GunShoot gunShoot;
    [SerializeField] private ThrowableHolder throwableHolder;

    private bool _equipped;
    private Coroutine _current;
    private float _angle;   // tracked internally, never read back from the transform
    private float _drop;
    private Vector3 _restPos;
    private InputAction _toggleAction;

    public bool IsEquipped => _equipped;

    private void Start()
    {
        _restPos = transform.localPosition;
        _toggleAction = playerInput.actions["ToggleWeapon"];

        // start lowered, no animation
        _angle = unequipAngle;
        _drop = unequipDrop;
        Apply();
    }

    private void Update()
    {
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;

        if (inputActive && PlayerInventory.Instance.HasGun && _toggleAction.WasPressedThisFrame())
            Toggle();
    }

    public void Equip()
    {
        Animate(0f, 0f);
        _equipped = true;

        if (equipSound != null && audioSource != null)
            audioSource.PlayOneShot(equipSound);
    }

    public void Unequip()
    {
        Animate(unequipAngle, unequipDrop);
        _equipped = false;
    }

    private void Toggle()
    {
        if (gunShoot != null && gunShoot.IsReloading) return;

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

    private void Animate(float targetAngle, float targetDrop)
    {
        if (_current != null) StopCoroutine(_current);
        _current = StartCoroutine(Move(targetAngle, targetDrop));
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
}