using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerCrouch : MonoBehaviour
{
    [Header("References")]
    [SerializeField] Transform cameraRoot; // PlayerCameraRoot

    [Header("Crouch")]
    [SerializeField] float crouchHeight = 1.0f;
    [SerializeField] float cameraCrouchY = 0.8f;
    [SerializeField] float transitionSpeed = 10f;
    [SerializeField] LayerMask obstructionLayers = ~0;

    public bool IsCrouched { get; private set; }

    CharacterController controller;
    InputAction crouchAction;

    bool wantsCrouch;
    float standHeight;
    float bottomOffset;   // capsule bottom relative to pivot
    float cameraStandY;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
        crouchAction = GetComponent<PlayerInput>().actions["Crouch"];

        standHeight = controller.height;
        bottomOffset = controller.center.y - controller.height * 0.5f;
        cameraStandY = cameraRoot.localPosition.y;
    }

    void Update()
    {
        if (crouchAction.WasPressedThisFrame())
            wantsCrouch = !wantsCrouch;

        // Stay crouched if something is overhead, stand automatically once clear
        IsCrouched = wantsCrouch || !CanStand();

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
}