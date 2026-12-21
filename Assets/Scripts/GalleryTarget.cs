using UnityEngine;

// Optional: overrides the booth's default points for this target
public class GalleryTarget : MonoBehaviour
{
    [Tooltip("Fresh copy for refilling this slot if the bottle is taken. Empty = the booth's default.")]
    [SerializeField] private GameObject respawnPrefab;
    [Tooltip("Popup colour for this target. Fully transparent = the booth's default.")]
    [SerializeField] private Color popupColor = new Color(0f, 0f, 0f, 0f);
    public Color PopupColor => popupColor;
    public GameObject RespawnPrefab => respawnPrefab;
    [SerializeField] private int points = 5;
    public int Points => points;
}