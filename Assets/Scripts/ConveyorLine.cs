using UnityEngine;

public class ConveyorLine : MonoBehaviour
{
    [SerializeField] private Transform[] points; // in order along the belt
    [SerializeField] private float speed = 0.5f;
    [SerializeField] private bool tiltWithBelt;

    private Transform[] items;
    private Vector3[] offsets;
    private Quaternion[] rotations;
    private Vector3[] corners;
    private Vector3[] directions;
    private float[] lengths;
    private float totalLength;
    private float travelled;

    private void Start()
    {
        items = new Transform[transform.childCount];
        if (points.Length < 2) return;

        corners = new Vector3[points.Length];
        for (int i = 0; i < points.Length; i++)
            corners[i] = points[i].position;

        directions = new Vector3[points.Length - 1];
        lengths = new float[points.Length - 1];
        for (int i = 0; i < lengths.Length; i++)
        {
            Vector3 section = corners[i + 1] - corners[i];
            lengths[i] = section.magnitude;
            directions[i] = section.normalized;
            totalLength += lengths[i];
        }

        offsets = new Vector3[items.Length];
        rotations = new Quaternion[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = transform.GetChild(i);
            rotations[i] = items[i].rotation;

            // Keep each item's height and side position as placed
            Vector3 toItem = items[i].position - corners[0];
            offsets[i] = toItem - directions[0] * Vector3.Dot(toItem, directions[0]);
        }
    }

    private void Update()
    {
        if (items.Length == 0 || totalLength <= 0f) return;

        travelled = Mathf.Repeat(travelled + speed * Time.deltaTime, totalLength);
        float spacing = totalLength / items.Length;

        for (int i = 0; i < items.Length; i++)
            PlaceItem(i, Mathf.Repeat(travelled + i * spacing, totalLength));
    }

    private void PlaceItem(int index, float distance)
    {
        // Find which section of the belt this distance lands on
        int section = 0;
        while (section < lengths.Length - 1 && distance > lengths[section])
        {
            distance -= lengths[section];
            section++;
        }

        Quaternion tilt = tiltWithBelt
            ? Quaternion.FromToRotation(directions[0], directions[section])
            : Quaternion.identity;

        items[index].SetPositionAndRotation(
            corners[section] + directions[section] * distance + tilt * offsets[index],
            tilt * rotations[index]);
    }
}