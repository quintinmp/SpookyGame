using System.Collections.Generic;
using UnityEngine;

public class EnemyWounds : MonoBehaviour
{
    [SerializeField] private GameObject woundPrefab;
    [SerializeField] private int maxWounds = 10;

    private readonly Queue<GameObject> _wounds = new Queue<GameObject>();

    public void AddWound(Vector3 point, Vector3 direction, Transform parent)
    {
        if (woundPrefab == null) return;

        // Project along the bullet's path, random spin so holes don't all match
        Quaternion rotation = Quaternion.LookRotation(direction)
                            * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        GameObject wound = Instantiate(woundPrefab, point, rotation, parent);
        _wounds.Enqueue(wound);

        if (_wounds.Count > maxWounds)
        {
            GameObject oldest = _wounds.Dequeue();
            if (oldest != null) Destroy(oldest);
        }
    }
}