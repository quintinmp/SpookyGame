using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;

public class AimDownSights : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private WeaponEquip weaponEquip;
    [SerializeField] private GunShoot gunShoot;

    [Header("Pose")]
    [SerializeField] private Transform aimPoint;
    [SerializeField] private float blendSpeed = 6f;

    [Header("Debug")]
    [SerializeField] private bool debugHoldAim;   // tick to hold the aim pose while tuning

    private InputAction _aimAction;
    private float _blend;          // 0 = hip, 1 = fully aimed
    private float _moveSpeed;
    private float _sprintSpeed;

    public bool IsAiming { get; private set; }
    public float Blend => _blend;

    private void Start()
    {
        _aimAction = playerInput.actions["Aim"];

    }

    private void Update()
    {
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;
        bool wantsAim = debugHoldAim || (inputActive && _aimAction.IsPressed());

        IsAiming = wantsAim && weaponEquip.IsEquipped && !gunShoot.IsReloading;

        _blend = Mathf.MoveTowards(_blend, IsAiming ? 1f : 0f, blendSpeed * Time.deltaTime);
        float k = Mathf.SmoothStep(0f, 1f, _blend);

        transform.localPosition = Vector3.Lerp(Vector3.zero, aimPoint.localPosition, k);
        transform.localRotation = Quaternion.Slerp(Quaternion.identity, aimPoint.localRotation, k);
    }
}