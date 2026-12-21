using UnityEngine;

// Put on an empty child of an interactable to place its marker there (door handle, counter).
// Without one, the marker sits at the collider's bounds center.
public class InteractAnchor : MonoBehaviour
{
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, 0.05f);
    }
}