using System.Collections.Generic;
using UnityEngine;

// Goes on the empty "Spider" parent, with the model as a child.
// Only moves the legs. Whatever moves this object (hand, NavMesh, wall climbing) is separate.
public class SpiderLegs : MonoBehaviour
{
    [Header("Ground")]
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Steps (distances are multiples of leg length, so they scale with the spider)")]
    [SerializeField] private float stepDistance = 0.35f;
    [SerializeField] private float stepHeight = 0.2f;
    [SerializeField] private float stepDuration = 0.15f;
    [Tooltip("Random delay per leg in seconds, so a group doesn't lift in perfect sync")]
    [SerializeField] private float stagger = 0.04f;

    private class Leg
    {
        public Transform upper, lower, tip;
        public Quaternion upperRest, lowerRest;
        public float upperLength, lowerLength;
        public Vector3 restLocal;   // where the foot sits relative to the spider
        public int group;

        public Vector3 foot;        // current foot position in the world
        public Vector3 stepFrom;
        public bool stepping;
        public float timer;

        public float Length => upperLength + lowerLength;
    }

    private readonly List<Leg> legs = new List<Leg>();
    private Vector3 lastPosition;
    private Vector3 velocity;

    private void Awake()
    {
        foreach (Transform t in GetComponentsInChildren<Transform>())
        {
            // Upper leg bones only: "Leg_1.L", not "Leg_1_low.L" or "Leg_1_low.L_end"
            if (!t.name.StartsWith("Leg_") || t.name.Contains("_low")) continue;
            if (t.childCount == 0 || t.GetChild(0).childCount == 0) continue;

            Leg leg = new Leg();
            leg.upper = t;
            leg.lower = t.GetChild(0);
            leg.tip = leg.lower.GetChild(0);
            leg.upperRest = leg.upper.localRotation;
            leg.lowerRest = leg.lower.localRotation;
            leg.upperLength = Vector3.Distance(leg.upper.position, leg.lower.position);
            leg.lowerLength = Vector3.Distance(leg.lower.position, leg.tip.position);
            leg.restLocal = transform.InverseTransformPoint(leg.tip.position);

            // Alternate groups: 1L 2R 3L 4R, then 1R 2L 3R 4L
            int number = t.name[4] - '0';
            int side = t.name.EndsWith("R") ? 1 : 0;
            leg.group = (number + side) % 2;

            legs.Add(leg);
        }

        if (legs.Count != 8)
            Debug.LogWarning($"SpiderLegs found {legs.Count} legs, expected 8", this);
    }

    private void OnEnable()
    {
        lastPosition = transform.position;
        velocity = Vector3.zero;

        foreach (Leg leg in legs)
        {
            leg.foot = FindGround(leg, Vector3.zero);
            leg.stepping = false;
        }
    }

    // LateUpdate so the spider has already moved this frame
    private void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;

        Vector3 rawVelocity = (transform.position - lastPosition) / Time.deltaTime;
        velocity = Vector3.Lerp(velocity, rawVelocity, 1f - Mathf.Exp(-15f * Time.deltaTime));
        lastPosition = transform.position;

        TryStartSteps();

