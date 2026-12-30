using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Decides what the spider does: roam, notice the player, investigate, hunt.
// SpiderMovement does the moving and SpiderAttack does the hurting.
[RequireComponent(typeof(SpiderMovement))]
public class SpiderBrain : MonoBehaviour, IShoveable
{
    public enum State { Roam, Suspicious, Investigate, Hunt, Retreat }
    private enum Plan { Rush, Climb, HangThere, Fall, Recover }

    [Header("Shown for testing, don't edit")]
    [SerializeField] private State state = State.Roam;
    [SerializeField, Range(0f, 1f)] private float awareness;

    [Header("Speeds")]
    [SerializeField] private float roamSpeed = 2f;
    [SerializeField] private float investigateSpeed = 2.5f;
    [SerializeField] private float huntSpeed = 4f;

    [Header("Roaming")]
    [Tooltip("Random rest at each place it wanders to, in seconds")]
    [SerializeField] private Vector2 restTime = new Vector2(1f, 5f);

    [Header("Sight (blocked by SpiderLegs' Ground Mask layers)")]
    [SerializeField] private float sightRange = 12f;
    [Tooltip("Full width of its view. On walls and ceilings it also looks down into the room")]
    [SerializeField] private float viewAngle = 150f;
    [Tooltip("Senses the player in any direction this close")]
    [SerializeField] private float senseRange = 2.5f;
    [SerializeField] private float playerAimHeight = 1f;

    [Header("Awareness")]
    [Tooltip("Gained per second at medium range")]
    [SerializeField] private float gainRate = 0.6f;
    [SerializeField] private float closeBoost = 4f;
    [SerializeField] private float farMultiplier = 0.5f;
    [SerializeField] private float crouchMultiplier = 0.5f;
    [SerializeField] private float decayRate = 0.3f;
    [Tooltip("Stops and stares once awareness passes this")]
    [SerializeField] private float suspiciousAt = 0.3f;

    [Header("Losing the player")]
    [Tooltip("Still knows where the player is for this long after losing sight")]
    [SerializeField] private float trackTime = 1.5f;
    [Tooltip("Gives up hunting after this long without seeing them")]
    [SerializeField] private float loseTime = 5f;
    [SerializeField] private float searchTime = 5f;

    [Header("Hunting")]
    [Tooltip("Chance to climb for a drop instead of rushing, each time it picks")]
    [SerializeField, Range(0f, 1f)] private float dropChance = 0.5f;
    [Tooltip("How long it rushes before picking again")]
    [SerializeField] private Vector2 rushTime = new Vector2(5f, 9f);
    [SerializeField] private float stopDistance = 1.8f;
    [SerializeField] private float dropRange = 1f;
    [Tooltip("Seconds of climbing before it settles for dropping from farther away")]
    [SerializeField] private float patience = 8f;
    [SerializeField] private float dropDelay = 0.5f;
    [SerializeField] private float landDistance = 1f;
    [SerializeField] private float landRecover = 0.6f;

    [Header("Hunting in a group")]
    [Tooltip("Widest gap it tries to keep between spiders around the player, in degrees")]
    [SerializeField] private float spreadAngle = 70f;
    [Tooltip("How far out it circles while getting to its side")]
    [SerializeField] private float flankRadius = 4f;
    [Tooltip("Gives up circling and goes straight in after this long")]
    [SerializeField] private float flankTime = 4f;
    [Tooltip("Most spiders climbing for a drop at the same time")]
    [SerializeField] private int maxClimbers = 2;

    [Header("Approach")]
    [Tooltip("How far it angles side to side while rushing, in degrees. 0 = straight")]
    [SerializeField] private float zigzag = 20f;
    [Tooltip("Same, but for a few seconds after being shot")]
    [SerializeField] private float zigzagHurt = 50f;
    [SerializeField] private Vector2 zigzagTime = new Vector2(0.4f, 1f);

    [Header("Dodging (on the floor, after being hit)")]
    [SerializeField, Range(0f, 1f)] private float dodgeChance = 0.7f;
    [SerializeField] private float dodgeDistance = 1.8f;
    [SerializeField] private float dodgeCooldown = 2f;

