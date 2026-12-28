using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Only knows how to move. Something else decides where and when.
// MoveTo:  floor, using the NavMesh
// Roam:    crawls over anything, picking its own direction
// CrawlTo: crawls to a point on any surface, using the SpiderSurfaceMap
// Drop:    lets go of the ceiling
// Leap:    jumps from one surface to another
// Lunge:   quick jump along the floor
// Stagger, KnockOff and Die are for SpiderDamage
[RequireComponent(typeof(NavMeshAgent))]
public class SpiderMovement : MonoBehaviour
{
    [Header("Bursts (random between X and Y seconds)")]
    [SerializeField] private Vector2 burstTime = new Vector2(0.4f, 1.1f);
    [Tooltip("Set both to 0 for a steady chase")]
    [SerializeField] private Vector2 pauseTime = new Vector2(0.25f, 0.9f);
    [Tooltip("Each burst's speed is multiplied by a random number in this range")]
    [SerializeField] private Vector2 burstSpeedRange = new Vector2(0.8f, 1.2f);

    [Header("Watching (turning in place while paused)")]
    [Tooltip("Degrees per second. 0 = stays completely still")]
    [SerializeField] private float watchTurnSpeed = 140f;
    [Tooltip("How far off to the side the target gets before it turns to face it again")]
    [SerializeField] private float watchAngle = 15f;

    [Header("Movement")]
    [SerializeField] private float acceleration = 40f;
    [Tooltip("Degrees per second")]
    [SerializeField] private float turnSpeed = 300f;
    [SerializeField] private float arriveDistance = 0.4f;

    [Header("Crawling (distances are multiples of leg length)")]
    [Tooltip("How close to a wall or corner it gets before climbing onto it")]
    [SerializeField] private float cornerDistance = 0.5f;
    [Tooltip("Bumps lower than this are stepped over instead of climbed")]
    [SerializeField] private float stepOver = 0.25f;
    [Tooltip("Most it changes direction between bursts while roaming, in degrees")]
    [SerializeField] private float roamTurn = 60f;

    [Tooltip("0 = always takes the shortest route, 1 = varies it a lot")]
    [SerializeField] private float routeVariety = 0.5f;

    [Header("Other spiders")]
    [Tooltip("Steers away from others closer than this (multiple of leg length)")]
    [SerializeField] private float personalSpace = 2f;
    [Tooltip("How strongly. 0 = ignores them")]
    [SerializeField] private float avoidStrength = 4f;

    [Header("Dropping")]
    [SerializeField] private float dropGravity = 18f;
    [Tooltip("How fast it can shift sideways while falling, in m/s")]
    [SerializeField] private float dropSteer = 1.5f;
    [Tooltip("How far the body sinks on landing (multiple of leg length)")]
    [SerializeField] private float landingSquash = 0.3f;

    [Header("Death")]
    [Tooltip("How high the dead body rests off the floor (multiple of leg length). Raise it if it sinks in")]
    [SerializeField] private float corpseHeight = 0.2f;

    private NavMeshAgent agent;
    private SpiderLegs legs;
    private bool hasTarget;
    private Vector3 targetPoint;
    private float targetSpeed;
    private bool paused;
    private float stateTimer;
    private float burstSpeed = 1f;
    private bool turning;
    private bool warned;

    private bool crawling;
    private bool comingDown;        // told to use the floor while still on a wall or ceiling
    private float crawlSpeed;
    private Vector3 heading;        // where it wants to face, flat on the current surface

    // Going around a corner from one surface to the next
    private bool cornering;
    private float cornerProgress, cornerLength;
    private Vector3 cornerFrom, cornerBend, cornerTo;
    private Quaternion cornerFromRotation, cornerToRotation;

    // Following a route over the surface map
    private bool routing;
    private readonly List<Vector3> route = new List<Vector3>();
    private readonly List<Vector3> routeNormals = new List<Vector3>();
    private int routeIndex;
    private Vector3 routeGoal, routeGoalNormal;
    private float routeTime = -Mathf.Infinity;
    private float noProgressTimer;
    private float detourTimer;      // brief time to back off after being blocked

    private bool falling;
    private float fallSpeed, flipSpeed;
    private Vector3 fallCenter, fallAim;
    private float landingStun;
    private float staggerUntil = -Mathf.Infinity;
    private bool dead;

