using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public class BalloonFloat : MonoBehaviour
{
    [SerializeField] private Transform anchor;    // where the string is tied down
    [SerializeField] private Transform tiePoint;  // bottom of the balloon
    [SerializeField] private float bobAmount = 0.05f;
    [SerializeField] private float swayAmount = 0.08f;
    [SerializeField] private float speed = 0.4f;
    [SerializeField] private float tiltAmount = 5f;
    [SerializeField] private float stringBend = 0.5f;
    [SerializeField] private int segments = 8;

    private LineRenderer line;
    private Vector3 startPos;
    private Quaternion startRot;
    private float seed;

    void Start()
    {
        line = GetComponent<LineRenderer>();
        line.positionCount = segments + 1;
        line.useWorldSpace = true;
        startPos = transform.position;
        startRot = transform.rotation;
        seed = Random.Range(0f, 100f); // so balloons don't move in sync
    }

    void Update()
    {
        float t = Time.time * speed + seed;
        float nx = (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f;
        float nz = (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f;
        float y = Mathf.Sin(t * 2f) * bobAmount;

        Vector3 sway = new Vector3(nx, 0f, nz) * swayAmount;
        transform.position = startPos + sway + Vector3.up * y;
        transform.rotation = startRot * Quaternion.Euler(nz * tiltAmount, 0f, -nx * tiltAmount);

        DrawString(sway);
    }

    void DrawString(Vector3 sway)
    {
        Vector3 a = tiePoint.position;
        Vector3 b = anchor.position;
        Vector3 control = Vector3.Lerp(a, b, 0.5f) - sway * stringBend;

        for (int i = 0; i <= segments; i++)
        {
            float s = i / (float)segments;
            Vector3 p = Vector3.Lerp(Vector3.Lerp(a, control, s), Vector3.Lerp(control, b, s), s);
            line.SetPosition(i, p);
        }
    }
}