    [Header("Retreating")]
    [Tooltip("Runs and hides after taking this much damage. 0 = never")]
    [SerializeField] private int retreatDamage = 50;
    [Tooltip("Most times it will run away in its life")]
    [SerializeField] private int maxRetreats = 2;
    [SerializeField] private float retreatSpeed = 5.5f;
    [Tooltip("Stays hidden this long before coming back")]
    [SerializeField] private Vector2 hideTime = new Vector2(3f, 7f);
    [Tooltip("Attacks if the player finds it and is this close")]
    [SerializeField] private float corneredRange = 4f;

    [Header("Shoved")]
    [SerializeField] private float shoveStun = 1.2f;
    [Tooltip("After the stun, shoves only nudge it for this long")]
    [SerializeField] private float shoveImmuneTime = 2f;
    [Tooltip("Multiplies the knockback, since spiders are lighter")]
    [SerializeField] private float shoveDistanceMultiplier = 1.5f;
    [SerializeField] private float shoveHopTime = 0.25f;
    [SerializeField] private float shoveHopHeight = 0.3f;
    private float shoveImmuneUntil;
    private float shovedUntil;

    // Player is standing on something the floor doesn't lead to
    private bool playerIsUp;
    private RaycastHit playerSurface;
    private float nextUpCheck;

    [Header("Getting unstuck")]
    [Tooltip("Counts as stuck if it's trying to get somewhere but stays within this many meters")]
    [SerializeField] private float stuckRadius = 2f;
    [Tooltip("For this long, not counting rests")]
    [SerializeField] private float stuckTime = 6f;
    [Tooltip("Off = only jumps free when the player can't see it")]
    [SerializeField] private bool jumpInView = true;
    [SerializeField] private bool logWhenStuck = true;

    private Vector3 stuckAnchor;
    private float stuckTimer;
    private int stuckStage;
    private bool tryingToMove;      // set by whatever it's doing this frame
    private bool nowhereToGo;       // the map has nothing it can reach from here

    private float zigTimer;
    private int zigSide = 1;
    private Vector3 zigPoint;
    private bool zigging;

    private bool wantsDodge;
    private float nextDodge;
    private float lastHurt = -Mathf.Infinity;
    private int damageTaken, retreats, relocations;

    private Vector3 hidePoint, hideNormal;
    private bool hidden;
    private float retreatTimer, exposedTimer;

    private static readonly List<SpiderBrain> all = new List<SpiderBrain>();
    private float side;             // which side of the player it's taking, in degrees
    private float flankTimer;

    private SpiderMovement movement;
    private SpiderLegs legs;
    private SpiderAttack attack;
    private EnemyHealth health;
    private MonsterHearing hearing;

    private Transform player;
    private PlayerHealth playerHealth;
    private PlayerCrouch playerCrouch;

    private Vector3 home;
    private Vector3 lastKnown;
    private float lastSeen = -Mathf.Infinity;
    private bool sawLastFrame;

    private bool hasRoamGoal;
    private Vector3 roamPoint, roamNormal;
    private float restTimer;

    private Vector3 lookPoint;
    private float searchTimer, lookTimer;
    private bool searchArrived;

    private Plan plan;
    private float planTimer, climbTimer;
    private bool asleep;
    public bool IsAsleep => asleep;
    public float SightRange => sightRange;
    // Only while it's just roaming
    public bool CanSleep => enabled && state == State.Roam && awareness <= 0f
        && !(attack != null && attack.IsBusy)
        && !movement.IsFalling && !movement.IsLeaping && !movement.IsLunging && !movement.IsStaggered;

    public State Current => state;
    public bool IsHunting => state == State.Hunt;
    public event System.Action Spotted;

    private void Awake()
    {
        movement = GetComponent<SpiderMovement>();
        legs = GetComponent<SpiderLegs>();
        attack = GetComponent<SpiderAttack>();
        health = GetComponent<EnemyHealth>();
        hearing = GetComponentInChildren<MonsterHearing>();

        SpiderTestDriver driver = GetComponent<SpiderTestDriver>();
        if (driver != null) driver.enabled = false;
    }

    private void OnEnable()
    {
        all.Add(this);
        if (hearing != null) hearing.Heard += HandleNoise;
        if (health != null)
        {
            health.OnDamaged += HandleDamaged;
            health.OnDied += HandleDied;
        }
    }

    private void OnDisable()
    {
        all.Remove(this);
        if (hearing != null) hearing.Heard -= HandleNoise;
        if (health != null)
        {
            health.OnDamaged -= HandleDamaged;
            health.OnDied -= HandleDied;
        }
    }

