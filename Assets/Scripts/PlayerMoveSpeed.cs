using StarterAssets;
using UnityEngine;

public class PlayerMoveSpeed : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private FirstPersonController controller;
    [SerializeField] private AimDownSights aimDownSights;
    [SerializeField] private PlayerCrouch playerCrouch;

    [Header("Speeds")]
    [SerializeField] private float aimMoveSpeed = 2f;
    [SerializeField] private float crouchMoveSpeed = 1.5f;

    private float _baseMoveSpeed;
    private float _baseSprintSpeed;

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

        controller.MoveSpeed = move;
        controller.SprintSpeed = sprint;
    }
}