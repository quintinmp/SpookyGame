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
    private string _lastPrompt;
    private string _lastGlyph;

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
            string prompt = interactable.InteractPrompt;

            if (string.IsNullOrEmpty(prompt))
            {
                promptUI.enabled = false;
            }
            else
            {
                string glyph = interactable.ShowButton ? CurrentInteractGlyph() : null;

                if (prompt != _lastPrompt || glyph != _lastGlyph)
                {
                    promptUI.text = string.IsNullOrEmpty(glyph)
                        ? prompt
                        : $"<sprite name=\"{glyph}\"> {prompt}";
                    _lastPrompt = prompt;
                    _lastGlyph = glyph;
                }
                promptUI.enabled = true;
            }

            if (_interactAction.WasPressedThisFrame())
                interactable.Interact();
        }
        else
        {
            promptUI.enabled = false;
        }
    }

    // TMP sprite name = the Sprite's name, so the TMP Sprite Asset must contain that sprite
    string CurrentInteractGlyph()
    {
        if (InputDeviceWatcher.Instance == null) return null;
        Sprite sprite = InputDeviceWatcher.Instance.GetSprite("Interact");
        return sprite != null ? sprite.name : null;
    }
}