    private void Start()
    {
        // The floor below, so it can walk home even if it started on the ceiling
        Vector3 above = transform.position + transform.up * 0.3f;
        home = Physics.Raycast(above, Vector3.down, out RaycastHit floor, 30f, legs.GroundMask, QueryTriggerInteraction.Ignore)
            ? floor.point : transform.position;
    }

    private void Update()
    {
        if (asleep) return;
        if (!FindPlayer()) return;

        if (DevCheats.IsOn(DevCheat.PauseAI))
        {
            // Let a lunge or leap already in the air finish, then hold still
            if (!(attack != null && attack.IsBusy) && !movement.IsLeaping) movement.Stop();
            return;
        }

        bool playerAlive = playerHealth == null || !playerHealth.IsDead;
        bool invisible = DevCheats.IsOn(DevCheat.Invisible);
        bool canSee = playerAlive && !invisible && CanSeePlayer();
        UpdateAwareness(canSee);

        if (attack != null && attack.IsBusy) return;    // let it finish the lunge
        if (movement.IsLeaping) return;

        if (Time.time < shovedUntil)
        {
            if (!movement.IsFalling && !movement.IsLunging) movement.Stop();
            return;
        }

        // Drop any hunt, unless it's mid-fall from a ceiling drop
        if (invisible && state != State.Roam && state != State.Investigate && !movement.IsFalling)
        {
            awareness = 0f;
            StartRoaming();
        }

        UpdateState(canSee, playerAlive);
        movement.WatchTarget = null;
        movement.Urgent = state == State.Retreat;
        tryingToMove = false;
        nowhereToGo = false;

        switch (state)
        {
            case State.Roam: Roam(); break;
            case State.Suspicious:
                movement.Stop();
                movement.Watch(player.position);
                break;
            case State.Investigate: Investigate(); break;
            case State.Hunt: Hunt(); break;
            case State.Retreat: Retreat(); break;
        }

        CheckStuck();
    }

    // ---- Getting unstuck ----

    // Goes by how far it has really traveled, so shuffling around in one spot counts too
    private void CheckStuck()
    {
        if (Vector3.Distance(transform.position, stuckAnchor) > stuckRadius)
        {
            stuckAnchor = transform.position;
            stuckTimer = 0f;
            stuckStage = 0;
            return;
        }

        if (!tryingToMove || movement.IsFalling || movement.IsStaggered) return;
        stuckTimer += Time.deltaTime;
        float limit = nowhereToGo ? 1f : stuckStage == 0 ? stuckTime : stuckTime * 0.5f;
        if (stuckTimer < limit) return;

        stuckTimer = 0f;
        stuckStage++;
        SpiderSurfaceMap map = SpiderSurfaceMap.At(transform.position);
        bool island = map != null && map.IsIsland(transform.position, transform.up);

        if (logWhenStuck)
            Debug.Log($"{name} stuck (try {stuckStage}) at {transform.position}, state {state}/{plan}, "
                + (map == null ? "no surface map here" : island ? "on an island: this surface isn't joined to the rest" : "on the main surfaces"), gameObject);

        // First, stay away from here and pick something else to do. No use on an island
        if (stuckStage == 1 && !island)
        {
            if (map != null) map.AvoidArea(transform.position, stuckRadius, 20f);
            ChangeItsMind();
            return;
        }

        bool seen = player != null && !Physics.Linecast(PlayerEyes, movement.BodyCenter, legs.GroundMask, QueryTriggerInteraction.Ignore);

        // Jumping hasn't helped twice now: quietly put it somewhere good
        if (stuckStage >= 4 && !seen && map != null && map.FindUnseen(PlayerEyes, out Vector3 spot, out Vector3 spotNormal))
        {
            movement.Teleport(spot, spotNormal);
        }
        else if (seen && !jumpInView)
        {
            return;     // tries again in a few seconds
        }
        else if (map != null && map.FindLanding(movement.BodyCenter, stuckRadius, 7f, out Vector3 landing, out Vector3 landingNormal))
        {
            movement.Leap(landing, landingNormal);
        }
        else if (movement.IsClimbing)
        {
            movement.KnockOff(0f);      // nowhere to jump to, so just let go
        }
        ChangeItsMind();
    }

    private void ChangeItsMind()
    {
        hasRoamGoal = false;
        restTimer = 0f;
        if (state == State.Hunt) PickPlan();
        else if (state == State.Retreat) FoundHiding();
        else if (state == State.Investigate) StartRoaming();
    }

