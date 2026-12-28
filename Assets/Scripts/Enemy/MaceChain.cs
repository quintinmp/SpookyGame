using System.Collections.Generic;
using UnityEngine;

public class MaceChain : MonoBehaviour
{
    [SerializeField] Transform handle;
    [SerializeField] Transform ball;

    [SerializeField] float gravity = 15f;
    [SerializeField] float damping = 0.8f;
    [SerializeField] float ballWeight = 8f;
    [SerializeField] int iterations = 30;

    [Header("Collision")]
    [Tooltip("Floor, walls and props. Not the player or enemies")]
    [SerializeField] LayerMask collisionMask;
    [Tooltip("In metres. Usually the same as the hitbox radius")]
    [SerializeField] float ballRadius = 0.2f;
    [SerializeField] float linkThickness = 0.02f;
    [SerializeField] float groundDrag = 4f;

    readonly Plane[] surfaces = new Plane[3];
    readonly RaycastHit[] castHits = new RaycastHit[16];
    int surfaceCount;
    Transform owner;

    const float MaxStep = 1f / 120f;

    // links from handle to ball, with the ball last
    readonly List<Transform> parts = new List<Transform>();
    Vector3[] restPoints;   // chain joints, in handle space
    Vector3[] restDirs;
    Quaternion[] restRots;

    Vector3[] pos, prev, vel;
    float[] lengths;
    float totalLength;
    Quaternion topFrame;
    Vector3 lastAnchor;
    Rigidbody body;
    float restTime;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        foreach (var r in GetComponentsInChildren<MeshRenderer>())
        {
            Transform t = r.transform;
            if (t.IsChildOf(handle) || t.IsChildOf(ball)) continue;
            parts.Add(t);
        }

        if (parts.Count < 2)
        {
            Debug.LogError("MaceChain: needs at least 2 chain links.", this);
            enabled = false;
            return;
        }

        Vector3 grip = handle.position;
        parts.Sort((a, b) => (a.position - grip).sqrMagnitude
            .CompareTo((b.position - grip).sqrMagnitude));

        int links = parts.Count;
        parts.Add(ball);

        // joints sit halfway between neighbouring links
        var p = new Vector3[links + 2];
        for (int i = 1; i < links; i++)
            p[i] = (parts[i - 1].position + parts[i].position) * 0.5f;
        p[0] = parts[0].position * 2f - p[1];
        p[links] = parts[links - 1].position * 2f - p[links - 1];
        p[links + 1] = ball.position;

        restPoints = new Vector3[p.Length];
        restDirs = new Vector3[parts.Count];
        restRots = new Quaternion[parts.Count];
        Quaternion inv = Quaternion.Inverse(handle.rotation);

        for (int i = 0; i < p.Length; i++)
            restPoints[i] = handle.InverseTransformPoint(p[i]);

        for (int i = 0; i < parts.Count; i++)
        {
            restDirs[i] = inv * (p[i + 1] - p[i]).normalized;
            restRots[i] = inv * parts[i].rotation;
        }

        pos = new Vector3[p.Length];
        prev = new Vector3[p.Length];
        vel = new Vector3[p.Length];
        lengths = new float[parts.Count];

