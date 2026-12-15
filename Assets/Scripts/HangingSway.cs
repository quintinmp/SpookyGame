using UnityEngine;

// Swings this pivot like a hanging lamp: slow idle drift, plus pushes that swing and settle.
// Put it on an empty at the top of the chain; lamp, chain and light are children.
public class HangingSway : MonoBehaviour
{
    [Header("Swing")]
    [SerializeField] private float stiffness = 10f;   // pull back to hanging straight (higher = faster swing)
    [SerializeField] private float damping = 0.8f;    // how fast swings die down
    [SerializeField] private float maxAngle = 35f;

    [Header("Idle")]
    [SerializeField] private float idleStrength = 1.5f;   // degrees of slow drift
    [SerializeField] private float idleSpeed = 0.15f;

    [Header("Debug")]
    [SerializeField] private Vector3 testPushDirection = Vector3.forward;
    [SerializeField] private float testPushStrength = 60f;

    private Vector2 _angle;      // tracked internally, never read back from the transform
    private Vector2 _velocity;
    private Quaternion _restRot;
    private float _seed;

    private void Awake()
    {
        _restRot = transform.localRotation;
        _seed = Random.value * 100f;
    }

    // Swing the bottom of the lamp toward worldDirection. Strength is degrees per second.
    public void Push(Vector3 worldDirection, float strength)
    {
        Quaternion restWorld = (transform.parent != null ? transform.parent.rotation : Quaternion.identity) * _restRot;
        Vector3 d = Quaternion.Inverse(restWorld) * worldDirection;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0001f) return;
        d.Normalize();

        _velocity += new Vector2(-d.z, d.x) * strength;

        // cap speed so the swing naturally peaks at maxAngle instead of hitting the clamp
        float maxSpeed = maxAngle * Mathf.Sqrt(stiffness);
        if (_velocity.magnitude > maxSpeed) _velocity = _velocity.normalized * maxSpeed;
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);   // no huge jumps on hitches

        float t = Time.time * idleSpeed;
        Vector2 target = new Vector2(
            Mathf.PerlinNoise(_seed, t) - 0.5f,
            Mathf.PerlinNoise(t, _seed) - 0.5f) * 2f * idleStrength;

        Vector2 accel = -stiffness * (_angle - target) - damping * _velocity;
        _velocity += accel * dt;
        _angle += _velocity * dt;

        float mag = _angle.magnitude;
        if (mag > maxAngle)
        {
            Vector2 n = _angle / mag;
            _angle = n * maxAngle;

            float outward = Vector2.Dot(_velocity, n);
            if (outward > 0f) _velocity -= n * outward;   // stop at the limit, swing straight back
        }

        transform.localRotation = _restRot * Quaternion.Euler(_angle.x, 0f, _angle.y);
    }

    [ContextMenu("Test Push")]
    private void TestPush() => Push(testPushDirection, testPushStrength);
}