    // ---- Noticing ----

    private bool CanSeePlayer()
    {
        Vector3 eyes = movement.BodyCenter;
        Vector3 target = player.position + Vector3.up * (IsCrouched ? playerAimHeight * 0.5f : playerAimHeight);
        Vector3 offset = target - eyes;
        float distance = offset.magnitude;
        if (distance > sightRange) return false;

        if (distance > senseRange)
        {
            // Off the floor it looks out into the room as well as ahead
            Vector3 look = movement.IsClimbing ? transform.forward + transform.up * 0.8f : transform.forward;
            if (Vector3.Angle(look, offset) > viewAngle * 0.5f) return false;
        }

        return !Physics.Raycast(eyes, offset.normalized, distance, legs.GroundMask, QueryTriggerInteraction.Ignore);
    }

    private bool IsCrouched => playerCrouch != null && playerCrouch.IsCrouched;

    private void UpdateAwareness(bool canSee)
    {
        if (canSee)
        {
            if (state == State.Hunt)
            {
                awareness = 1f;
            }
            else
            {
                float distance = Vector3.Distance(transform.position, player.position);
                float t = Mathf.InverseLerp(senseRange, sightRange, distance);
                float rate = gainRate * Mathf.Lerp(closeBoost, farMultiplier, t);
                if (IsCrouched) rate *= crouchMultiplier;
                awareness = Mathf.Min(1f, awareness + rate * Time.deltaTime);
            }
        }
        else if (state != State.Hunt)
        {
            awareness = Mathf.Max(0f, awareness - decayRate * Time.deltaTime);
        }
    }

    private void UpdateState(bool canSee, bool playerAlive)
    {
        if (canSee && awareness >= 1f) lastSeen = Time.time;
        if (canSee || Time.time - lastSeen <= trackTime) lastKnown = player.position;

        if (state == State.Retreat)
        {
            if (!playerAlive) StartRoaming();
        }
        else if (state == State.Hunt)
        {
            // Don't change its mind halfway through a drop
            bool committed = plan == Plan.HangThere || plan == Plan.Fall || plan == Plan.Recover;
            if (!playerAlive && !committed) StartRoaming();
            else if (!committed && Time.time - lastSeen > loseTime) StartSearch(lastKnown);
        }
        else if (canSee && awareness >= 1f)
        {
            StartHunt();
        }
        else if (canSee && awareness >= suspiciousAt)
        {
            state = State.Suspicious;
        }
        else if (state == State.Suspicious)
        {
            // Lost sight before it was sure: go and look
            if (sawLastFrame && !canSee) StartSearch(lastKnown);
            else StartRoaming();
        }

        sawLastFrame = canSee;
    }

    private void HandleNoise(Vector3 position)
    {
        SetAsleep(false);
        if (state == State.Hunt || state == State.Retreat || (attack != null && attack.IsBusy)) return;
        StartSearch(position);
    }

    // Getting shot gives the player away
    private void HandleDamaged(int amount, Vector3 hitPoint)
    {
        SetAsleep(false);
        if (DevCheats.IsOn(DevCheat.Invisible)) return;
        if (!FindPlayer()) return;
        awareness = 1f;
        lastSeen = Time.time;
        lastKnown = player.position;
        lastHurt = Time.time;
        damageTaken += amount;

        if (state == State.Retreat)
        {
            if (hidden) FoundHiding();
            return;
        }

        if (state != State.Hunt) StartHunt();

        if (retreatDamage > 0 && damageTaken >= retreatDamage && retreats < maxRetreats && StartRetreat()) return;

        if (!wantsDodge && Time.time >= nextDodge)
        {
            nextDodge = Time.time + dodgeCooldown;
            wantsDodge = Random.value < dodgeChance;
        }
    }

