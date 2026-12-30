using UnityEngine;
using UnityEngine.Rendering.Universal;

public class GibSplat : MonoBehaviour
{
    [SerializeField] private GameObject[] decalPrefabs;
    [SerializeField] private float minImpactSpeed = 1.5f;    // softer hits leave nothing
    [SerializeField] private int maxDecals = 2;              // per gib
    [SerializeField] private float cooldown = 0.2f;          // between decals from one gib
    [SerializeField] private Vector2 sizeRange = new Vector2(0.2f, 0.4f);

    private int _count;
    private float _nextTime;

    void OnCollisionEnter(Collision collision)
    {
        if (_count >= maxDecals || Time.time < _nextTime) return;
        if (collision.relativeVelocity.magnitude < minImpactSpeed) return;
        if (decalPrefabs == null || decalPrefabs.Length == 0) return;

        ContactPoint contact = collision.GetContact(0);
        Quaternion rotation = Quaternion.LookRotation(-contact.normal)
                            * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));

        GameObject decal = DecalPool.Spawn(decalPrefabs[Random.Range(0, decalPrefabs.Length)],
               contact.point, rotation);

        if (decal.TryGetComponent(out DecalProjector projector))
        {
            float s = Random.Range(sizeRange.x, sizeRange.y);
            projector.size = new Vector3(s, s, projector.size.z);

            // Same as the blood splatter: only paint the surface it hit
            if (collision.collider.TryGetComponent(out Renderer hitRenderer))
                projector.renderingLayerMask = hitRenderer.renderingLayerMask;
        }

        decal.transform.SetParent(collision.collider.transform, true);

        _count++;
        _nextTime = Time.time + cooldown;
    }

    void OnEnable()
    {
        _count = 0;
        _nextTime = 0f;
    }
}