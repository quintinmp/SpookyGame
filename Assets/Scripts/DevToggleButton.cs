using UnityEngine;

// A button on the dev board that switches one cheat on or off.
// Must sit on the same object as the button's collider.
public class DevToggleButton : MonoBehaviour, IInteractable
{
    [SerializeField] private DevCheat cheat;

    [Header("Look")]
    [SerializeField] private Renderer buttonRenderer;   // empty = the renderer on this object
    [SerializeField] private Color offColor = new Color(0.25f, 0.05f, 0.05f);
    [SerializeField] private Color onColor = new Color(0.1f, 1f, 0.2f);

    [Header("Audio (optional)")]
    [SerializeField] private AudioClip pressSound;

    private Material _material;

    public string InteractPrompt => DevCheats.IsOn(cheat) ? "Disable" : "Enable";

    private void Awake()
    {
        if (buttonRenderer == null) buttonRenderer = GetComponent<Renderer>();
        _material = buttonRenderer.material;
        _material.EnableKeyword("_EMISSION");   // still readable with the lights off
    }

    private void OnEnable()
    {
        DevCheats.Changed += Refresh;
        Refresh();
    }

    private void OnDisable() => DevCheats.Changed -= Refresh;

    private void OnDestroy() => Destroy(_material);

    public void Interact()
    {
        DevCheats.Toggle(cheat);
        if (pressSound != null) AudioSource.PlayClipAtPoint(pressSound, transform.position);
    }

    private void Refresh()
    {
        Color color = DevCheats.IsOn(cheat) ? onColor : offColor;
        _material.SetColor("_BaseColor", color);
        _material.SetColor("_EmissionColor", color);
    }
}