    // Knows where the player is right away. Used by SpiderSpawner, or call it from an event
    public void Alert()
    {
        SetAsleep(false);
        if (!FindPlayer() || state == State.Hunt) return;
        awareness = 1f;
        lastSeen = Time.time;
        lastKnown = player.position;
        StartHunt();
    }
    // No damage. Stuns if allowed, otherwise only nudges it back
    public void GetShoved(Vector3 direction, float distance, bool canStun)
    {
        if (!enabled || movement.IsFalling || movement.IsLeaping) return;

        SetAsleep(false);
        if (!DevCheats.IsOn(DevCheat.Invisible) && FindPlayer())
        {
            if (state != State.Retreat) Alert();
            else if (hidden) FoundHiding();
        }

        Vector3 offset = direction * distance * shoveDistanceMultiplier;

        if (!canStun || Time.time < shoveImmuneUntil)
        {
            bool busy = movement.IsLunging || (attack != null && attack.IsBusy);
            if (!busy) movement.ShoveBack(offset, shoveHopTime, 0.05f, 0f);
            return;
        }

        shoveImmuneUntil = Time.time + shoveStun + shoveImmuneTime;
        shovedUntil = Time.time + shoveStun;
        if (attack != null) attack.Cancel();
        movement.ShoveBack(offset, shoveHopTime, shoveHopHeight, shoveStun);
    }

    private void HandleDied()
    {
        SetAsleep(false);
        enabled = false;
    }

    // ---- Roaming ----

    private void StartRoaming()
    {
        state = State.Roam;
        hasRoamGoal = false;
        restTimer = 0f;
    }

    private void Roam()
    {
        SpiderSurfaceMap map = SpiderSurfaceMap.At(transform.position);

        if (map == null)
        {
            // Chased the player out of its room: walk back. No map at home either: just wander
            if (Vector3.Distance(transform.position, home) > 3f && SpiderSurfaceMap.At(home) != null)
                movement.MoveTo(home, roamSpeed);
            else
                movement.Roam(roamSpeed);
            hasRoamGoal = false;
            tryingToMove = true;
            return;
        }

        if (hasRoamGoal)
        {
            tryingToMove = true;
            if (movement.CrawlTo(roamPoint, roamNormal, roamSpeed) && !movement.HasArrived) return;
            tryingToMove = false;
            hasRoamGoal = false;
            restTimer = Random.Range(restTime.x, restTime.y);
            movement.Stop();
        }

        restTimer -= Time.deltaTime;
        if (restTimer > 0f && !movement.IsCrowded(0.5f)) return;

        tryingToMove = true;

        // Somewhere no other spider is sitting, if it can find it
        for (int i = 0; i < 5; i++)
        {
            hasRoamGoal = map.RandomPoint(transform.position, transform.up, out roamPoint, out roamNormal);
            if (!hasRoamGoal || !movement.IsCrowdedAt(roamPoint, 1f)) break;
        }
        nowhereToGo = !hasRoamGoal;
    }

    // ---- Searching ----

    private void StartSearch(Vector3 position)
    {
        state = State.Investigate;
        searchTimer = 0f;
        lookTimer = 0f;
        searchArrived = false;

        // Stays up high if it's already there, otherwise takes the floor
        if (movement.IsClimbing && CeilingAbove(position, out RaycastHit ceiling)
            && movement.CrawlTo(ceiling.point, ceiling.normal, investigateSpeed)) return;
        movement.MoveTo(position, investigateSpeed);
    }

    private void Investigate()
    {
        searchTimer += Time.deltaTime;
        if (!searchArrived)
        {
            if (searchTimer > 20f) StartRoaming();      // can't get there
            tryingToMove = !movement.HasArrived;
            if (!movement.HasArrived) return;
            searchArrived = true;
            searchTimer = 0f;
            movement.Stop();
        }

        // Look around for a bit, then give up
        lookTimer -= Time.deltaTime;
        if (lookTimer <= 0f)
        {
            lookTimer = Random.Range(0.7f, 1.6f);
            lookPoint = transform.position + transform.rotation * Quaternion.Euler(0f, Random.Range(-120f, 120f), 0f) * Vector3.forward * 3f;
        }
        movement.Watch(lookPoint);
        if (searchTimer > searchTime) StartRoaming();
    }

    // ---- Retreating ----

    private Vector3 PlayerEyes => player.position + Vector3.up * (IsCrouched ? 0.9f : 1.6f);

    // Returns false if there's nowhere to hide
    private bool StartRetreat()
    {
        if (!PickHidingSpot()) return false;
        state = State.Retreat;
        damageTaken = 0;
        retreats++;
        relocations = 0;
        wantsDodge = false;
        return true;
    }

    private bool PickHidingSpot()
    {
        SpiderSurfaceMap map = SpiderSurfaceMap.At(transform.position);
        if (map == null || !map.FindHidingSpot(transform.position, transform.up, PlayerEyes, corneredRange, 14f,
            out hidePoint, out hideNormal)) return false;
        hidden = false;
        retreatTimer = 0f;
        exposedTimer = 0f;
        return true;
    }

