using UnityEngine;
using UnityEngine.UI;

// Shows the button image for an action on whichever device the player is using
[RequireComponent(typeof(Image))]
public class ButtonGlyph : MonoBehaviour
{
    [Tooltip("Exact action name from the Input Actions asset, e.g. Interact, Reload, ToggleWeapon")]
    [SerializeField] private string actionName;

    private Image image;

    void Awake() => image = GetComponent<Image>();

    void Start()
    {
        if (InputDeviceWatcher.Instance != null)
            InputDeviceWatcher.Instance.Changed += Refresh;
        Refresh();
    }

    void OnDestroy()
    {
        if (InputDeviceWatcher.Instance != null)
            InputDeviceWatcher.Instance.Changed -= Refresh;
    }

    public void Refresh()
    {
        if (InputDeviceWatcher.Instance == null) return;
        Sprite sprite = InputDeviceWatcher.Instance.GetSprite(actionName);
        if (sprite != null) image.sprite = sprite;
    }
}