        foreach (Leg leg in legs)
        {
            UpdateFoot(leg);
            SolveLeg(leg);
        }
    }

    // One group steps at a time, so half the feet are always planted
    private void TryStartSteps()
    {
        int neediestGroup = -1;
        float worst = 1f;

        foreach (Leg leg in legs)
        {
            if (leg.stepping) return;

            // When standing still, tidy up feet that are only slightly out of place
            bool moving = velocity.magnitude > leg.Length * 0.05f;
            float limit = leg.Length * stepDistance * (moving ? 1f : 0.3f);
            float need = DistanceFromHome(leg) / Mathf.Max(limit, 0.0001f);

            if (need > worst)
            {
                worst = need;
                neediestGroup = leg.group;
            }
        }

        if (neediestGroup < 0) return;

        foreach (Leg leg in legs)
        {
            if (leg.group != neediestGroup) continue;
            if (DistanceFromHome(leg) < leg.Length * stepDistance * 0.25f) continue;

            leg.stepping = true;
            leg.stepFrom = leg.foot;
            leg.timer = -Random.Range(0f, stagger);
        }
    }

    private float DistanceFromHome(Leg leg)
    {
        return Vector3.Distance(leg.foot, FindGround(leg, Vector3.zero));
    }

    private void UpdateFoot(Leg leg)
    {
        // Teleported or left far behind: snap instead of stretching
        Vector3 home = transform.TransformPoint(leg.restLocal);
        if (Vector3.Distance(leg.foot, home) > leg.Length * 2f)
        {
            leg.foot = FindGround(leg, Vector3.zero);
            leg.stepping = false;
            return;
        }

        if (!leg.stepping) return;

        leg.timer += Time.deltaTime;
        if (leg.timer <= 0f) return;

        float t = Mathf.Clamp01(leg.timer / Mathf.Max(stepDuration, 0.01f));

        // Land a bit ahead of home in the direction of travel
        Vector3 lead = Vector3.ClampMagnitude(velocity * stepDuration * 1.5f, leg.Length * stepDistance * 0.8f);
        Vector3 target = FindGround(leg, lead);

        leg.foot = Vector3.Lerp(leg.stepFrom, target, Mathf.SmoothStep(0f, 1f, t))
                 + transform.up * (Mathf.Sin(t * Mathf.PI) * stepHeight * leg.Length);

        if (t >= 1f)
        {
            leg.foot = target;
            leg.stepping = false;
        }
    }

    private Vector3 FindGround(Leg leg, Vector3 offset)
    {
        Vector3 home = transform.TransformPoint(leg.restLocal) + offset;
        Vector3 up = transform.up;
        Vector3 origin = home + up * (leg.Length * 0.5f);

        if (Physics.Raycast(origin, -up, out RaycastHit hit, leg.Length * 1.5f, groundMask, QueryTriggerInteraction.Ignore))
            return hit.point;

        return home;
    }

    // Two bone IK: work out where the knee goes, then aim both bones
    private void SolveLeg(Leg leg)
    {
        // Start from the rest pose every frame so twist never builds up
        leg.upper.localRotation = leg.upperRest;
        leg.lower.localRotation = leg.lowerRest;

        Vector3 hip = leg.upper.position;
        Vector3 toFoot = leg.foot - hip;
        if (toFoot.sqrMagnitude < 0.000001f) return;

        float a = leg.upperLength;
        float b = leg.lowerLength;
        float distance = Mathf.Clamp(toFoot.magnitude, Mathf.Abs(a - b) * 1.001f, (a + b) * 0.999f);
        Vector3 direction = toFoot.normalized;

        // Knees bend up, and slightly outward in case the foot is right under the hip
        Vector3 outward = Vector3.ProjectOnPlane(transform.TransformPoint(leg.restLocal) - hip, transform.up).normalized;
        Vector3 bend = Vector3.ProjectOnPlane(transform.up + outward * 0.3f, direction).normalized;

        float cos = Mathf.Clamp((a * a + distance * distance - b * b) / (2f * a * distance), -1f, 1f);
        float sin = Mathf.Sqrt(1f - cos * cos);
        Vector3 knee = hip + (direction * cos + bend * sin) * a;
        Vector3 foot = hip + direction * distance;

        leg.upper.rotation = Quaternion.FromToRotation(leg.lower.position - hip, knee - hip) * leg.upper.rotation;
        leg.lower.rotation = Quaternion.FromToRotation(leg.tip.position - leg.lower.position, foot - leg.lower.position) * leg.lower.rotation;
    }

    // Select the spider during Play: green = planted, yellow = stepping, white = where the foot wants to be
    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;

        foreach (Leg leg in legs)
        {
            float size = leg.Length * 0.04f;
            Gizmos.color = leg.stepping ? Color.yellow : Color.green;
            Gizmos.DrawSphere(leg.foot, size);
            Gizmos.color = Color.white;
            Gizmos.DrawWireSphere(FindGround(leg, Vector3.zero), size);
        }
    }
}