    private void Retreat()
    {
        retreatTimer += Time.deltaTime;

        if (!hidden)
        {
            if (retreatTimer > 6f)
            {
                FoundHiding();      // taking too long, try another spot
                return;
            }

            // No way there: turn and fight
            if (!movement.CrawlTo(hidePoint, hideNormal, retreatSpeed))
            {
                ComeBack();
                return;
            }
            tryingToMove = !movement.HasArrived;
            if (!movement.HasArrived) return;

            hidden = true;
            retreatTimer = -Random.Range(hideTime.x, hideTime.y);
            movement.Stop();
        }

        movement.Watch(player.position);
        if (retreatTimer >= 0f)
        {
            ComeBack();
            return;
        }

        // Player walked around to where they can see it
        Vector3 offset = movement.BodyCenter - PlayerEyes;
        bool exposed = offset.magnitude < sightRange
            && !Physics.Raycast(PlayerEyes, offset.normalized, offset.magnitude, legs.GroundMask, QueryTriggerInteraction.Ignore);
        exposedTimer = exposed ? exposedTimer + Time.deltaTime : 0f;
        if (exposedTimer > 0.6f) FoundHiding();
    }

    // Close enough: attack. Otherwise try somewhere else, up to twice
    private void FoundHiding()
    {
        bool close = Vector3.Distance(transform.position, player.position) < corneredRange;
        if (close || relocations >= 2 || !PickHidingSpot()) ComeBack();
        else relocations++;
    }

    private void ComeBack()
    {
        lastSeen = Time.time;
        lastKnown = player.position;
        StartHunt();
    }

    // ---- Hunting ----

    private void StartHunt()
    {
        bool wasHunting = state == State.Hunt;
        state = State.Hunt;
        wantsDodge = false;
        zigging = false;
        awareness = 1f;
        PickPlan();
        if (!wasHunting) Spotted?.Invoke();
    }

    private void PickPlan()
    {
        // Already up high, so make use of it
        int climbers = 0;
        foreach (SpiderBrain other in all)
            if (other != this && other.IsHunting && (other.plan == Plan.Climb || other.plan == Plan.HangThere)) climbers++;

        // Already on a wall or ceiling: use it. Unless it's climbing up something to reach the player
        bool climb = climbers < maxClimbers && ((movement.IsClimbing && !playerIsUp) || Random.value < dropChance);
        side = Bearing(transform.position);
        flankTimer = 0f;
        climbTimer = 0f;
        planTimer = Random.Range(rushTime.x, rushTime.y);
        plan = climb ? Plan.Climb : Plan.Rush;
    }

    private void Hunt()
    {
        planTimer -= Time.deltaTime;

        // Knocked off or otherwise falling without meaning to
        if (movement.IsFalling && plan != Plan.Fall) plan = Plan.Fall;

        switch (plan)
        {
            case Plan.Rush:
                Rush();
                if (planTimer <= 0f) PickPlan();
                break;

            case Plan.Climb:
                CheckPlayerIsUp();
                Climb();
                break;

            case Plan.HangThere:
                // One at a time, so two don't land on the same spot
                if (planTimer > 0f || AnyoneFalling()) break;
                Vector3 away = Flat(transform.position - player.position);
                Vector3 landSide = away.sqrMagnitude > 0.01f ? away.normalized : -transform.forward;
                movement.Drop(player.position + landSide * (playerIsUp ? 0.4f : landDistance));
                plan = Plan.Fall;
                break;

            case Plan.Fall:
                if (movement.IsFalling) break;
                planTimer = landRecover;
                plan = Plan.Recover;
                break;

            case Plan.Recover:
                movement.Watch(player.position);
                if (planTimer > 0f) break;
                planTimer = Random.Range(rushTime.x, rushTime.y);
                plan = Plan.Rush;
                break;
        }
    }

