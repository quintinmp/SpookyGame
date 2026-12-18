using UnityEngine;

public class DropOnDeath : MonoBehaviour
{
    [SerializeField] private Rigidbody[] items;
    [SerializeField] private float upSpeed = 2f;
    [SerializeField] private float forwardSpeed = 1.5f;   // along the enemy's facing
    [SerializeField] private float randomSpeed = 1f;
    [SerializeField] private float spin = 6f;

    private EnemyHealth health;

    void Awake() => health = GetComponent<EnemyHealth>();
    void OnEnable() { if (health != null) health.OnDied += Drop; }
    void OnDisable() { if (health != null) health.OnDied -= Drop; }

    void Drop()
    {
        foreach (Rigidbody rb in items)
        {
            if (rb == null) continue;

            rb.transform.SetParent(null, true);   // keeps its world position, rotation and size
            if (rb.TryGetComponent(out Collider col)) col.enabled = true;

            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = Vector3.up * upSpeed
                              + transform.forward * forwardSpeed
                              + Random.insideUnitSphere * randomSpeed;
            rb.angularVelocity = Random.insideUnitSphere * spin;
        }

        items = new Rigidbody[0];   // already dropped; a second death doesn't fling them again
    }
}