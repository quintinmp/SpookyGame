using UnityEngine;

// Optional: overrides the booth's default points for this target
public class GalleryTarget : MonoBehaviour
{
    [SerializeField] private int points = 5;
    public int Points => points;
}