    private void Rush()
    {
        if (movement.IsLunging) return;
        if (wantsDodge && !movement.IsStaggered)
        {
            wantsDodge = false;
            if (Dodge()) return;
        }
        if (attack != null && attack.TryLunge()) return;

        CheckPlayerIsUp();
        if (playerIsUp)
        {
            if (attack != null && attack.TryStrike()) return;
            SpiderSurfaceMap map = SpiderSurfaceMap.At(transform.position);
            if (map != null && !map.Knows(playerSurface.point, playerSurface.normal)) map.Rescan();

            movement.WatchTarget = player.position;
            if (movement.CrawlTo(playerSurface.point, playerSurface.normal, huntSpeed))
            {
                if (movement.HasArrived) movement.Watch(player.position);
                else tryingToMove = true;
                return;
            }
        }

        bool close = Vector3.Distance(transform.position, lastKnown) <= stopDistance;
        if (close && !movement.IsClimbing)
        {
            movement.Stop();
            movement.Watch(lastKnown);
        }
        else
        {
            movement.WatchTarget = lastKnown;
            tryingToMove = true;
            movement.MoveTo(Zigzag(ApproachPoint()), huntSpeed);
        }
    }

    // Looks at the surface under the player, so jumping doesn't count
    private void CheckPlayerIsUp()
    {
        if (Time.time < nextUpCheck) return;
        nextUpCheck = Time.time + 0.25f;

        playerIsUp = false;
        if (!Physics.Raycast(player.position + Vector3.up * 0.5f, Vector3.down, out playerSurface, 10f, legs.GroundMask, QueryTriggerInteraction.Ignore)) return;

        // No NavMesh there at all
        if (!NavMesh.SamplePosition(playerSurface.point, out NavMeshHit there, 0.4f, movement.NavFilter))
        {
            playerIsUp = true;
            return;
        }

        // There is some, but does the floor connect to it?
        Vector3 floor = transform.position;
        if (movement.IsCrawling && Physics.Raycast(movement.BodyCenter, Vector3.down, out RaycastHit below, 30f, legs.GroundMask, QueryTriggerInteraction.Ignore))
            floor = below.point;
        if (!NavMesh.SamplePosition(floor, out NavMeshHit here, 1f, movement.NavFilter)) return;

        NavMeshPath path = new NavMeshPath();
        NavMesh.CalculatePath(here.position, there.position, movement.NavFilter, path);
        playerIsUp = path.status != NavMeshPathStatus.PathComplete;
    }

    // Quick hop to the side, still facing the player
    private bool Dodge()
    {
        if (!movement.CanLunge(player.position)) return false;

        Vector3 toPlayer = Flat(player.position - transform.position).normalized;
        Vector3 sideways = Vector3.Cross(Vector3.up, toPlayer) * (Random.value < 0.5f ? 1f : -1f);

        for (int i = 0; i < 2; i++, sideways = -sideways)
        {
            Vector3 offset = (sideways + toPlayer * 0.25f).normalized * dodgeDistance;
            if (NavMesh.Raycast(transform.position, transform.position + offset, out _, movement.NavFilter)) continue;
            movement.Lunge(offset, 0.25f, 0.2f, false);
            return true;
        }
        return false;
    }

    // Swaps between angling left and right on the way in
    private Vector3 Zigzag(Vector3 goal)
    {
        Vector3 offset = Flat(goal - transform.position);
        if (offset.magnitude < 3.5f || movement.IsClimbing)
        {
            zigging = false;
            zigTimer = 0f;
            return goal;
        }

        zigTimer -= Time.deltaTime;
        if (zigTimer <= 0f || (zigging && Flat(zigPoint - transform.position).magnitude < 0.8f))
        {
            zigTimer = Random.Range(zigzagTime.x, zigzagTime.y);
            float angle = Time.time - lastHurt < 4f ? zigzagHurt : zigzag;
            zigging = false;

            // Only where there's clear floor. Around corners it just follows the path
            for (int i = 0; i < 2 && angle > 0f && !zigging; i++)
            {
                zigSide = -zigSide;
                Vector3 direction = Quaternion.Euler(0f, angle * zigSide, 0f) * offset.normalized;
                zigPoint = transform.position + direction * Mathf.Min(offset.magnitude * 0.7f, 4f);
                zigging = !NavMesh.Raycast(transform.position, zigPoint, out _, movement.NavFilter)
                    && !NavMesh.Raycast(zigPoint, goal, out _, movement.NavFilter);
            }
        }
        return zigging ? zigPoint : goal;
    }

