using System.Collections;
using UnityEngine;

public class DeathSlide : MonoBehaviour
{
    [SerializeField] private Vector3 fallDirection = Vector3.back; // local: which way the death anim falls
    [SerializeField] private float bodyLength = 1.8f;              // root to head once lying down
    [SerializeField] private float castHeight = 0.5f;              // keep the cast off the floor
    [SerializeField] private float castRadius = 0.25f;
    [SerializeField] private float slideDuration = 0.5f;
    [SerializeField] private LayerMask obstacleMask = ~0;          // exclude Enemy and EnemyBody
    [SerializeField] private bool showDebug = true;

    private EnemyHealth health;

    void Awake() => health = GetComponent<EnemyHealth>();
    void OnEnable() { if (health != null) health.OnDied += HandleDied; }
    void OnDisable() { if (health != null) health.OnDied -= HandleDied; }

    void HandleDied()
    {
        Vector3 dir = transform.TransformDirection(fallDirection);
        dir.y = 0f;
        dir.Normalize();
        Vector3 origin = transform.position + Vector3.up * castHeight;

        if (!Physics.SphereCast(origin, castRadius, dir, out RaycastHit hit, bodyLength,
            obstacleMask, QueryTriggerInteraction.Ignore))
            return;

        float push = bodyLength - hit.distance;

        // Don't slide into something on the other side
        if (Physics.SphereCast(origin, castRadius, -dir, out RaycastHit back, push,
            obstacleMask, QueryTriggerInteraction.Ignore))
            push = back.distance;

        if (showDebug)
        {
            Debug.DrawLine(origin, hit.point, Color.red, 5f);            // what blocked the fall
            Debug.DrawLine(origin, origin - dir * push, Color.cyan, 5f); // how far it slides
        }

        if (push > 0.01f) StartCoroutine(Slide(-dir * push));
    }

    IEnumerator Slide(Vector3 offset)
    {
        Vector3 start = transform.position;
        Vector3 end = start + offset;
        for (float t = 0f; t < slideDuration; t += Time.deltaTime)
        {
            float k = t / slideDuration;
            float eased = 1f - (1f - k) * (1f - k);   // fast at first, settles in
            transform.position = Vector3.Lerp(start, end, eased);
            yield return null;
        }
        transform.position = end;
    }
}