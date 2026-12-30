using UnityEngine;

// Count selector: lit when it's the current count. Same object as the button's collider.
public class DevSpawnCountButton : MonoBehaviour, IInteractable
{
    [SerializeField] private int count = 1;

    [Header("Look")]
    [SerializeField] private Renderer buttonRenderer;
    [SerializeField] private Color offColor = new Color(0.25f, 0.05f, 0.05f);
    [SerializeField] private Color onColor = new Color(0.1f, 1f, 0.2f);

    private Material _material;

    public string InteractPrompt => "Select";
    public bool ShowButton => DevSpawn.Count != count;

    private void Awake()
    {
        if (buttonRenderer == null) buttonRenderer = GetComponent<Renderer>();
        _material = buttonRenderer.material;
        _material.EnableKeyword("_EMISSION");
    }

    private void OnEnable() { DevSpawn.Changed += Refresh; Refresh(); }
    private void OnDisable() => DevSpawn.Changed -= Refresh;
    private void OnDestroy() => Destroy(_material);

    public void Interact() => DevSpawn.SetCount(count);

    private void Refresh()
    {
        Color c = DevSpawn.Count == count ? onColor : offColor;
        _material.SetColor("_BaseColor", c);
        _material.SetColor("_EmissionColor", c);
    }
}