    // Straight at the player when alone. In a group, each one circles round to its own side first
    private Vector3 ApproachPoint()
    {
        int rushing = 1;
        foreach (SpiderBrain other in all)
            if (other != this && other.IsHunting && other.plan == Plan.Rush) rushing++;
        if (rushing == 1) return lastKnown;

        // Push my side away from everyone else's until there's a gap
        float gap = Mathf.Min(spreadAngle, 320f / rushing);
        foreach (SpiderBrain other in all)
        {
            if (other == this || !other.IsHunting || other.plan != Plan.Rush) continue;
            float difference = Mathf.DeltaAngle(other.side, side);
            float overlap = gap - Mathf.Abs(difference);
            if (overlap <= 0f) continue;
            bool goRight = Mathf.Abs(difference) > 0.5f ? difference > 0f : all.IndexOf(this) > all.IndexOf(other);
            side += (goRight ? overlap : -overlap) * 3f * Time.deltaTime;
        }

        float current = Bearing(transform.position);
        float left = Mathf.Abs(Mathf.DeltaAngle(current, side));
        if (left < 30f) return lastKnown;

        flankTimer += Time.deltaTime;
        if (flankTimer > flankTime) return lastKnown;

        // Go round in an arc rather than cutting through the player
        float next = Mathf.MoveTowardsAngle(current, side, 50f) * Mathf.Deg2Rad;
        Vector3 point = lastKnown + new Vector3(Mathf.Sin(next), 0f, Mathf.Cos(next)) * flankRadius;

        // Don't flank through walls: stop at the edge of the floor, or skip it in tight spaces
        if (!NavMesh.SamplePosition(lastKnown, out NavMeshHit center, 2f, movement.NavFilter)) return lastKnown;
        if (NavMesh.Raycast(center.position, point, out NavMeshHit edge, movement.NavFilter)) point = edge.position;
        return Flat(point - lastKnown).magnitude < 1.5f ? lastKnown : point;
    }

    private float Bearing(Vector3 position)
    {
        Vector3 offset = position - lastKnown;
        return Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
    }

    private void Climb()
    {
        climbTimer += Time.deltaTime;

        float range = dropRange + Mathf.Clamp((climbTimer - patience) * 0.25f, 0f, 2f);
        bool above = Flat(transform.position - player.position).magnitude <= range
            && transform.position.y > player.position.y + 1.5f;

        if (movement.IsOnCeiling && above)
        {
            movement.Stop();
            planTimer = dropDelay;
            plan = Plan.HangThere;
            return;
        }

        tryingToMove = !movement.IsOnCeiling;       // circling above the player is on purpose
        if (!CeilingAbove(lastKnown, out RaycastHit ceiling)
            || !movement.CrawlTo(ceiling.point, ceiling.normal, huntSpeed))
        {
            plan = Plan.Rush;       // no ceiling here or no way up
        }
    }

    // ---- Helpers ----

    private static bool AnyoneFalling()
    {
        foreach (SpiderBrain brain in all)
            if (brain.movement.IsFalling) return true;
        return false;
    }

    private bool CeilingAbove(Vector3 position, out RaycastHit hit)
    {
        return Physics.Raycast(position + Vector3.up, Vector3.up, out hit, 30f, legs.GroundMask, QueryTriggerInteraction.Ignore)
            && hit.normal.y < -0.7f;
    }

    private bool FindPlayer()
    {
        if (player == null && BootstrapLoader.Instance != null && BootstrapLoader.Instance.Player != null)
        {
            player = BootstrapLoader.Instance.Player;
            playerHealth = player.GetComponent<PlayerHealth>();
            playerCrouch = player.GetComponent<PlayerCrouch>();
        }
        return player != null;
    }

    private static Vector3 Flat(Vector3 v)
    {
        return Vector3.ProjectOnPlane(v, Vector3.up);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.DrawWireSphere(transform.position, senseRange);

        if (!Application.isPlaying || player == null) return;
        Gizmos.color = Color.Lerp(Color.green, Color.red, awareness);
        Gizmos.DrawLine(transform.position, state == State.Roam ? transform.position : lastKnown);
    }
    public void SetAsleep(bool sleep)
    {
        if (asleep == sleep) return;
        asleep = sleep;

        if (sleep) movement.Stop();
        movement.enabled = !sleep;
        legs.enabled = !sleep;

        stuckAnchor = transform.position;
        stuckTimer = 0f;
    }
    public static bool AnyAware
    {
        get
        {
            foreach (SpiderBrain brain in all)
                if (brain.awareness > 0f || brain.state == State.Retreat) return true;
            return false;
        }
    }
}