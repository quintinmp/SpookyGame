using UnityEngine;

// Turns a set of dev cheats on together, or all off if they're already all on.
// Lit when every cheat in the set is on. Same object as the button's collider.
public class DevCheatSetButton : MonoBehaviour, IInteractable
{
    [SerializeField] private DevCheat[] cheats;

    [Header("Look")]
    [SerializeField] private Renderer buttonRenderer;
    [SerializeField] private Color offColor = new Color(0.25f, 0.05f, 0.05f);
    [SerializeField] private Color onColor = new Color(0.1f, 1f, 0.2f);

    [Header("Audio (optional)")]
    [SerializeField] private AudioClip pressSound;

    private Material _material;

    public string InteractPrompt => AllOn() ? "Disable" : "Enable";

    private void Awake()
    {
        if (buttonRenderer == null) buttonRenderer = GetComponent<Renderer>();
        _material = buttonRenderer.material;
        _material.EnableKeyword("_EMISSION");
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
        bool turnOn = !AllOn();
        foreach (DevCheat cheat in cheats)
            DevCheats.Set(cheat, turnOn);

        if (pressSound != null) AudioSource.PlayClipAtPoint(pressSound, transform.position);
    }

    private bool AllOn()
    {
        if (cheats == null || cheats.Length == 0) return false;
        foreach (DevCheat cheat in cheats)
            if (!DevCheats.IsOn(cheat)) return false;
        return true;
    }

    private void Refresh()
    {
        Color color = AllOn() ? onColor : offColor;
        _material.SetColor("_BaseColor", color);
        _material.SetColor("_EmissionColor", color);
    }
}