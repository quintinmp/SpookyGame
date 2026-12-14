using UnityEngine;

// Spawns a dust burst where this object hits something. Harder hit = bigger burst.
[RequireComponent(typeof(Rigidbody))]
public class ImpactDust : MonoBehaviour
{
    [SerializeField] private GameObject dustPrefab;

    [Header("Impact")]
    [SerializeField] private float minImpactSpeed = 2f;
    [SerializeField] private float hardImpactSpeed = 10f;   // speed for max size
    [SerializeField] private float cooldown = 0.15f;

    [Header("Size")]
    [SerializeField] private float minScale = 0.4f;
    [SerializeField] private float maxScale = 1.2f;

    [Header("Spawn")]
    [SerializeField] private bool alignToSurface = true;    // prefab's up axis faces out of the surface
    [SerializeField] private float lifetime = 3f;

    private float _lastTime = -Mathf.Infinity;

    private void OnCollisionEnter(Collision collision)
    {
        if (dustPrefab == null) return;

        float speed = collision.relativeVelocity.magnitude;
        if (speed < minImpactSpeed) return;
        if (Time.time < _lastTime + cooldown) return;
        _lastTime = Time.time;

        ContactPoint contact = collision.GetContact(0);
        float strength = Mathf.InverseLerp(minImpactSpeed, hardImpactSpeed, speed);

        Quaternion rot = alignToSurface
            ? Quaternion.FromToRotation(Vector3.up, contact.normal)
            : Quaternion.identity;

        GameObject dust = Instantiate(dustPrefab, contact.point, rot);
        dust.transform.localScale *= Mathf.Lerp(minScale, maxScale, strength);
        Destroy(dust, lifetime);
    }
}