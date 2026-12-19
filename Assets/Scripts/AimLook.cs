using StarterAssets;
using UnityEngine;

public class AimLook : MonoBehaviour
{
    [SerializeField] private FirstPersonController controller;
    [SerializeField] private AimDownSights aimDownSights;
    [SerializeField] private WeaponEquip weaponEquip;
    [SerializeField] private Camera playerCamera;

    [Header("ADS slowdown")]
    [SerializeField, Range(0.2f, 1f)] private float gamepadAimScale = 0.55f;
    [SerializeField, Range(0.2f, 1f)] private float mouseAimScale = 0.8f;   // ~matches the FOV zoom

    [Header("Aim friction (gamepad only)")]
    [SerializeField] private bool friction = true;
    [SerializeField, Range(0.2f, 1f)] private float frictionScale = 0.6f;
    [SerializeField] private float frictionRange = 40f;
    [SerializeField] private float frictionRadius = 0.25f;   // how close the crosshair has to be
    [SerializeField] private LayerMask frictionMask = ~0;    // match GunShoot's shootMask
    [SerializeField] private float frictionBlendSpeed = 8f;

    private float _friction;   // 0..1, eased so it never snaps

    private void Update()
    {
        float k = Mathf.SmoothStep(0f, 1f, aimDownSights.Blend);

        bool onTarget = friction && weaponEquip.IsEquipped && CrosshairOnEnemy();
        _friction = Mathf.MoveTowards(_friction, onTarget ? 1f : 0f, frictionBlendSpeed * Time.deltaTime);

        controller.MouseLookScale = Mathf.Lerp(1f, mouseAimScale, k);
        controller.GamepadLookScale = Mathf.Lerp(1f, gamepadAimScale, k)
                                    * Mathf.Lerp(1f, frictionScale, _friction);
    }

    private bool CrosshairOnEnemy()
    {
        Transform cam = playerCamera.transform;
        if (!Physics.SphereCast(cam.position, frictionRadius, cam.forward, out RaycastHit hit,
                frictionRange, frictionMask, QueryTriggerInteraction.Ignore))
            return false;

        return hit.collider.TryGetComponent(out Hitbox hitbox) && !hitbox.IsDead;
    }
}