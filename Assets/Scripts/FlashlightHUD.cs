using UnityEngine;

// Flashlight icon + toggle button image. Hidden without the flashlight, faded when off, full when on.
public class FlashlightHUD : MonoBehaviour
{
    [SerializeField] private FlashlightToggle flashlightToggle;

    [Header("Icon")]
    [SerializeField] private CanvasGroup iconGroup;
    [SerializeField, Range(0f, 1f)] private float offAlpha = 0.3f;

    [Header("Toggle Button Image")]
    [SerializeField] private CanvasGroup buttonGroup;

    [SerializeField] private float fadeSpeed = 8f;

    private void Start()
    {
        iconGroup.alpha = 0f;
        buttonGroup.alpha = 0f;
    }

    private void Update()
    {
        bool show = PlayerInventory.Instance.HasFlashlight && !MenuState.AnyOpen && !HUDState.Hidden;

        float iconTarget = !show ? 0f : flashlightToggle.IsOn ? 1f : offAlpha;
        float buttonTarget = show ? 1f : 0f;

        float step = fadeSpeed * Time.unscaledDeltaTime;   // still fades while paused
        iconGroup.alpha = Mathf.MoveTowards(iconGroup.alpha, iconTarget, step);
        buttonGroup.alpha = Mathf.MoveTowards(buttonGroup.alpha, buttonTarget, step);
    }
}