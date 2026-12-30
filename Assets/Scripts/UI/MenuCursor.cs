using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// In menus: hides the cursor while a controller or keyboard is navigating,
// shows it again when the mouse moves. Gameplay cursor locking is left alone.
public class MenuCursor : MonoBehaviour
{
    [SerializeField] private float mouseMoveThreshold = 2f;   // pixels per frame before the mouse takes over

    private bool mouseMode = true;
    private int ignoreMouseFrames;
    private GameObject lastSelected;


    bool MenuActive
    {
        get
        {
            BootstrapLoader boot = BootstrapLoader.Instance;
            if (boot != null && boot.IsLoading) return false;   // never fight a scene change
            return MenuState.AnyOpen || (boot != null && boot.IsInMainMenu);
        }
    }

    void Update()
    {
        if (!MenuActive) return;

        EventSystem es = EventSystem.current;

        // Remember the last real selection so the controller can return to it
        if (es != null && es.currentSelectedGameObject != null)
            lastSelected = es.currentSelectedGameObject;

        if (ignoreMouseFrames > 0) ignoreMouseFrames--;
        else if (Mouse.current != null &&
                 (Mouse.current.delta.ReadValue().sqrMagnitude > mouseMoveThreshold * mouseMoveThreshold ||
                  Mouse.current.leftButton.wasPressedThisFrame))
            SetMouseMode(true);

        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
            SetMouseMode(false);

        if (Gamepad.current != null && GamepadUsed(Gamepad.current))
            SetMouseMode(false);

        // Menus set their own cursor state when they open, so re-apply every frame
        Cursor.visible = mouseMode;

        if (!mouseMode && es != null && es.currentSelectedGameObject == null)
            SelectSomething(es);
    }

    void SetMouseMode(bool on)
    {
        if (on == mouseMode) return;
        mouseMode = on;

        if (on)
        {
            // Hover takes over the highlight, so there aren't two lit buttons
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }
        else if (Mouse.current != null)
        {
            // Park the hidden cursor in a corner so it isn't left hovering a button
            Mouse.current.WarpCursorPosition(Vector2.zero);
            ignoreMouseFrames = 2;   // the warp itself counts as movement
        }
    }

    void SelectSomething(EventSystem es)
    {
        if (lastSelected != null && lastSelected.activeInHierarchy &&
            lastSelected.TryGetComponent(out Selectable last) && last.IsInteractable())
        {
            es.SetSelectedGameObject(lastSelected);
            return;
        }

        foreach (Selectable s in Selectable.allSelectablesArray)
        {
            if (s.IsInteractable())
            {
                es.SetSelectedGameObject(s.gameObject);
                return;
            }
        }
    }

    bool GamepadUsed(Gamepad pad)
    {
        // Deliberate input only, so stick drift doesn't count
        if (pad.leftStick.ReadValue().magnitude > 0.5f) return true;

        return pad.buttonSouth.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame ||
               pad.buttonNorth.wasPressedThisFrame || pad.buttonWest.wasPressedThisFrame ||
               pad.dpad.up.wasPressedThisFrame || pad.dpad.down.wasPressedThisFrame ||
               pad.dpad.left.wasPressedThisFrame || pad.dpad.right.wasPressedThisFrame ||
               pad.startButton.wasPressedThisFrame || pad.selectButton.wasPressedThisFrame;
    }
}