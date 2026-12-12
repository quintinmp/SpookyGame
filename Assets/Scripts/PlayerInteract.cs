using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteract : MonoBehaviour
{
    public float interactRange = 3f;
    public Camera playerCamera;
    [SerializeField] private TextMeshProUGUI promptUI;
    [SerializeField] private PlayerInput playerInput;

    private InputAction _interactAction;

    void Start()
    {
        if (promptUI != null) promptUI.enabled = false;
        _interactAction = playerInput.actions["Interact"];
    }

    void Update()
    {
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;
        if (!inputActive)
        {
            promptUI.enabled = false;
            return;
        }

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, interactRange)
            && hit.collider.TryGetComponent(out IInteractable interactable))
        {
            promptUI.text = interactable.InteractPrompt;
            promptUI.enabled = true;

            if (_interactAction.WasPressedThisFrame())
                interactable.Interact();
        }
        else
        {
            promptUI.enabled = false;
        }
    }
}