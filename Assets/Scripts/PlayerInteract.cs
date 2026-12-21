using UnityEngine;
using UnityEngine.InputSystem;

// Camera raycast + interact press. Shows nothing itself: InteractMarkers reads Focused to draw the prompt.
public class PlayerInteract : MonoBehaviour
{
    public float interactRange = 3f;
    public Camera playerCamera;
    [SerializeField] private PlayerInput playerInput;

    private InputAction _interactAction;

    public IInteractable Focused { get; private set; }        // under the crosshair and in range, or null
    public Collider FocusedCollider { get; private set; }
    public bool IsActive { get; private set; }                // false while player input is off
    public Camera Camera => playerCamera;

    void Start()
    {
        _interactAction = playerInput.actions["Interact"];
    }

    void Update()
    {
        Focused = null;
        FocusedCollider = null;

        IsActive = playerInput.enabled && playerInput.inputIsActive;
        if (!IsActive) return;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactRange)
            && hit.collider.TryGetComponent(out IInteractable interactable))
        {
            Focused = interactable;
            FocusedCollider = hit.collider;

            if (_interactAction.WasPressedThisFrame())
                interactable.Interact();
        }
    }
}