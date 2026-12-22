using UnityEngine;

// Picks the active enemy room. Lit when it's the active one. Same object as the button's collider.
public class DevRoomButton : MonoBehaviour, IInteractable
{
    [SerializeField] private EnemyTestRoom room;

    [Header("Look")]
    [SerializeField] private Renderer buttonRenderer;
    [SerializeField] private Color offColor = new Color(0.25f, 0.05f, 0.05f);
    [SerializeField] private Color onColor = new Color(0.1f, 1f, 0.2f);

    private Material _material;

    public string InteractPrompt => "Select";
    public bool ShowButton => DevSpawn.ActiveRoom != room;

    private void Awake()
    {
        if (buttonRenderer == null) buttonRenderer = GetComponent<Renderer>();
        _material = buttonRenderer.material;
        _material.EnableKeyword("_EMISSION");
    }

    private void OnEnable() { DevSpawn.Changed += Refresh; Refresh(); }
    private void OnDisable() => DevSpawn.Changed -= Refresh;
    private void OnDestroy() => Destroy(_material);

    public void Interact() => DevSpawn.SetRoom(room);

    private void Refresh()
    {
        Color c = DevSpawn.ActiveRoom == room ? onColor : offColor;
        _material.SetColor("_BaseColor", c);
        _material.SetColor("_EmissionColor", c);
    }
}