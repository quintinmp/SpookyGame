using UnityEngine;

// Overrides a Rigidbody's center of mass with a marker you place in the viewport.
// Lower marker = harder to tip.
[RequireComponent(typeof(Rigidbody))]
public class CenterOfMass : MonoBehaviour
{
    [Tooltip("Child empty placed where the center of mass should be")]
    [SerializeField] private Transform marker;

    void Awake()
    {
        if (marker == null) return;
        GetComponent<Rigidbody>().centerOfMass = transform.InverseTransformPoint(marker.position);
    }

    void OnDrawGizmosSelected()
    {
        if (marker == null) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawSphere(marker.position, 0.08f);
    }
}