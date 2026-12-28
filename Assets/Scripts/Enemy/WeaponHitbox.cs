using UnityEngine;

// Runs after MaceChain has moved the ball
[DefaultExecutionOrder(100)]
public class WeaponHitbox : MonoBehaviour
{
    [Tooltip("In metres. Match the wire sphere to the ball")]
    [SerializeField] float radius = 0.2f;
    [SerializeField] bool showDebug = true;

    Vector3 lastPosition;
    Vector3 position;
    int lastCheckFrame = -10;

    void OnEnable()
    {
        lastPosition = position = transform.position;
    }

    void LateUpdate()
    {
        lastPosition = position;
        position = transform.position;
    }

    // True if the weapon touched the target anywhere along its last movement
    public bool Touches(Transform target)
    {
        lastCheckFrame = Time.frameCount;
        bool touched = false;

        foreach (Collider c in Physics.OverlapCapsule(lastPosition, position, radius,
            ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform == target || c.transform.IsChildOf(target))
            {
                touched = true;
                break;
            }
        }

        if (showDebug)
            Debug.DrawLine(lastPosition, position, touched ? Color.green : Color.red, 1f);
        return touched;
    }

    // Yellow normally, red while it can hurt the player
    void OnDrawGizmos()
    {
        if (!showDebug) return;
        bool live = Application.isPlaying && Time.frameCount - lastCheckFrame <= 1;
        Gizmos.color = live ? Color.red : Color.yellow;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}