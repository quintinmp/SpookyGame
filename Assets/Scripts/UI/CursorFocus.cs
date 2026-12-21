using UnityEngine;

// Re-locks the cursor when the window regains focus, but never while a menu is open
public class CursorFocus : MonoBehaviour
{
    void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus || MenuState.AnyOpen) return;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}