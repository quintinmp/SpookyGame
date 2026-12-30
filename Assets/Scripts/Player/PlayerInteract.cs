using UnityEngine;
using UnityEngine.InputSystem;

// Camera raycast + interact press. Shows nothing itself: InteractMarkers reads Focused to draw the prompt.
public class PlayerInteract : MonoBehaviour
{
    public float interactRange = 3f;
    public Camera playerCamera;
    [SerializeField] private PlayerInput playerInput;
    [Tooltip("How far off the crosshair (degrees) something can be and still get picked")]
    [SerializeField, Range(0f, 15f)] private float aimAssistAngle = 5f;
    [Tooltip("Layers that block interacting")]
    [SerializeField] private LayerMask sightBlockers = ~0;

    private readonly Collider[] _nearby = new Collider[64];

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

        if (!FindDirect()) FindNearCrosshair();

        if (Focused != null && _interactAction.WasPressedThisFrame())
            Focused.Interact();
    }

    // Exact hit always wins
    bool FindDirect()
    {
        Transform cam = playerCamera.transform;
        if (!Physics.Raycast(cam.position, cam.forward, out RaycastHit hit, interactRange)
            || !hit.collider.TryGetComponent(out IInteractable interactable))
            return false;

        Focused = interactable;
        FocusedCollider = hit.collider;
        return true;
    }

    // Otherwise, the visible interactable closest to the crosshair
    void FindNearCrosshair()
    {
        Vector3 origin = playerCamera.transform.position;
        Vector3 forward = playerCamera.transform.forward;
        float bestAngle = aimAssistAngle;

        int count = Physics.OverlapSphereNonAlloc(origin, interactRange, _nearby);
        for (int i = 0; i < count; i++)
        {
            Collider c = _nearby[i];
            if (!c.TryGetComponent(out IInteractable interactable)) continue;
            if (string.IsNullOrEmpty(interactable.InteractPrompt)) continue;

            // Measure to the object's edge, so big objects aren't judged by their center
            Vector3 center = c.bounds.center;
            Vector3 onRay = origin + forward * Vector3.Distance(origin, center);
            Vector3 toEdge = c.bounds.ClosestPoint(onRay) - origin;
            if (toEdge.magnitude > interactRange) continue;

            float angle = Vector3.Angle(forward, toEdge);
            if (angle >= bestAngle) continue;

            // No grabbing through walls
            if (Physics.Linecast(origin, center, out RaycastHit block, sightBlockers, QueryTriggerInteraction.Ignore)
                && block.collider != c && !block.transform.IsChildOf(c.transform))
                continue;

            bestAngle = angle;
            Focused = interactable;
            FocusedCollider = c;
        }
    }
}