    private bool lunging;
    private bool leaping;
    private float leapTime;
    private Vector3 lungeOffset;
    private bool lungeTurns;
    private float lungeProgress, lungeTime, lungeHeight, normalOffset;

    private static readonly List<SpiderMovement> all = new List<SpiderMovement>();

    // What it turns to face while paused. Null = wherever it's going
    public Vector3? WatchTarget { get; set; }

    // Runs without the usual freezes between bursts
    public bool Urgent
    {
        get => urgent;
        set
        {
            if (value && !urgent && paused) stateTimer = 0f;
            urgent = value;
        }
    }
    private bool urgent;

    private void OnEnable()
    {
        all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    // Only use NavMesh baked for this spider's own agent type
    public NavMeshQueryFilter NavFilter => new NavMeshQueryFilter
    {
        agentTypeID = agent.agentTypeID,
        areaMask = agent.areaMask
    };

    public bool IsMoving => (hasTarget || crawling) && !paused;
    public bool IsCrawling => crawling;
    public bool IsFalling => falling;
    public bool IsClimbing => crawling && !falling && transform.up.y < 0.7f;
    public Vector3 BodyCenter => transform.position + transform.up * BodyHeight;
    public event System.Action Landed;
    public bool WasDropAttack { get; private set; }     // last fall was on purpose, not shot down
    public bool IsLunging => lunging;
    public bool IsLeaping => leaping;
    public bool IsStaggered => Time.time < staggerUntil;
    public bool IsOnCeiling => crawling && !cornering && !falling && !leaping && transform.up.y < -0.7f;
    public bool IsOnFloor => !leaping && !cornering && !falling && transform.up.y > 0.7f;
    public bool HasArrived { get; private set; } = true;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        legs = GetComponent<SpiderLegs>();
        agent.updateRotation = false;   // we turn it ourselves
        agent.stoppingDistance = 0f;
    }

    // Works out what it was placed on: NavMesh floor, or any other surface nearby
    private void Start()
    {
        agent.avoidancePriority = Random.Range(30, 70);     // so two agents don't both wait for each other
        if (crawling || dead) return;

        if (transform.up.y > 0.7f && NavMesh.SamplePosition(transform.position, out NavMeshHit floor, 0.5f, NavFilter))
        {
            if (!agent.enabled)
            {
                agent.enabled = true;
                agent.Warp(floor.position);
            }
            return;
        }

        agent.enabled = false;
        if (!FindSurface(out RaycastHit surface))
        {
            Debug.LogWarning($"{name} has no surface close enough to hold onto", gameObject);
            return;
        }

        Vector3 facing = Vector3.ProjectOnPlane(transform.forward, surface.normal);
        if (facing.sqrMagnitude < 0.01f) facing = Vector3.ProjectOnPlane(transform.up, surface.normal);
        transform.SetPositionAndRotation(surface.point, Quaternion.LookRotation(facing, surface.normal));
        legs.Replant();

        EnterCrawl();
        crawlSpeed = 0f;
    }

    // Under its feet first, then the closest thing in any direction
    private bool FindSurface(out RaycastHit best)
    {
        float reach = legs.LegLength;
        if (Cast(transform.position + transform.up * (reach * 0.5f), -transform.up, reach, out best)) return true;

        bool found = false;
        float closest = 3f;
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                for (int z = -1; z <= 1; z++)
                {
                    if (x == 0 && y == 0 && z == 0) continue;
                    Vector3 direction = new Vector3(x, y, z).normalized;
                    if (!Cast(transform.position, direction, closest, out RaycastHit hit)) continue;
                    closest = hit.distance;
                    best = hit;
                    found = true;
                }
        return found;
    }

    // Safe to call every frame with a moving target.
    // If it's up on a wall or ceiling, it climbs down first.
    public void MoveTo(Vector3 point, float speed)
    {
        if (dead || lunging || leaping) return;

        if (crawling)
        {
            HasArrived = false;
            crawlSpeed = speed;
            comingDown = true;
            routing = false;
            targetPoint = point;
            if (!IsOnFloor || !LeaveCrawl()) return;
        }

        if (!Ready()) return;

        targetSpeed = speed;

        if (!hasTarget)
        {
            hasTarget = true;
            StartBurst();
        }
        else if ((point - targetPoint).sqrMagnitude < 0.04f)
        {
            return;     // target barely moved, keep the current path
        }

        targetPoint = point;
        HasArrived = false;
        agent.SetDestination(point);
    }

