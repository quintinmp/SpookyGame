using UnityEngine;

public class FlyingParts : MonoBehaviour
{
    [System.Serializable]
    public class Part
    {
        public GameObject prefab;
        public Transform anchor;   // empty under the Head bone, placed where the part sits
    }

    [SerializeField] private Part[] parts;
    [SerializeField] private float upSpeed = 4f;
    [SerializeField] private float pushSpeed = 3f;      // along the bullet's direction
    [SerializeField] private float randomSpeed = 1.5f;
    [SerializeField] private float spin = 10f;

    public void Launch(Vector3 shotDirection)
    {
        foreach (Part p in parts)
        {
            if (p.prefab == null || p.anchor == null) continue;

            GameObject piece = Instantiate(p.prefab, p.anchor.position, p.anchor.rotation);
            piece.transform.localScale = Vector3.Scale(piece.transform.localScale, transform.lossyScale);
            if (!piece.TryGetComponent(out Rigidbody rb)) continue;

            rb.linearVelocity = Vector3.up * upSpeed
                              + shotDirection.normalized * pushSpeed
                              + Random.insideUnitSphere * randomSpeed;
            rb.angularVelocity = Random.insideUnitSphere * spin;
        }
    }
}