using UnityEngine;

public class BuntingSway : MonoBehaviour
{
    [SerializeField] private Transform endA;        // empty at one hanging point
    [SerializeField] private Transform endB;        // empty at the other
    [SerializeField] private float angle = 4f;      // max swing in degrees
    [SerializeField] private float speed = 0.3f;

    private Vector3 startPos;
    private Quaternion startRot;
    private float seed;

    void Start()
    {
        startPos = transform.position;
        startRot = transform.rotation;
        seed = Random.Range(0f, 100f);   // so multiple strings don't swing in sync
    }

    void Update()
    {
        Vector3 axis = (endB.position - endA.position).normalized;
        float a = (Mathf.PerlinNoise(Time.time * speed + seed, 0f) - 0.5f) * 2f * angle;
        Quaternion r = Quaternion.AngleAxis(a, axis);

        transform.SetPositionAndRotation(endA.position + r * (startPos - endA.position), r * startRot);
    }
}