    // Crawl over any surface, picking its own direction. Safe to call every frame.
    public void Roam(float speed)
    {
        if (dead || lunging || leaping) return;

        crawlSpeed = speed;
        comingDown = false;
        routing = false;
        if (!crawling) EnterCrawl();
    }

    // Crawl to a point on any surface. Safe to call every frame with a moving target.
    // Returns false if there's no map here or no way to get there.
    public bool CrawlTo(Vector3 point, Vector3 normal, float speed)
    {
        if (falling || dead || lunging || leaping) return true;

        bool sameGoal = routing && Vector3.Distance(point, routeGoal) < 0.75f && Vector3.Dot(normal, routeGoalNormal) > 0.7f;
        bool tooSoon = routing && Time.time - routeTime < 0.5f;
        if (!sameGoal && !tooSoon && !cornering)
        {
            routeGoal = point;
            routeGoalNormal = normal;
            if (!FindRoute()) return false;
        }

        crawlSpeed = speed;
        comingDown = false;
        if (!crawling) EnterCrawl();
        return true;
    }

    // Let go and fall, drifting toward aim on the way down. Lands right way up.
    public void Drop(Vector3 aim)
    {
        if (!crawling || falling || dead) return;
        landingStun = 0f;
        WasDropAttack = true;
        StartFall(aim, 0f, Vector3.up);
        legs.Airborne = true;
    }

    // Shot off a wall or ceiling
    public void KnockOff(float stun)
    {
        if (!crawling || falling || dead) return;
        Vector3 away = transform.position + transform.up;
        Drop(away);
        WasDropAttack = false;
        landingStun = stun;
    }

    // Needs to be on the NavMesh. If it's crawling along the floor, this gets it back on
    public bool CanLunge(Vector3 target)
    {
        if (dead || falling || lunging || leaping) return false;
        if (crawling)
        {
            targetPoint = target;
            if (!IsOnFloor || !LeaveCrawl()) return false;
        }
        return Ready();
    }

    public void Lunge(Vector3 offset, float time, float height, bool turnToFace = true)
    {
        if (dead || falling || lunging || crawling || !Ready()) return;
        hasTarget = false;
        Freeze();
        lunging = true;
        lungeOffset = offset;
        lungeTurns = turnToFace;
        lungeProgress = 0f;
        lungeTime = Mathf.Max(time, 0.05f);
        lungeHeight = height;
        normalOffset = agent.baseOffset;
        legs.Airborne = true;
    }

    private void UpdateLunge()
    {
        float step = Mathf.Min(Time.deltaTime / lungeTime, 1f - lungeProgress);
        lungeProgress += step;

        // The agent keeps it from jumping through walls
        agent.Move(lungeOffset * step);
        agent.baseOffset = normalOffset + Mathf.Sin(lungeProgress * Mathf.PI) * lungeHeight;

        if (lungeTurns && lungeOffset.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(lungeOffset), turnSpeed * 2f * Time.deltaTime);

        if (lungeProgress < 0.9999f) return;
        lunging = false;
        agent.baseOffset = normalOffset;
        legs.Airborne = false;
        legs.Impact(landingSquash * 0.5f);
    }

    // Jump to a point on any other surface
    public void Leap(Vector3 point, Vector3 normal)
    {
        if (dead || falling || lunging || leaping) return;
        if (!crawling) EnterCrawl();

        leaping = true;
        routing = false;
        cornering = false;
        comingDown = false;
        HasArrived = false;
        crawlSpeed = 0f;

        cornerFrom = transform.position;
        cornerTo = point;
        float distance = Vector3.Distance(cornerFrom, cornerTo);
        cornerBend = (cornerFrom + cornerTo) * 0.5f + (transform.up + normal) * (distance * 0.2f);
        cornerProgress = 0f;
        leapTime = Mathf.Clamp(distance / 8f, 0.25f, 0.7f);

        Vector3 facing = Vector3.ProjectOnPlane(cornerTo - cornerFrom, normal);
        if (facing.sqrMagnitude < 0.01f) facing = Vector3.ProjectOnPlane(transform.up, normal);
        if (facing.sqrMagnitude < 0.01f) facing = Vector3.ProjectOnPlane(transform.forward, normal);
        cornerFromRotation = transform.rotation;
        cornerToRotation = Quaternion.LookRotation(facing, normal);
        legs.Airborne = true;
    }

