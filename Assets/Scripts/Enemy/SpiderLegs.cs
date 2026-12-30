using System.Collections.Generic;
using UnityEngine;

// Goes on the empty "Spider" parent, with the model as a child.
// Moves the legs, and makes the body react to them. Whatever moves this object (hand, NavMesh, wall climbing) is separate.
public class SpiderLegs : MonoBehaviour
{
    [Header("Ground")]
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Steps (distances are multiples of leg length, so they scale with the spider)")]
    [SerializeField] private float stepDistance = 0.35f;
    [SerializeField] private float stepHeight = 0.2f;
    [Tooltip("Slowest step. Steps get quicker on their own as the spider speeds up")]
    [SerializeField] private float stepDuration = 0.15f;
    [Tooltip("Random delay per leg in seconds, so a group doesn't lift in perfect sync")]
    [SerializeField] private float stagger = 0.04f;

    [Header("Body")]
    [Tooltip("How much the body lifts and rocks as legs step")]
    [SerializeField] private float bodyBob = 0.5f;
    [Tooltip("How much the body gets held back by its planted feet")]
    [SerializeField] private float bodySway = 0.25f;
    [Tooltip("How much the body tilts to match uneven ground. 1 = fully")]
    [SerializeField] private float bodyTilt = 1f;
    [Tooltip("Higher = snappier, lower = heavier")]
    [SerializeField] private float bodyResponse = 12f;

    [Header("Threat pose (before a lunge)")]
    [Tooltip("How high the front legs go up (multiple of leg length)")]
    [SerializeField] private float threatReach = 0.9f;
    [Tooltip("How far the front of the body tips up")]
    [SerializeField] private float threatTilt = 0.5f;
    [SerializeField] private float threatSpeed = 10f;

    [Header("Death")]
    [SerializeField] private float curlTime = 0.7f;
    [Tooltip("How much the legs twitch while it dies. 0 = none")]
    [SerializeField] private float deathTwitch = 0.35f;

    private class Leg
    {
        public Transform upper, lower, tip;
        public Quaternion upperRest, lowerRest;
        public float upperLength, lowerLength;
        public Vector3 restLocal;   // where the foot sits relative to the spider
        public int group;
        public bool front;
        public float twitchOffset;  // so dying legs don't all twitch together

        public Vector3 foot;        // current foot position in the world
        public float lift;          // how high the current step has raised the foot
        public Vector3 stepFrom;
        public bool stepping;
        public float timer;
        public float duration;

        public float Length => upperLength + lowerLength;
    }

    private readonly List<Leg> legs = new List<Leg>();
    private Vector3 lastPosition;
    private Vector3 velocity;
    private Vector3 lastForward;
    private float turnRate;      // radians per second

    public LayerMask GroundMask => groundMask;
    public float LegLength => legs.Count > 0 ? legs[0].Length : 1f;

    // True while falling: feet let go and trail instead of planting
    public bool Airborne { get; set; }
    // Dead, curled up and done twitching
    public bool IsSettled => curled && curlTimer > curlTime + 5f;

    // Drops the body for a moment, like landing hard. 1 = one leg length
    public void Impact(float amount)
    {
        bodyOffset.y -= amount * LegLength;
    }

    // Rears up with the front legs raised until told to stop
    public void Threaten(bool on)
    {
        threatening = on;
    }

    private bool threatening;
    private float threat;           // 0 = normal, 1 = fully reared up

    // Knocks the body away from a hit and makes a few feet scramble
    public void Jolt(Vector3 direction, float amount)
    {
        if (curled) return;
        bodyOffset += Quaternion.Inverse(transform.rotation) * direction.normalized * (amount * LegLength);
        bodySlope += new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * amount;

        if (Airborne) return;
        foreach (Leg leg in legs)
            if (!leg.stepping && Random.value < 0.4f) StartStep(leg);
    }

    // Legs pull in under the body and stay there
    public void Curl()
    {
        curled = true;
        curlTimer = 0f;
        Airborne = false;
        foreach (Leg leg in legs)
            leg.stepFrom = transform.InverseTransformPoint(leg.foot);
    }

