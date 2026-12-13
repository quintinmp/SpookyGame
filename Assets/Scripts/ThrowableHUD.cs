using UnityEngine;
using UnityEngine.UI;

// Held throwable icon + throw button image. Shown only while holding; replaces the gun HUD.
public class ThrowableHUD : MonoBehaviour
{
    [Header("Icon")]
    [SerializeField] private CanvasGroup iconGroup;
    [SerializeField] private Image iconImage;          // sprite is set from the held throwable

    [Header("Throw Button Image")]
    [SerializeField] private CanvasGroup buttonGroup;

    [SerializeField] private float fadeSpeed = 8f;

    private ThrowablePickup lastHeld;

    private void Start()
    {
        iconGroup.alpha = 0f;
        buttonGroup.alpha = 0f;
    }

    private void Update()
    {
        ThrowablePickup held = ThrowableHolder.Instance != null ? ThrowableHolder.Instance.Held : null;

        // Swap the icon only while holding, so it stays during the fade-out after a throw
        if (held != null && held != lastHeld)
        {
            iconImage.sprite = held.HudIcon;
            lastHeld = held;
        }

        bool show = held != null && !MenuState.AnyOpen;
        float target = show ? 1f : 0f;

        float step = fadeSpeed * Time.unscaledDeltaTime;
        iconGroup.alpha = Mathf.MoveTowards(iconGroup.alpha, target, step);
        buttonGroup.alpha = Mathf.MoveTowards(buttonGroup.alpha, target, step);
    }
}