    private void UpdateLeap()
    {
        cornerProgress = Mathf.Clamp01(cornerProgress + Time.deltaTime / leapTime);
        float t = cornerProgress;
        Vector3 a = Vector3.Lerp(cornerFrom, cornerBend, t);
        Vector3 b = Vector3.Lerp(cornerBend, cornerTo, t);
        transform.SetPositionAndRotation(Vector3.Lerp(a, b, t),
            Quaternion.Slerp(cornerFromRotation, cornerToRotation, Mathf.SmoothStep(0f, 1f, t)));

        if (t < 1f) return;
        leaping = false;
        heading = transform.forward;
        legs.Airborne = false;
        legs.Impact(landingSquash);
    }

    // Straight there, no jump. Only when nobody's looking
    public void Teleport(Vector3 point, Vector3 normal)
    {
        if (dead || falling || lunging || leaping) return;
        if (!crawling) EnterCrawl();
        routing = false;
        cornering = false;
        Vector3 facing = Vector3.ProjectOnPlane(transform.forward, normal);
        if (facing.sqrMagnitude < 0.01f) facing = Vector3.ProjectOnPlane(transform.up, normal);
        transform.SetPositionAndRotation(point, Quaternion.LookRotation(facing, normal));
        heading = transform.forward;
        legs.Replant();
    }

    // Stops dead for a moment
    public void Stagger(float seconds)
    {
        if (dead) return;
        staggerUntil = Mathf.Max(staggerUntil, Time.time + seconds);
        if (falling || (!crawling && !hasTarget)) return;
        paused = true;
        stateTimer = seconds;
        if (!crawling && Ready()) Freeze();
    }

    // Ends up on its back wherever it lands, legs curled
    public void Die()
    {
        if (dead) return;
        if (!crawling) EnterCrawl();
        dead = true;
        lunging = false;
        WasDropAttack = false;

        // On the floor it kicks itself over. Anywhere else it just lets go
        if (falling)
        {
            fallUp = Vector3.down;
            flipSpeed = 500f;
        }
        else
        {
            bool onFloor = transform.up.y > 0.7f;
            StartFall(transform.position + (onFloor ? Vector3.zero : transform.up), onFloor ? 3f : 0f, Vector3.down);
        }
        legs.Curl();
    }

    private Vector3 fallUp = Vector3.up;     // which way up it should land

    private void StartFall(Vector3 aim, float hop, Vector3 landUp)
    {
        fallUp = landUp;
        leaping = false;
        falling = true;
        routing = false;
        cornering = false;
        comingDown = false;
        HasArrived = false;
        fallSpeed = -hop;
        fallAim = aim;
        fallCenter = BodyCenter;

        // Time the flip so it's upright just before it lands
        float height = Cast(fallCenter, Vector3.down, 50f, out RaycastHit ground) ? ground.distance : 3f;
        float time = hop > 0f ? 2f * hop / dropGravity : Mathf.Sqrt(2f * Mathf.Max(height, 0.2f) / dropGravity);
        flipSpeed = Vector3.Angle(transform.up, landUp) / (time * 0.8f);
    }

    private float BodyHeight => legs.LegLength * 0.3f;

    private void EnterCrawl()
    {
        hasTarget = false;
        HasArrived = false;
        if (agent.enabled && agent.isOnNavMesh) Freeze();
        agent.enabled = false;

        crawling = true;
        cornering = false;
        heading = transform.forward;
        StartBurst();
    }

    // While crawling, this holds it wherever it is, including on the ceiling
    public void Stop()
    {
        hasTarget = false;
        if (crawling)
        {
            crawlSpeed = 0f;
            return;
        }
        if (Ready()) Freeze();
    }

    private void Update()
    {
        if (dead && !falling) return;

        if (lunging)
        {
            UpdateLunge();
            return;
        }

        if (crawling)
        {
            Crawl();
            return;
        }

        if (!hasTarget || !Ready()) return;

        if (!agent.pathPending && agent.remainingDistance <= arriveDistance)
        {
            HasArrived = true;
            Stop();
            return;
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            if (paused) StartBurst();
            else StartPause();
        }

        if (!paused) Move();
        else if (Time.time >= staggerUntil) Watch(WatchTarget ?? targetPoint);
    }