    private bool curled;
    private float curlTimer;
    private float curl;             // 0 = normal, 1 = fully curled

    private Transform body;
    private Vector3 bodyRestPosition;     // relative to the spider
    private Quaternion bodyRestRotation;
    private Vector3 pivotLocal;           // middle of the hips, what the body tilts around
    private Vector3 bodyOffset;           // smoothed, in the spider's own axes
    private Vector2 bodySlope;            // smoothed, x = sideways, y = forward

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

            leg.front = number == 1;
            leg.twitchOffset = Random.Range(0f, 10f);
            legs.Add(leg);
        }

        if (legs.Count != 8)
            Debug.LogWarning($"SpiderLegs found {legs.Count} legs, expected 8", this);

        if (legs.Count == 0) return;

        body = legs[0].upper.parent;
        bodyRestPosition = transform.InverseTransformPoint(body.position);
        bodyRestRotation = Quaternion.Inverse(transform.rotation) * body.rotation;

        foreach (Leg leg in legs)
            pivotLocal += transform.InverseTransformPoint(leg.upper.position) / legs.Count;
    }

    private void OnEnable()
    {
        Replant();
    }

    // Call after teleporting: puts every foot straight down where it belongs
    public void Replant()
    {
        lastPosition = transform.position;
        velocity = Vector3.zero;
        lastForward = transform.forward;
        turnRate = 0f;
        bodyOffset = Vector3.zero;
        bodySlope = Vector2.zero;

        foreach (Leg leg in legs)
        {
            leg.foot = FindGround(leg, Vector3.zero);
            leg.lift = 0f;
            leg.stepping = false;
        }
    }

    // LateUpdate so the spider has already moved this frame
    private void LateUpdate()
    {
        if (Time.deltaTime <= 0f) return;

        Vector3 rawVelocity = (transform.position - lastPosition) / Time.deltaTime;
        float rawTurn = Vector3.Angle(lastForward, transform.forward) * Mathf.Deg2Rad / Time.deltaTime;
        float smooth = 1f - Mathf.Exp(-15f * Time.deltaTime);
        velocity = Vector3.Lerp(velocity, rawVelocity, smooth);
        turnRate = Mathf.Lerp(turnRate, rawTurn, smooth);
        lastPosition = transform.position;
        lastForward = transform.forward;

        threat = Mathf.Lerp(threat, threatening && !curled ? 1f : 0f, 1f - Mathf.Exp(-threatSpeed * Time.deltaTime));

        if (curled)
        {
            curlTimer += Time.deltaTime;
            curl = Mathf.SmoothStep(0f, 1f, curlTimer / Mathf.Max(curlTime, 0.01f));
        }

        if (!Airborne && !curled) TryStartSteps();

        // Order matters: feet, then body, then knees
        foreach (Leg leg in legs)
            UpdateFoot(leg);

        UpdateBody();

        foreach (Leg leg in legs)
            SolveLeg(leg);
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

            StartStep(leg);
        }
    }

    private void StartStep(Leg leg)
    {
        leg.stepping = true;
        leg.stepFrom = leg.foot;

        // Faster movement (or turning) needs quicker steps or the legs get left behind
        float footSpeed = velocity.magnitude + turnRate * leg.Length;
        float fastEnough = leg.Length * stepDistance * 0.6f / Mathf.Max(footSpeed, 0.01f);
        leg.duration = Mathf.Clamp(fastEnough, 0.05f, Mathf.Max(stepDuration, 0.05f));
        leg.timer = -Random.Range(0f, stagger) * leg.duration / Mathf.Max(stepDuration, 0.05f);
    }

    private float DistanceFromHome(Leg leg)
    {
        return Vector3.Distance(leg.foot, FindGround(leg, Vector3.zero));
    }

    // Feet tuck in under the belly, with a few kicks that die down
    private void CurlFoot(Leg leg)
    {
        Vector3 tucked = new Vector3(
            Mathf.Lerp(pivotLocal.x, leg.restLocal.x, 0.25f),
            Mathf.Lerp(leg.restLocal.y, pivotLocal.y, 0.3f),
            Mathf.Lerp(pivotLocal.z, leg.restLocal.z, 0.3f));

        float wave = Mathf.Max(0f, Mathf.Sin(curlTimer * 9f + leg.twitchOffset));
        float kick = wave * wave * wave * wave * deathTwitch * Mathf.Exp(-curlTimer * 0.8f);

        leg.foot = transform.TransformPoint(Vector3.Lerp(Vector3.Lerp(leg.stepFrom, tucked, curl), leg.restLocal, kick));
        leg.lift = 0f;
        leg.stepping = false;
    }

    private void UpdateFoot(Leg leg)
    {
        if (curled)
        {
            CurlFoot(leg);
            return;
        }

        if (Airborne)
        {
            Vector3 dangle = transform.TransformPoint(leg.restLocal) + transform.up * (leg.Length * 0.15f);
            leg.foot = Vector3.Lerp(leg.foot, dangle, 1f - Mathf.Exp(-20f * Time.deltaTime));
            leg.lift = 0f;
            leg.stepping = false;
            return;
        }

        // Teleported or left far behind: snap instead of stretching
        Vector3 home = transform.TransformPoint(leg.restLocal);
        if (Vector3.Distance(leg.foot, home) > leg.Length * 2f)
        {
            leg.foot = FindGround(leg, Vector3.zero);
            leg.lift = 0f;
            leg.stepping = false;
            return;
        }

        if (!leg.stepping) return;

        leg.timer += Time.deltaTime;
        if (leg.timer <= 0f) return;

        float t = Mathf.Clamp01(leg.timer / leg.duration);

        // Land a bit ahead of home in the direction of travel
        Vector3 lead = Vector3.ClampMagnitude(velocity * leg.duration * 1.5f, leg.Length * stepDistance * 0.8f);
        Vector3 target = FindGround(leg, lead);

        leg.lift = Mathf.Sin(t * Mathf.PI) * stepHeight * leg.Length;
        leg.foot = Vector3.Lerp(leg.stepFrom, target, Mathf.SmoothStep(0f, 1f, t)) + transform.up * leg.lift;

        if (t >= 1f)
        {
            leg.foot = target;
            leg.lift = 0f;
            leg.stepping = false;
        }
    }

    // Height, sway and tilt all come from where the feet are compared to the normal stance
    private void UpdateBody()
    {
        if (body == null) return;

        Quaternion toLocal = Quaternion.Inverse(transform.rotation);
        Vector3 center = Vector3.zero;
        Vector3 average = Vector3.zero;

        foreach (Leg leg in legs)
        {
            center += RestOffset(leg, toLocal) / legs.Count;
            average += FootOffset(leg, toLocal) / legs.Count;
        }

        // Slope of the ground under the feet, sideways and front to back
        float sideSum = 0f, sideTotal = 0f, frontSum = 0f, frontTotal = 0f;
        foreach (Leg leg in legs)
        {
            Vector3 rest = RestOffset(leg, toLocal) - center;
            float height = FootOffset(leg, toLocal).y - average.y;
            sideSum += rest.x * height;
            sideTotal += rest.x * rest.x;
            frontSum += rest.z * height;
            frontTotal += rest.z * rest.z;
        }

        Vector2 targetSlope = new Vector2(
            sideSum / Mathf.Max(sideTotal, 0.0001f),
            frontSum / Mathf.Max(frontTotal, 0.0001f)) * bodyTilt;
        Vector3 targetOffset = new Vector3(average.x * bodySway, average.y, average.z * bodySway);

        // Leans back and up, away from where the front feet were
        targetSlope.y += threat * threatTilt;
        targetOffset.z -= threat * 0.15f * LegLength;

        if (curled)     // nothing is standing on those feet anymore
        {
            targetSlope = Vector2.zero;
            targetOffset = Vector3.zero;
        }

        float blend = 1f - Mathf.Exp(-bodyResponse * Time.deltaTime);
        bodySlope = Vector2.Lerp(bodySlope, targetSlope, blend);
        bodyOffset = Vector3.Lerp(bodyOffset, targetOffset, blend);

        Vector3 normal = transform.rotation * new Vector3(-bodySlope.x, 1f, -bodySlope.y);
        Quaternion tilt = Quaternion.FromToRotation(transform.up, normal);

        Vector3 pivot = transform.TransformPoint(pivotLocal);
        Vector3 restPosition = transform.TransformPoint(bodyRestPosition);
        body.SetPositionAndRotation(
            pivot + tilt * (restPosition - pivot) + transform.rotation * bodyOffset,
            tilt * transform.rotation * bodyRestRotation);
    }

    private Vector3 RestOffset(Leg leg, Quaternion toLocal)
    {
        return toLocal * (transform.TransformPoint(leg.restLocal) - transform.position);
    }

    // How far the foot is from its normal spot, with the step lift scaled by bodyBob
    private Vector3 FootOffset(Leg leg, Quaternion toLocal)
    {
        Vector3 offset = toLocal * (leg.foot - transform.TransformPoint(leg.restLocal));
        offset.y -= leg.lift * (1f - bodyBob);
        return offset;
    }

    private Vector3 FindGround(Leg leg, Vector3 offset)
    {
        Vector3 home = transform.TransformPoint(leg.restLocal) + offset;
        Vector3 up = transform.up;
        Vector3 raise = up * (leg.Length * 0.5f);
        Vector3 origin = home + raise;

        // Wall between the body and the foot: brace against it instead of reaching through
        Vector3 middle = transform.position + raise;
        if (Physics.Raycast(middle, (origin - middle).normalized, out RaycastHit wall, Vector3.Distance(middle, origin), groundMask, QueryTriggerInteraction.Ignore))
            return wall.point;

        if (Physics.Raycast(origin, -up, out RaycastHit hit, leg.Length * 1.5f, groundMask, QueryTriggerInteraction.Ignore))
            return hit.point;

        // Nothing below, so the foot is past an edge: hook it around the side
        Vector3 below = home - up * (leg.Length * 0.25f);
        Vector3 inward = transform.position - up * (leg.Length * 0.25f) - below;
        if (Physics.Raycast(below, inward.normalized, out RaycastHit side, inward.magnitude, groundMask, QueryTriggerInteraction.Ignore))
            return side.point;

        return home;
    }

    // Two bone IK: work out where the knee goes, then aim both bones
    private void SolveLeg(Leg leg)
    {
        // Start from the rest pose every frame so twist never builds up
        leg.upper.localRotation = leg.upperRest;
        leg.lower.localRotation = leg.lowerRest;

        Vector3 hip = leg.upper.position;
        Vector3 footTarget = leg.foot;
        if (leg.front && threat > 0.001f)
        {
            // Raised legs tremble slightly
            float shake = Mathf.Sin(Time.time * 35f + leg.twitchOffset) * 0.03f;
            Vector3 raised = transform.TransformPoint(leg.restLocal) + transform.up * ((threatReach + shake) * leg.Length);
            footTarget = Vector3.Lerp(footTarget, raised, threat);
        }

        Vector3 toFoot = footTarget - hip;
        if (toFoot.sqrMagnitude < 0.000001f) return;

        float a = leg.upperLength;
        float b = leg.lowerLength;
        float distance = Mathf.Clamp(toFoot.magnitude, Mathf.Abs(a - b) * 1.001f, (a + b) * 0.999f);
        Vector3 direction = toFoot.normalized;

        // Knees bend up, and slightly outward in case the foot is right under the hip
        Vector3 outward = Vector3.ProjectOnPlane(transform.TransformPoint(leg.restLocal) - hip, transform.up).normalized;
        Vector3 bend = Vector3.ProjectOnPlane(transform.up * (1f - curl) + outward * (0.3f + 0.7f * curl), direction).normalized;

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