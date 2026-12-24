using UnityEngine;

// Keeps this object within a fixed distance of an anchor, like a taut string.
public class RopeLimit : MonoBehaviour
{
    [SerializeField] private Transform anchor;
    [Tooltip("0 = use the distance at start")]
    [SerializeField] private float length = 0f;

    private Rigidbody _rb;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        if (length <= 0f && anchor != null)
            length = Vector3.Distance(transform.position, anchor.position);
    }

    private void FixedUpdate()
    {
        if (_rb != null) Constrain();
    }

    private void LateUpdate()
    {
        if (_rb == null) Constrain();
    }

    private void Constrain()
    {
        if (anchor == null) return;

        Vector3 pos = _rb != null ? _rb.position : transform.position;
        Vector3 offset = pos - anchor.position;
        float dist = offset.magnitude;
        if (dist <= length) return;   // slack: free to float

        Vector3 dir = offset / dist;
        Vector3 clamped = anchor.position + dir * length;

        if (_rb != null)
        {
            _rb.position = clamped;
            // remove the part of the velocity pulling away from the anchor
            float outward = Vector3.Dot(_rb.linearVelocity, dir);
            if (outward > 0f) _rb.linearVelocity -= dir * outward;
        }
        else transform.position = clamped;
    }
}