using UnityEngine;

public class GibBurst : MonoBehaviour
{
    [SerializeField] private GameObject[] gibPrefabs;
    [SerializeField] private Transform spawnPoint;              // e.g. the KillEffectPoint
    [SerializeField] private Vector2Int countRange = new Vector2Int(3, 5);
    [SerializeField] private float upSpeed = 3f;
    [SerializeField] private float pushSpeed = 2f;              // along the shot direction
    [SerializeField] private float randomSpeed = 2.5f;
    [SerializeField] private float spin = 15f;
    [SerializeField] private float spawnSpread = 0.1f;          // so they don't all start in one spot
    [SerializeField] private float gibScale = 1f;               // overall gib size, ignores enemy scale

    public void Burst(Vector3 shotDirection)
    {
        if (gibPrefabs == null || gibPrefabs.Length == 0) return;

        Vector3 origin = spawnPoint != null ? spawnPoint.position : transform.position;
        int count = Random.Range(countRange.x, countRange.y + 1);

        for (int i = 0; i < count; i++)
        {
            GameObject prefab = gibPrefabs[Random.Range(0, gibPrefabs.Length)];
            GameObject gib = GibPool.Spawn(prefab,
             origin + Random.insideUnitSphere * spawnSpread,
             Random.rotation,
             prefab.transform.localScale * gibScale);

            if (!gib.TryGetComponent(out Rigidbody rb)) continue;
            rb.linearVelocity = Vector3.up * upSpeed
                              + shotDirection.normalized * pushSpeed
                              + Random.insideUnitSphere * randomSpeed;
            rb.angularVelocity = Random.insideUnitSphere * spin;
        }
    }
}