    // Turns in place toward a point, then holds still until it's too far off to the side.
    // Call every frame while stopped to keep watching something.
    public void Watch(Vector3 point)
    {
        Vector3 direction = point - transform.position;
        direction = Vector3.ProjectOnPlane(direction, transform.up);
        if (cornering || leaping || falling || dead || direction.sqrMagnitude < 0.0001f) return;

        float angle = Vector3.Angle(transform.forward, direction);
        if (angle > watchAngle) turning = true;
        else if (angle < 2f) turning = false;

        if (turning)
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(direction, transform.up), watchTurnSpeed * Time.deltaTime);
    }

    private void StartBurst()
    {
        if (Time.time < staggerUntil)
        {
            paused = true;
            stateTimer = staggerUntil - Time.time;
            if (!crawling && Ready()) Freeze();
            return;
        }

        paused = false;
        stateTimer = Random.Range(burstTime.x, burstTime.y);
        burstSpeed = Random.Range(burstSpeedRange.x, burstSpeedRange.y);

        if (crawling && !routing) TurnHeading(Random.Range(-roamTurn, roamTurn));
        else if (!crawling) agent.isStopped = false;
    }

    private void StartPause()
    {
        float length = Random.Range(pauseTime.x, pauseTime.y);
        if (length <= 0f || urgent)
        {
            StartBurst();
            return;
        }

        paused = true;
        stateTimer = length;
        if (!crawling) Freeze();
    }

    private void Freeze()
    {
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
    }

    private void Move()
    {
        agent.acceleration = acceleration;

        Vector3 direction = agent.steeringTarget - transform.position;
        direction.y = 0f;
        float facing = 1f;

        if (direction.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, turnSpeed * Time.deltaTime);

            // Turn on the spot first, then run, so it doesn't slide sideways
            facing = Mathf.InverseLerp(75f, 20f, Vector3.Angle(transform.forward, direction));
        }

        agent.speed = targetSpeed * burstSpeed * facing;
    }

    // ---- Crawling ----

    private void Crawl()
    {
        if (falling)
        {
            Fall();
            return;
        }

        if (leaping)
        {
            UpdateLeap();
            return;
        }

        if (crawlSpeed <= 0f) return;

        // Climbed down, so carry on along the NavMesh
        if (comingDown && IsOnFloor && LeaveCrawl())
        {
            MoveTo(targetPoint, crawlSpeed);
            return;
        }

        stateTimer -= Time.deltaTime;
        if (stateTimer <= 0f)
        {
            if (paused) StartBurst();
            else StartPause();
        }
        if (paused) return;

        float distance = crawlSpeed * burstSpeed * Time.deltaTime;

        if (cornering)
        {
            Corner(distance);
            return;
        }

        Vector3 up = transform.up;

        // On a wall and wanted on the floor: head down. On the ceiling, keep going until it meets a wall.
        if (comingDown && Mathf.Abs(up.y) < 0.7f) heading = Vector3.down;

        if (routing && !FollowRoute()) return;

        heading = Vector3.ProjectOnPlane(heading, up);
        if (heading.sqrMagnitude < 0.0001f) heading = transform.forward;
        heading = heading.normalized;
        Vector3 facing = AvoidOthers(heading);

        transform.rotation = Quaternion.RotateTowards(transform.rotation,
            Quaternion.LookRotation(facing, up), turnSpeed * Time.deltaTime);

        distance *= Mathf.InverseLerp(75f, 20f, Vector3.Angle(transform.forward, facing));
        if (distance <= 0f) return;

        if (WallAhead()) return;
        FollowSurface(distance);
    }

    // Bends the direction away from other spiders on the same surface
    private Vector3 AvoidOthers(Vector3 direction)
    {
        Vector3 up = transform.up;
        float space = personalSpace * legs.LegLength;
        Vector3 push = Vector3.zero;

        foreach (SpiderMovement other in all)
        {
            if (other == this || other.dead || other.falling) continue;
            Vector3 away = transform.position - other.transform.position;
            float distance = away.magnitude;
            if (distance >= space || Vector3.Dot(up, other.transform.up) < 0.5f) continue;

            away = distance > 0.01f ? away / distance : transform.right;
            // The sideways part makes two of them meeting head on both pass on the same side
            push += (away + Vector3.Cross(up, away) * 0.5f) * (1f - distance / space);
        }

        Vector3 result = Vector3.ProjectOnPlane(direction + push * avoidStrength, up);
        return result.sqrMagnitude > 0.01f ? result.normalized : direction;
    }

    // Is another living spider within this many personal spaces?
    public bool IsCrowded(float amount)
    {
        return IsCrowdedAt(transform.position, amount);
    }

    public bool IsCrowdedAt(Vector3 position, float amount)
    {
        float space = personalSpace * legs.LegLength * amount;
        foreach (SpiderMovement other in all)
            if (other != this && !other.dead && Vector3.Distance(position, other.transform.position) < space) return true;
        return false;
    }

    // Returns true if it started climbing or had to turn away
    private bool WallAhead()
    {
        Vector3 up = transform.up;
        Vector3 forward = transform.forward;
        float reach = cornerDistance * legs.LegLength;
        float height = stepOver * legs.LegLength;

        if (!Cast(transform.position + up * height, forward, reach * 3f, out RaycastHit wall)) return false;
        if (Vector3.Angle(up, wall.normal) < 40f) return false;     // just a slope, walk up it

        float gap = Vector3.Dot(transform.position - wall.point, wall.normal);
        if (gap > reach) return false;

        // Land on the wall as far up as the corner is away
        float climb = Mathf.Max(gap, reach);
        Vector3 corner = transform.position - wall.normal * gap;
        Vector3 landing = corner + up * climb;

        bool blocked = Cast(corner + wall.normal * height + up * 0.01f, up, climb + height, out _);
        if (blocked || !StartCorner(landing, wall.normal, corner))
            TurnAway();
        return true;
    }

    private void FollowSurface(float distance)
    {
        Vector3 up = transform.up;
        Vector3 forward = transform.forward;
        float reach = cornerDistance * legs.LegLength;
        float height = stepOver * legs.LegLength;
        Vector3 next = transform.position + forward * distance;

        if (Cast(next + up * height, -up, height * 2f, out RaycastHit ground))
        {
            // Ease up and down small bumps rather than snapping
            float rise = Vector3.Dot(ground.point - next, up);
            float maxRise = Mathf.Max(distance, crawlSpeed * Time.deltaTime);
            transform.position = next + up * Mathf.Clamp(rise, -maxRise, maxRise);

            if (Vector3.Angle(up, ground.normal) < 60f)
            {
                Quaternion match = Quaternion.FromToRotation(up, ground.normal) * transform.rotation;
                transform.rotation = Quaternion.RotateTowards(transform.rotation, match, turnSpeed * Time.deltaTime);
            }
            return;
        }

        // Ran out of surface: look back under the edge for a side to climb onto
        Vector3 under = next + forward * height - up * height;
        if (Cast(under, -forward, height + reach, out RaycastHit side))
        {
            Vector3 edge = side.point + up * height;
            bool blocked = Cast(edge + side.normal * height, -up, reach + height, out _);
            if (!blocked && StartCorner(edge - up * reach, side.normal, edge)) return;
        }

        TurnAway();
    }

    // Only starts if there's actually surface to land on
    private bool StartCorner(Vector3 landing, Vector3 normal, Vector3 bend)
    {
        float height = stepOver * legs.LegLength;
        if (!Cast(landing + normal * height, -normal, height * 2f, out RaycastHit hit)) return false;

        cornering = true;
        cornerProgress = 0f;
        cornerFrom = transform.position;
        cornerTo = hit.point;
        cornerBend = Vector3.Lerp(bend, (cornerFrom + cornerTo) * 0.5f, 0.5f);
        cornerLength = Mathf.Max(Vector3.Distance(cornerFrom, cornerTo) * 1.3f, 0.01f);

        Quaternion roll = Quaternion.FromToRotation(transform.up, hit.normal);
        cornerFromRotation = transform.rotation;
        cornerToRotation = roll * transform.rotation;
        heading = roll * transform.forward;
        return true;
    }

    private void Corner(float distance)
    {
        cornerProgress = Mathf.Clamp01(cornerProgress + distance / cornerLength);
        float t = cornerProgress;

        Vector3 a = Vector3.Lerp(cornerFrom, cornerBend, t);
        Vector3 b = Vector3.Lerp(cornerBend, cornerTo, t);
        transform.SetPositionAndRotation(Vector3.Lerp(a, b, t),
            Quaternion.Slerp(cornerFromRotation, cornerToRotation, Mathf.SmoothStep(0f, 1f, t)));

        if (t >= 1f) cornering = false;
    }

    private void TurnHeading(float degrees)
    {
        if (!cornering) heading = Quaternion.AngleAxis(degrees, transform.up) * heading;
    }

    private void TurnAway()
    {
        heading = Quaternion.AngleAxis(Random.Range(110f, 250f), transform.up) * transform.forward;
        if (routing) RouteBlocked();
    }

    // ---- Routes ----

    private bool FindRoute()
    {
        SpiderSurfaceMap map = SpiderSurfaceMap.At(transform.position);
        routing = map != null && map.FindPath(transform.position, transform.up, routeGoal, routeGoalNormal,
            routeVariety, route, routeNormals);
        routeIndex = 0;
        routeTime = Time.time;
        noProgressTimer = 0f;
        HasArrived = false;
        return routing;
    }

    // That way didn't work: avoid it from now on and look for another
    private void RouteBlocked()
    {
        SpiderSurfaceMap map = SpiderSurfaceMap.At(transform.position);
        // Another spider in the way isn't the map's fault
        if (map != null && routeIndex < route.Count && !IsCrowded(1f)) map.Discourage(route[routeIndex], routeNormals[routeIndex]);
        if (map != null) map.Rescan();      // maybe something moved
        FindRoute();
        detourTimer = 0.4f;
    }

    // Points heading at the next bit of the route. Returns false once it's there
    private bool FollowRoute()
    {
        Vector3 up = transform.up;
        SpiderSurfaceMap map = SpiderSurfaceMap.At(transform.position);
        float reach = cornerDistance * legs.LegLength + (map != null ? map.Spacing : 0.6f) * 0.5f;

        // Skip everything it has already got close to on this surface
        int reached = -1;
        for (int i = routeIndex; i < Mathf.Min(routeIndex + 5, route.Count); i++)
        {
            float limit = i == route.Count - 1 ? reach * 0.5f : reach;
            if (Vector3.Dot(routeNormals[i], up) > 0.7f && Vector3.Distance(route[i], transform.position) < limit) reached = i;
        }

        if (reached >= 0)
        {
            routeIndex = reached + 1;
            noProgressTimer = 0f;
        }

        if (routeIndex >= route.Count)
        {
            HasArrived = true;
            return false;
        }

        noProgressTimer += Time.deltaTime;
        if (noProgressTimer > 2.5f)
        {
            RouteBlocked();
            if (!routing) return false;
        }

        detourTimer -= Time.deltaTime;
        if (detourTimer > 0f) return true;

        Vector3 point = route[routeIndex];
        Vector3 normal = routeNormals[routeIndex];

        if (Vector3.Dot(normal, up) > 0.77f)
        {
            // Same surface: aim a bit further ahead to smooth out zigzags
            Vector3 lift = up * (stepOver * legs.LegLength);
            for (int i = routeIndex + 1; i < Mathf.Min(routeIndex + 3, route.Count); i++)
            {
                Vector3 offset = route[i] - transform.position;
                if (Vector3.Dot(routeNormals[i], up) < 0.9f || Mathf.Abs(Vector3.Dot(offset, up)) > 0.2f) break;
                if (Cast(transform.position + lift, offset.normalized, offset.magnitude, out _)) break;
                point = route[i];
            }
        }
        else
        {
            // Next surface: aim through the wall, or out past the edge, so it commits to the corner
            float side = Vector3.Dot(point - transform.position, up) > 0f ? -1f : 1f;
            point += normal * (side * legs.LegLength);
        }

        Vector3 direction = Vector3.ProjectOnPlane(point - transform.position, up);
        if (direction.sqrMagnitude > 0.0001f) heading = direction;
        return true;
    }

    // ---- Falling ----

    private void Fall()
    {
        fallSpeed += dropGravity * Time.deltaTime;
        float step = fallSpeed * Time.deltaTime;

        // Works from the middle of the body, so the flip doesn't swing it into the ceiling
        Vector3 drift = Vector3.ProjectOnPlane(fallAim - fallCenter, Vector3.up);
        drift = Vector3.ClampMagnitude(drift, dropSteer * Time.deltaTime);
        if (drift.sqrMagnitude > 0f && !Cast(fallCenter, drift.normalized, BodyHeight * 2f, out _)) fallCenter += drift;

        // Always look a bit below the body for the floor, however low the corpse is set to rest
        float restHeight = dead ? Mathf.Max(corpseHeight, 0.1f) * legs.LegLength : BodyHeight;
        if (fallSpeed > 0f && Cast(fallCenter, Vector3.down, step + restHeight, out RaycastHit ground))
        {
            Land(ground.point);
            return;
        }

        fallCenter += Vector3.down * step;

        Quaternion rotation = Quaternion.RotateTowards(transform.rotation, LandRotation(), flipSpeed * Time.deltaTime);

        transform.SetPositionAndRotation(fallCenter - rotation * Vector3.up * BodyHeight, rotation);
    }

    private void Land(Vector3 point)
    {
        falling = false;

        if (dead)
        {
            Vector3 center = point + Vector3.up * (corpseHeight * legs.LegLength);
            transform.SetPositionAndRotation(center + Vector3.up * BodyHeight, LandRotation());
            Landed?.Invoke();
            return;
        }

        transform.SetPositionAndRotation(point, LandRotation());
        heading = transform.forward;
        crawlSpeed = 0f;
        legs.Airborne = false;
        legs.Impact(landingSquash);
        if (landingStun > 0f) Stagger(landingStun);
        landingStun = 0f;
        Landed?.Invoke();
    }

    private Quaternion LandRotation()
    {
        Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (flat.sqrMagnitude < 0.01f) flat = Vector3.ProjectOnPlane(transform.right, Vector3.up);
        return Quaternion.LookRotation(flat, fallUp);
    }

    private void OnDrawGizmosSelected()
    {
        if (!routing) return;
        Gizmos.color = Color.magenta;
        for (int i = Mathf.Max(routeIndex, 1); i < route.Count; i++)
            Gizmos.DrawLine(route[i - 1] + routeNormals[i - 1] * 0.1f, route[i] + routeNormals[i] * 0.1f);
    }

    // Back onto the NavMesh, if there is one here that leads to the target.
    // Otherwise (on top of a crate, say) it keeps crawling.
    private bool LeaveCrawl()
    {
        if (!NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 0.4f, NavFilter)) return false;
        if (!NavMesh.SamplePosition(targetPoint, out NavMeshHit goal, 2f, NavFilter)) return false;

        NavMeshPath path = new NavMeshPath();
        NavMesh.CalculatePath(hit.position, goal.position, NavFilter, path);
        if (path.status != NavMeshPathStatus.PathComplete) return false;

        Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        transform.rotation = Quaternion.LookRotation(flat, Vector3.up);
        crawling = false;
        comingDown = false;
        agent.enabled = true;
        agent.Warp(hit.position);
        return true;
    }

    private bool Cast(Vector3 origin, Vector3 direction, float length, out RaycastHit hit)
    {
        return Physics.Raycast(origin, direction, out hit, length, legs.GroundMask, QueryTriggerInteraction.Ignore);
    }

    private bool Ready()
    {
        if (agent.enabled && agent.isOnNavMesh) return true;

        if (!warned)
        {
            warned = true;
            Debug.LogWarning($"{name} isn't on a NavMesh, so it can't move", gameObject);
        }
        return false;
    }
    // Knocked away by the player. stun 0 = just a nudge
    public void ShoveBack(Vector3 offset, float time, float height, float stun)
    {
        if (dead || falling) return;

        if (lunging)
        {
            // Swatted out of the air: comes down from its current height, going the other way
            lungeHeight = Mathf.Sin(lungeProgress * Mathf.PI) * lungeHeight;
            lungeProgress = 0.5f;
            lungeOffset = offset * 2f;                  // only half the jump is left
            lungeTime = Mathf.Max(time, 0.05f) * 2f;
            lungeTurns = false;
        }
        else if (!IsClimbing && CanLunge(transform.position + offset))
        {
            Lunge(offset, time, height, false);
        }
        else if (crawling && stun > 0f)
        {
            // On a wall, shelf or crate: falls off
            Drop(transform.position + transform.up * 0.5f + offset);
            WasDropAttack = false;                      // so landing doesn't hurt the player
            landingStun = stun;
        }

        if (stun > 0f) Stagger(stun);
    }
}