        Animator ownerAnimator = GetComponentInParent<Animator>();
        owner = ownerAnimator != null ? ownerAnimator.transform : transform;
    }

    void OnEnable()
    {
        if (pos != null) ResetChain();
    }

    public void ResetChain()
    {
        for (int i = 0; i < pos.Length; i++)
        {
            pos[i] = handle.TransformPoint(restPoints[i]);
            vel[i] = Vector3.zero;
        }

        totalLength = 0f;
        for (int i = 0; i < lengths.Length; i++)
        {
            lengths[i] = Vector3.Distance(pos[i], pos[i + 1]);
            totalLength += lengths[i];
        }

        topFrame = handle.rotation;
        lastAnchor = pos[0];
    }

    // runs after the Animator has moved the hand
    void LateUpdate()
    {
        if (body != null && !body.isKinematic && body.IsSleeping())
        {
            restTime += Time.deltaTime;
            if (restTime > 1f) return;
        }
        else restTime = 0f;
        Vector3 anchor = handle.TransformPoint(restPoints[0]);

        // enemy was teleported
        if ((anchor - lastAnchor).magnitude > totalLength * 2f)
        {
            ResetChain();
            anchor = pos[0];
        }

        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt > 0f)
        {
            int steps = Mathf.CeilToInt(dt / MaxStep);
            float h = dt / steps;
            for (int s = 1; s <= steps; s++)
                Step(Vector3.Lerp(lastAnchor, anchor, (float)s / steps), h);
            lastAnchor = anchor;
        }

        ApplyPose();
    }

    void Step(Vector3 anchor, float h)
    {
        int last = pos.Length - 1;
        float keep = Mathf.Exp(-damping * h);

        prev[0] = pos[0];
        pos[0] = anchor;

        for (int i = 1; i <= last; i++)
        {
            vel[i] += Vector3.down * gravity * h;
            prev[i] = pos[i];
            pos[i] += vel[i] * h;
        }

        FindSurfaces(last);

        for (int n = 0; n < iterations; n++)
        {
            for (int i = 0; i < last; i++)
            {
                Vector3 d = pos[i + 1] - pos[i];
                float dist = d.magnitude;
                if (dist < 0.00001f) continue;

                float wA = i == 0 ? 0f : 1f;
                float wB = i + 1 == last ? 1f / Mathf.Max(1f, ballWeight) : 1f;
                Vector3 fix = d * ((dist - lengths[i]) / (dist * (wA + wB)));
                pos[i] += fix * wA;
                pos[i + 1] -= fix * wB;
            }
            PushOut(last);
        }

        // last pass so the chain never visibly stretches
        for (int i = 0; i < last; i++)
        {
            Vector3 d = pos[i + 1] - pos[i];
            if (d.sqrMagnitude > 0.0000001f)
                pos[i + 1] = pos[i] + d.normalized * lengths[i];
        }

        for (int i = 1; i <= last; i++)
            vel[i] = (pos[i] - prev[i]) / h * keep;

        if (surfaceCount > 0) vel[last] *= Mathf.Exp(-groundDrag * h);
    }

    // Finds what the ball is about to run into, up to 3 surfaces for corners
    void FindSurfaces(int last)
    {
        surfaceCount = 0;
        Vector3 goal = pos[last];

        while (surfaceCount < surfaces.Length)
        {
            Vector3 move = goal - prev[last];
            float dist = move.magnitude;
            if (dist < 0.00001f) return;
            if (!BallCast(prev[last], move / dist, dist, out RaycastHit hit)) return;

            var surface = new Plane(hit.normal, hit.point + hit.normal * ballRadius);
            surfaces[surfaceCount++] = surface;

            float depth = surface.GetDistanceToPoint(goal);
            if (depth >= 0f) return;
            goal -= surface.normal * depth;
        }
    }

    // Slightly smaller than the ball, so it still finds surfaces it's resting on
    bool BallCast(Vector3 from, Vector3 dir, float dist, out RaycastHit nearest)
    {
        nearest = default;
        float skin = ballRadius * 0.1f;
        int count = Physics.SphereCastNonAlloc(from, ballRadius - skin, dir, castHits,
            dist + skin, collisionMask, QueryTriggerInteraction.Ignore);

        float best = Mathf.Infinity;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = castHits[i];
            if (h.distance <= 0f || h.distance >= best) continue;
            if (h.transform.IsChildOf(transform)) continue;
            if (owner != null && h.transform.IsChildOf(owner)) continue;
            best = h.distance;
            nearest = h;
        }
        return best < Mathf.Infinity;
    }

    void PushOut(int last)
    {
        for (int s = 0; s < surfaceCount; s++)
        {
            Plane surface = surfaces[s];
            float depth = surface.GetDistanceToPoint(pos[last]);
            if (depth < 0f) pos[last] -= surface.normal * depth;

            // Keeps a slack chain above the floor too
            bool isFloor = surface.normal.y > 0.6f
                && surface.GetDistanceToPoint(pos[0]) + ballRadius > 0f;
            if (!isFloor) continue;

            for (int i = 1; i < last; i++)
            {
                float gap = surface.GetDistanceToPoint(pos[i]) + ballRadius - linkThickness;
                if (gap < 0f) pos[i] -= surface.normal * gap;
            }
        }
    }

    void ApplyPose()
    {
        Quaternion frame = topFrame;

        for (int i = 0; i < parts.Count; i++)
        {
            Vector3 dir = pos[i + 1] - pos[i];
            frame = Quaternion.FromToRotation(frame * restDirs[i], dir) * frame;
            if (i == 0) topFrame = frame;

            Vector3 point = parts[i] == ball
                ? pos[i + 1]
                : (pos[i] + pos[i + 1]) * 0.5f;
            parts[i].SetPositionAndRotation(point, frame * restRots[i]);
        }
    }
}