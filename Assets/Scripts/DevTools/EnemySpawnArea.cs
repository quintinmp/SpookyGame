using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// Put on an empty in a test room. Its child transforms are the spawn points (place them on the floor,
// blue arrow = facing). Spawns go to random free points first, then reuse points with a small nudge.
public class EnemySpawnArea : MonoBehaviour
{
    [Tooltip("A point counts as taken if a dev-spawned enemy is this close")]
    [SerializeField] private float clearRadius = 1.5f;
    [Tooltip("How far a reused point gets nudged")]
    [SerializeField] private float nudgeRadius = 1.5f;

    private readonly List<Transform> _points = new List<Transform>();

    private void Awake()
    {
        foreach (Transform child in transform) _points.Add(child);
    }

    public void Spawn(GameObject prefab, int count)
    {
        if (prefab == null || _points.Count == 0) return;

        List<Transform> free = new List<Transform>();
        foreach (Transform p in _points)
            if (IsFree(p.position)) free.Add(p);

        for (int i = 0; i < count; i++)
        {
            Vector3 position;
            Quaternion rotation;

            if (free.Count > 0)
            {
                int pick = Random.Range(0, free.Count);
                position = free[pick].position;
                rotation = free[pick].rotation;
                free.RemoveAt(pick);
            }
            else
            {
                Transform p = _points[Random.Range(0, _points.Count)];
                Vector2 offset = Random.insideUnitCircle * nudgeRadius;
                position = p.position + new Vector3(offset.x, 0f, offset.y);
                rotation = p.rotation;
            }

            // Snap onto the NavMesh so agents start on it
            if (NavMesh.SamplePosition(position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                position = hit.position;

            GameObject enemy = Instantiate(prefab, position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            SceneManager.MoveGameObjectToScene(enemy, gameObject.scene);   // not into Bootstrap
            DevSpawn.Track(enemy);
        }
    }

    private bool IsFree(Vector3 point)
    {
        foreach (GameObject e in DevSpawn.Spawned)
            if (e != null && Vector3.Distance(e.transform.position, point) < clearRadius) return false;
        return true;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.magenta;
        foreach (Transform child in transform)
        {
            Gizmos.DrawWireSphere(child.position + Vector3.up * 0.05f, 0.3f);
            Gizmos.DrawRay(child.position + Vector3.up * 0.05f, child.forward * 0.6f);
        }
    }
}