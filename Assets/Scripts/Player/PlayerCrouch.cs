using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

[RequireComponent(typeof(CharacterController))]
public class PlayerCrouch : MonoBehaviour
{
    [Header("References")]
    [SerializeField] Transform cameraRoot; // PlayerCameraRoot
    [SerializeField] PlayerMoveSpeed moveSpeed;

    [Header("Crouch")]
    [SerializeField] float crouchHeight = 1.0f;
    [SerializeField] float cameraCrouchY = 0.8f;
    [SerializeField] float transitionSpeed = 10f;
    [SerializeField] LayerMask obstructionLayers = ~0;

    [Header("Audio")]
    [SerializeField] AudioSource audioSource;
    [SerializeField] AudioClip crouchClip;
    [SerializeField] AudioClip uncrouchClip;
    [SerializeField, Range(0f, 1f)] float crouchVolume = 0.6f;

    public bool IsCrouched { get; private set; }

    CharacterController controller;
    InputAction crouchAction;
    InputAction sprintAction;
    StarterAssetsInputs input;
    InputAction jumpAction;
    FirstPersonController fpc;

    bool wantsCrouch;
    float standHeight;
    float bottomOffset;   // capsule bottom relative to pivot
    float cameraStandY;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        crouchAction = GetComponent<PlayerInput>().actions["Crouch"];

        sprintAction = GetComponent<PlayerInput>().actions["Sprint"];
        input = GetComponent<StarterAssetsInputs>();

        jumpAction = GetComponent<PlayerInput>().actions["Jump"];
        fpc = GetComponent<FirstPersonController>();

        standHeight = controller.height;
        bottomOffset = controller.center.y - controller.height * 0.5f;
        cameraStandY = cameraRoot.localPosition.y;
    }

    void Update()
    {
        bool wasCrouched = IsCrouched;
        bool canStand = CanStand();

        if (crouchAction.WasPressedThisFrame())
        {
            if (!wantsCrouch)
            {
                wantsCrouch = true;
                input.CancelSprintToggle();
            }
            else if (canStand)
            {
                wantsCrouch = false;
            }
        }

        // A new sprint press stands you up, if you can sprint and there's room
        if (wasCrouched && sprintAction.WasPressedThisFrame())
        {
            if (!moveSpeed.SprintBlocked && canStand)
                wantsCrouch = false;
            else
                input.CancelSprintToggle();
        }

        // Jump stands you up without jumping
        if (wasCrouched && jumpAction.WasPressedThisFrame())
        {
            input.jump = false;
            if (canStand) wantsCrouch = false;
        }

        // Something got overhead partway through standing: go back to a full crouch
        if (!wantsCrouch && !canStand)
        {
            wantsCrouch = true;
            input.CancelSprintToggle();
        }

        IsCrouched = wantsCrouch;
        fpc.JumpBlocked = IsCrouched;

        if (IsCrouched != wasCrouched)
            PlayCrouchSound(IsCrouched);

        ApplyCrouch();
    }

    bool CanStand()
    {
        if (controller.height >= standHeight - 0.01f) return true;

        float radius = controller.radius * 0.95f;
        Vector3 top = transform.position + Vector3.up * (bottomOffset + controller.height - controller.radius);
        float distance = standHeight - controller.height;

        return !Physics.SphereCast(top, radius, Vector3.up, out _, distance,
                                   obstructionLayers, QueryTriggerInteraction.Ignore);
    }

    void ApplyCrouch()
    {
        float t = 1f - Mathf.Exp(-transitionSpeed * Time.deltaTime);

        float targetHeight = IsCrouched ? crouchHeight : standHeight;
        controller.height = Mathf.Lerp(controller.height, targetHeight, t);

        // Keep feet planted: center moves with height
        Vector3 c = controller.center;
        c.y = bottomOffset + controller.height * 0.5f;
        controller.center = c;

        Vector3 cam = cameraRoot.localPosition;
        cam.y = Mathf.Lerp(cam.y, IsCrouched ? cameraCrouchY : cameraStandY, t);
        cameraRoot.localPosition = cam;
    }

    void PlayCrouchSound(bool crouching)
    {
        AudioClip clip = crouching ? crouchClip : uncrouchClip;
        if (audioSource != null && clip != null)
            audioSource.PlayOneShot(clip, crouchVolume);
    }
}