using TMPro;
using UnityEngine;
using UnityEngine.UI;

// One on-screen marker: a dot when nearby, the button image + prompt word when focused.
// Lives on the marker prefab; InteractMarkers positions and drives it.
public class InteractMarker : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;      // whole marker
    [SerializeField] private CanvasGroup dot;
    [SerializeField] private CanvasGroup focus;      // holds the button image and the label
    [SerializeField] private Image buttonImage;
    [SerializeField] private TextMeshProUGUI label;  // above the button

    public Collider Target { get; private set; }
    public IInteractable Interactable { get; private set; }
    public RectTransform Rect => (RectTransform)transform;
    public float Alpha => group.alpha;

    private Transform _anchor;
    private string _lastPrompt;

    // Anchor if the object has one, otherwise the collider's center (follows moving objects)
    public Vector3 WorldPoint => _anchor != null ? _anchor.position : Target.bounds.center;

    public void Assign(Collider target, IInteractable interactable)
    {
        Target = target;
        Interactable = interactable;
        _anchor = target.GetComponentInChildren<InteractAnchor>()?.transform;
        _lastPrompt = null;

        group.alpha = 0f;
        dot.alpha = 1f;
        focus.alpha = 0f;
        gameObject.SetActive(true);
    }

    public void Clear()
    {
        Target = null;
        Interactable = null;
        _anchor = null;
        gameObject.SetActive(false);
    }

    public void HideNow() => group.alpha = 0f;

    // buttonSprite null = no button (ShowButton false or no sprite for the device): word only
    public void Tick(bool show, bool focused, string prompt, Sprite buttonSprite, float step)
    {
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, step);
        dot.alpha = Mathf.MoveTowards(dot.alpha, focused ? 0f : 1f, step);
        focus.alpha = Mathf.MoveTowards(focus.alpha, focused ? 1f : 0f, step);

        if (!focused) return;

        if (prompt != _lastPrompt)
        {
            label.text = prompt;
            _lastPrompt = prompt;
        }

        buttonImage.enabled = buttonSprite != null;
        if (buttonSprite != null) buttonImage.sprite = buttonSprite;
    }
}