using UnityEngine;

public class AxialRotation : MonoBehaviour
{
    [SerializeField] private Vector3 axis = Vector3.up;
    [SerializeField] private float speed = 45f; // degrees per second
    [SerializeField] private bool reverse = false;

    void Update()
    {
        float dir = reverse ? -1f : 1f;
        transform.Rotate(axis, speed * dir * Time.deltaTime, Space.Self);
    }
}