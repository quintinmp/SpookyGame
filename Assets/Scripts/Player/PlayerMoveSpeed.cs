using StarterAssets;
using UnityEngine;

public class PlayerMoveSpeed : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private FirstPersonController controller;
    [SerializeField] private AimDownSights aimDownSights;
    [SerializeField] private PlayerCrouch playerCrouch;
    [SerializeField] private PlayerStamina playerStamina;

    [Header("Speeds")]
    [SerializeField] private float aimMoveSpeed = 2f;
    [SerializeField] private float crouchMoveSpeed = 1.5f;

    [Header("Exhaustion")]
    [SerializeField] private float exhaustedMoveSpeed = 1.2f;
    [SerializeField] private float exhaustEaseTime = 0.6f;

    private float _baseMoveSpeed;
    private float _baseSprintSpeed;
    private float _exhaustBlend;

    public bool SprintBlocked => aimDownSights.IsAiming || playerStamina.IsExhausted;

    private void Start()
    {
        _baseMoveSpeed = controller.MoveSpeed;
        _baseSprintSpeed = controller.SprintSpeed;
    }

    private void Update()
    {
        float move = _baseMoveSpeed;
        float sprint = _baseSprintSpeed;

        // Each restriction takes the slowest speed and disables sprint
        if (aimDownSights.IsAiming)
        {
            move = Mathf.Min(move, aimMoveSpeed);
            sprint = move;
        }

        if (playerCrouch.IsCrouched)
        {
            move = Mathf.Min(move, crouchMoveSpeed);
            sprint = move;
        }

        // Ease into the slowdown, and back out as you recover
        float target = playerStamina.IsExhausted ? 1f : 0f;
        _exhaustBlend = Mathf.MoveTowards(_exhaustBlend, target, Time.deltaTime / exhaustEaseTime);

        if (_exhaustBlend > 0f)
        {
            float cap = Mathf.Lerp(_baseSprintSpeed, exhaustedMoveSpeed, _exhaustBlend);
            move = Mathf.Min(move, cap);
            sprint = Mathf.Min(sprint, cap);
        }

        controller.MoveSpeed = move;
        controller.SprintSpeed = sprint;
    }
}