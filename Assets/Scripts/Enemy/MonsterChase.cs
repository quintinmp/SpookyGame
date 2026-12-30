using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class MonsterChase : MonoBehaviour, IShoveable
{
    [Header("Movement")]
    public float wanderRadius = 5f;
    public float wanderInterval = 4f;
    public float walkSpeed = 1f;
    public float runSpeed = 2.5f;

    [Header("Sight")]
    public float detectionRange = 10f;
    public float viewAngle = 120f;
    public float eyeHeight = 1.6f;
    public float playerAimHeight = 1.0f;
    public float loseTrackTime = 3f;
    public LayerMask sightMask = ~0;
    public float trackAfterLostTime = 1.5f;
    [Tooltip("Closer than this it notices you in any light and from any direction, just not through walls. 0 = off")]
    public float senseRange = 1.5f;

    [Header("Attack")]
    public float attackRange = 1.8f;
    public float attackCooldown = 2f;
    public float attackDuration = 1.5f;
    public float hitDelay = 0.6f;          // when the hit window opens
    public float hitWindow = 0f;           // how long it stays open (0 = single-frame check)
    public float hitRange = 2.2f;
    public float hitAngle = 60f;           // half-angle each side of forward
    public int damage = 34;
    [Tooltip("If set, the weapon itself has to touch the player. Empty = uses hitRange and hitAngle")]
    public WeaponHitbox weaponHitbox;

    [Header("Audio")]
    public AudioSource voiceSource;
    public AudioClip spottedSting;
    public float stingCooldown = 8f;
    public AudioClip swingClip;
    public float swingVolume = 0.6f;
    public float swingSoundDelay = 0.4f;
    public AudioClip impactClip;
    public AudioClip deathClip;
    public AudioClip bodyFallClip;
    public float bodyFallDelay = 1.0f;   // time into the Death clip when the body lands

    [Header("Ambient")]
    public AudioSource ambientSource;
    public float ambientVolume = 0.6f;
    public float ambientFadeSpeed = 1.5f;
    public bool fadeAmbientWhileChasing = true;

    [Header("Chase Sounds")]
    public AudioSource chaseSource;
    public AudioClip[] chaseClips;
    public Vector2 chaseSoundInterval = new Vector2(6f, 12f); // random pause between sounds

    [Header("Awareness")]
    public float awarenessGainRate = 0.5f;      // per second at mid range
    public float closeRange = 3f;
    public float closeRangeBoost = 4f;          // gain multiplier at closeRange or nearer
    public float farRangeMultiplier = 0.5f;     // gain multiplier at detectionRange
    public float crouchAwarenessMultiplier = 0.5f;
    public float awarenessDecayRate = 0.3f;
    public float suspiciousThreshold = 0.35f;
    public bool showAwarenessDebug = true;

    [Header("Awareness Audio")]
    public AudioSource riserSource;
    public float riserVolume = 1f;
    public float riserFadeOutTime = 0.25f;
    private bool riserBuilding;
    private static readonly List<MonsterChase> all = new List<MonsterChase>();

    [Header("Hearing")]
    public float investigateSpeed = 1.5f;
    public float investigateWaitTime = 4f;    // how long it lingers at the noise
    private MonsterHearing hearing;

    [Header("Hit Reaction")]
    public float staggerDuration = 0.8f;   // roughly the Hit clip length
    [SerializeField] private Collider bodyCollider;   // root capsule: blocks the player, off at death
    [SerializeField] private string[] hitStates = { "Hit" };

    [Header("Shoved")]
    public float shoveStunDuration = 1.2f;
    public float shoveImmuneTime = 2f;      // after the stun, shoves only nudge it for this long
    public float knockbackTime = 0.15f;
    private float shoveImmuneUntil;
    private Coroutine knockbackCoroutine;

    [Header("Dormant")]
    [Tooltip("Starts idling in place with eyes and head light off, until something disturbs it")]
    public bool startDormant = false;
    [Tooltip("How close the player has to be for the flashlight to disturb it. 0 = flashlight never does")]
    public float flashlightWakeRange = 8f;
    [Tooltip("Seconds the flashlight has to stay on it. 0 = instantly")]
    public float flashlightWakeTime = 1f;


    [Header("Death")]
    [SerializeField] private string[] deathStates = { "Death" }; 

    [Header("Debug")]
    public bool showHitDebug = true;       // live hit window wedge + hit/miss lines
    [Tooltip("Logs one report to the Console if this enemy stops getting anywhere")]
    public bool logWhenStuck = false;
    [Tooltip("Seconds without progress, on top of its normal idle waits, before it counts as stuck")]
    public float stuckTime = 6f;

    private bool wasChasing;
    private float lastStingTime = -Mathf.Infinity;
    private NavMeshAgent agent;
    private Animator animator;
    private AudioSource footsteps;
    private Transform target;
    private PlayerHealth playerHealth;
    private Vector3 startPosition;
    private float wanderTimer;
    private float lastSeenTime = -Mathf.Infinity;
    private Vector3 lastKnownPosition;
    private bool isAttacking;
    private float lastAttackTime = -Mathf.Infinity;
    private float nextChaseSoundTime;
    private bool isInvestigating;
    private float investigateTimer;
    private EnemyHealth health;
    private bool isStaggered;
    private bool hitActive;                // true while the hit window is open
    private Coroutine attackCoroutine;
    private Coroutine staggerCoroutine;
    private float awareness;
    private bool sawLastFrame;
    private Vector3 glimpsePosition;
    private PlayerCrouch playerCrouch;
    private bool riserActive;
    private Coroutine riserFade;
    private Vector3 stuckAnchor;           // where it was when it last made progress
    private float stuckSince;
    private bool stuckLogged;
    private AnimatronicLook headLook;
    private bool dormant;
    private float flashlightTimer;
    private EnemyEyeGlow eyeGlow;
    private StaysInDark staysInDark;
    private bool isRetreating;
    private float retreatTimer;
    private float nextRetreatTry;
    private float heldTime;

    public float Awareness => awareness;
    private bool asleep;
    public bool IsAsleep => asleep;
    public bool CanSleep => enabled && !isAttacking && !isStaggered && !isInvestigating
    && awareness <= 0f && Time.time - lastSeenTime > loseTrackTime;


    void OnEnable()
    {
        all.Add(this);
        if (hearing == null) hearing = GetComponent<MonsterHearing>();
        if (hearing != null) hearing.Heard += HearNoise;
        if (health == null) health = GetComponent<EnemyHealth>();
        if (health != null) health.OnDamaged += HandleDamaged;
        if (health != null) health.OnDied += HandleDied;

        stuckAnchor = transform.position;
        stuckSince = Time.time;
    }

    void OnDisable()
    {
        all.Remove(this);
        if (hearing != null) hearing.Heard -= HearNoise;
        if (health != null) health.OnDamaged -= HandleDamaged;
        if (health != null) health.OnDied -= HandleDied;
    }

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        footsteps = GetComponent<AudioSource>();
        headLook = GetComponent<AnimatronicLook>();
        startPosition = transform.position;
        wanderTimer = wanderInterval;

        target = BootstrapLoader.Instance.Player;
        if (target != null) playerHealth = target.GetComponent<PlayerHealth>();
        if (target != null) playerCrouch = target.GetComponent<PlayerCrouch>();

        if (ambientSource != null)
        {
            ambientSource.loop = true;
            ambientSource.volume = ambientVolume;
            ambientSource.Play();
        }

        eyeGlow = GetComponent<EnemyEyeGlow>();
        dormant = startDormant;
        if (dormant && eyeGlow != null) eyeGlow.SetOff();
        staysInDark = GetComponent<StaysInDark>();
    }

    void Update()
    {
        if (asleep) return;
        if (logWhenStuck && !stuckLogged && !dormant) CheckStuck();

        if (DevCheats.IsOn(DevCheat.PauseAI))
        {
            if (!isAttacking && agent.enabled)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
                animator.SetFloat("Speed", 0f);
            }
            if (footsteps != null && footsteps.isPlaying) footsteps.Stop();
            if (headLook != null) headLook.SetTracking(false);
            StopRiser();
            return;
        }

        if (isAttacking || isStaggered) return;
        bool invisible = DevCheats.IsOn(DevCheat.Invisible);
        if (invisible) lastSeenTime = -Mathf.Infinity;   // drops any chase in progress

        float distance = target != null
            ? Vector3.Distance(transform.position, target.position)
            : Mathf.Infinity;

        if (dormant)
        {
            if (invisible || !IsDisturbed(distance)) return;
            WakeUp();
            StartInvestigate(target.position);
        }

        bool alreadyChasing = Time.time - lastSeenTime <= loseTrackTime;
        bool canSee = !invisible && CanSeePlayer(distance)
            && (alreadyChasing || distance <= senseRange || PlayerLight > 0f);
        if (staysInDark != null) canSee = CheckDarkness(canSee, distance, alreadyChasing);
        UpdateAwareness(canSee, distance, alreadyChasing);

        if (canSee && awareness >= 1f)
        {
            lastSeenTime = Time.time;
            lastKnownPosition = target.position;
            isInvestigating = false;
        }
        else if (target != null && Time.time - lastSeenTime <= trackAfterLostTime)
        {
            lastKnownPosition = target.position;
        }

        bool chasing = Time.time - lastSeenTime <= loseTrackTime;
        if (chasing && !wasChasing) OnSpotted();
        if (!chasing && wasChasing) StartInvestigate(lastKnownPosition);
        wasChasing = chasing;

        bool suspicious = !chasing && canSee && awareness >= suspiciousThreshold;

        if (headLook != null)
            headLook.SetTracking(canSee && (chasing || awareness >= suspiciousThreshold));

        // Lost sight while suspicious: go check where it last saw something
        if (sawLastFrame && !canSee && !chasing && awareness >= suspiciousThreshold)
            StartInvestigate(glimpsePosition);
        sawLastFrame = canSee;
        UpdateRiser(canSee && !chasing);

        // Ambient fades out while chasing, back in when wandering
        if (ambientSource != null)
        {
            float targetVol = (chasing && fadeAmbientWhileChasing) ? 0f : ambientVolume;
            ambientSource.volume = Mathf.MoveTowards(ambientSource.volume, targetVol,
                ambientFadeSpeed * Time.deltaTime);
        }

        // Chase sounds with long random pauses
        if (chasing && chaseSource != null && chaseClips != null && chaseClips.Length > 0
            && Time.time >= nextChaseSoundTime)
        {
            chaseSource.PlayOneShot(chaseClips[Random.Range(0, chaseClips.Length)]);
            nextChaseSoundTime = Time.time + Random.Range(chaseSoundInterval.x, chaseSoundInterval.y);
        }

        bool playerAlive = playerHealth == null || !playerHealth.IsDead;

        if (chasing && canSee && playerAlive && distance <= attackRange)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            FaceTarget();

            if (Time.time >= lastAttackTime + attackCooldown)
                attackCoroutine = StartCoroutine(AttackRoutine());
        }
        else if (isRetreating)
        {
            Retreat();
        }
        else if (chasing && playerAlive)
        {
            agent.speed = runSpeed;
            agent.isStopped = false;
            agent.SetDestination(canSee ? target.position : lastKnownPosition);
        }
        else if (suspicious)
        {
            // Stop and stare while awareness builds
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
            FaceTarget();
        }
        else if (isInvestigating)
        {
            Investigate();
        }
        else
        {
            Wander();
        }

        if (staysInDark != null) HoldAtLight(chasing, canSee);
        UpdateAnimator();
        UpdateFootsteps();
    }

    void UpdateAwareness(bool canSee, float distance, bool alreadyChasing)
    {
        if (canSee && alreadyChasing)
        {
            awareness = 1f;
            return;
        }

        if (canSee)
        {
            float t = Mathf.InverseLerp(closeRange, detectionRange, distance);
            float rate = awarenessGainRate * Mathf.Lerp(closeRangeBoost, farRangeMultiplier, t);
            if (distance > senseRange)
            {
                if (playerCrouch != null && playerCrouch.IsCrouched) rate *= crouchAwarenessMultiplier;
                rate *= PlayerLight;
            }

            awareness = Mathf.Min(1f, awareness + rate * Time.deltaTime);
            glimpsePosition = target.position;
        }
        else if (!alreadyChasing)
        {
            awareness = Mathf.Max(0f, awareness - awarenessDecayRate * Time.deltaTime);
        }
    }
    void UpdateRiser(bool building)
    {
        if (riserSource == null || riserSource.clip == null) return;

        if (building && !riserBuilding)
        {
            riserBuilding = true;
            if (SomeoneElseAware()) return;   // decided once, so it can't start halfway through

            if (riserFade != null) { StopCoroutine(riserFade); riserFade = null; }

            riserSource.volume = riserVolume;
            riserSource.time = Mathf.Clamp(awareness, 0f, 0.95f) * riserSource.clip.length;
            riserSource.Play();
            riserActive = true;
        }
        else if (!building && riserBuilding)
        {
            riserBuilding = false;
            if (!riserActive) return;

            riserActive = false;
            riserFade = StartCoroutine(FadeOutRiser());
        }
    }

    bool SomeoneElseAware()
    {
        foreach (MonsterChase other in all)
            if (other != this && other.awareness > 0f) return true;
        return SpiderBrain.AnyAware;
    }

    IEnumerator FadeOutRiser()
    {
        float start = riserSource.volume;
        for (float t = 0f; t < riserFadeOutTime; t += Time.deltaTime)
        {
            riserSource.volume = Mathf.Lerp(start, 0f, t / riserFadeOutTime);
            yield return null;
        }
        riserSource.Stop();
        riserSource.volume = riserVolume;
        riserFade = null;
    }

    void StopRiser()
    {
        riserBuilding = false;
        riserActive = false;
        if (riserFade != null) { StopCoroutine(riserFade); riserFade = null; }
        if (riserSource != null) riserSource.Stop();
    }
    // Returns whether it still reacts to seeing the player
    bool CheckDarkness(bool canSee, float distance, bool alreadyChasing)
    {
        staysInDark.Check(agent, target);

        if (isRetreating)
        {
            // Only the player getting close, or stepping into the dark mid-chase, interrupts it
            bool interrupted = canSee
                && (distance <= senseRange || (alreadyChasing && !staysInDark.PlayerLit));
            if (interrupted) isRetreating = false;
            return interrupted;
        }

        // Caught in the light, for example when one turns on
        if (staysInDark.HereLit && distance > senseRange && (!alreadyChasing || staysInDark.PlayerLit))
            StartRetreat();

        return canSee && !isRetreating;
    }

    // Stops at the edge of the light, and gives up if a chase is held there too long
    void HoldAtLight(bool chasing, bool canSee)
    {
        if (isRetreating || agent.isStopped || !staysInDark.AheadLit)
        {
            heldTime = 0f;
            return;
        }

        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        if (!chasing) return;

        if (canSee) FaceTarget();
        heldTime += Time.deltaTime;
        if (heldTime < staysInDark.GiveUpTime) return;

        heldTime = 0f;
        awareness = 0f;
        lastSeenTime = -Mathf.Infinity;
        wasChasing = false;
        StartRetreat();
    }

    void StartRetreat()
    {
        if (isRetreating || Time.time < nextRetreatTry) return;
        if (!staysInDark.FindDarkSpot(agent, target, sightMask, out Vector3 spot))
        {
            nextRetreatTry = Time.time + 1f;
            return;
        }

        isRetreating = true;
        isInvestigating = false;
        retreatTimer = 0f;
        agent.isStopped = false;
        agent.SetDestination(spot);
    }

    void Retreat()
    {
        agent.speed = runSpeed;
        bool arrived = !agent.pathPending && agent.remainingDistance < 0.5f;
        agent.isStopped = arrived;
        if (arrived) agent.velocity = Vector3.zero;

        // Hides for a bit once it's there, or gives up if it can't get there
        if (arrived || agent.velocity.sqrMagnitude < 0.01f) retreatTimer += Time.deltaTime;
        if (retreatTimer < staysInDark.HideTime) return;

        isRetreating = false;
        agent.isStopped = true;
        wanderTimer = 0f;
    }

    void Wander()
    {
        agent.speed = walkSpeed;

        bool arrived = !agent.pathPending && agent.remainingDistance < 0.5f;
        if (arrived && !agent.isStopped)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        // Standing still for any reason counts as waiting, not just arriving. A moved
        // crate can re-carve the NavMesh and leave it short of its destination.
        if (arrived || agent.isStopped || agent.velocity.sqrMagnitude < 0.01f)
        {
            wanderTimer += Time.deltaTime;
            if (wanderTimer >= wanderInterval)
            {
                for (int i = 0; i < 5; i++)
                {
                    Vector3 randomPoint = startPosition + Random.insideUnitSphere * wanderRadius;
                    if (!NavMesh.SamplePosition(randomPoint, out NavMeshHit hit, wanderRadius, NavMesh.AllAreas)) continue;
                    if (staysInDark != null && staysInDark.IsLit(hit.position)) continue;

                    agent.SetDestination(hit.position);
                    agent.isStopped = false;
                    if (staysInDark != null) staysInDark.PathChanged();
                    break;
                }
                wanderTimer = 0f;
            }
        }
    }

    bool CanSeePlayer(float distance)
    {
        if (target == null || distance > detectionRange) return false;

        Vector3 eyes = transform.position + Vector3.up * eyeHeight;
        Vector3 aim = target.position + Vector3.up * playerAimHeight;
        Vector3 dir = aim - eyes;

        Vector3 flatDir = new Vector3(dir.x, 0f, dir.z);
        if (distance > senseRange && Vector3.Angle(transform.forward, flatDir) > viewAngle * 0.5f) return false;

        return HasClearLine();
    }

    // Nothing between its eyes and the player
    bool HasClearLine()
    {
        Vector3 eyes = transform.position + Vector3.up * eyeHeight;
        Vector3 dir = target.position + Vector3.up * playerAimHeight - eyes;

        return Physics.Raycast(eyes, dir.normalized, out RaycastHit hit, dir.magnitude + 0.5f,
                sightMask, QueryTriggerInteraction.Ignore)
            && (hit.transform == target || hit.transform.IsChildOf(target));
    }

    bool IsDisturbed(float distance)
    {
        if (target == null) return false;
        if (distance <= senseRange && HasClearLine()) return true;

        if (!FlashlightOnMe(distance))
        {
            flashlightTimer = 0f;
            return false;
        }
        flashlightTimer += Time.deltaTime;
        return flashlightTimer >= flashlightWakeTime;
    }

    bool FlashlightOnMe(float distance)
    {
        FlashlightToggle flashlight = FlashlightToggle.Instance;
        if (distance > flashlightWakeRange || flashlight == null || !flashlight.IsOn) return false;

        // Halfway between the bright middle of the beam and its outer edge
        Light beam = flashlight.Beam;
        float maxAngle = (beam.innerSpotAngle + beam.spotAngle) * 0.25f;

        // Head or middle of the body
        Vector3 head = transform.position + Vector3.up * eyeHeight;
        Vector3 middle = transform.position + Vector3.up * (eyeHeight * 0.5f);
        Vector3 from = beam.transform.position;
        bool inBeam = Vector3.Angle(beam.transform.forward, head - from) <= maxAngle
            || Vector3.Angle(beam.transform.forward, middle - from) <= maxAngle;

        return inBeam && HasClearLine();
    }

    // Public so scripted events can wake it too
    public void WakeUp()
    {
        if (!dormant) return;
        dormant = false;
        stuckAnchor = transform.position;
        stuckSince = Time.time;
        if (eyeGlow != null) eyeGlow.SetOn();
    }

    void FaceTarget()
    {
        Vector3 dir = target.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), Time.deltaTime * 8f);
    }

    IEnumerator AttackRoutine()
    {
        isAttacking = true;
        float attackStart = Time.time;
        animator.SetFloat("Speed", 0f);
        animator.SetTrigger("Attack");

        // Swing whoosh, timed to the downswing
        float soundDelay = Mathf.Min(swingSoundDelay, hitDelay);
        yield return new WaitForSeconds(soundDelay);
        if (voiceSource != null && swingClip != null)
            voiceSource.PlayOneShot(swingClip, swingVolume);

        // Hit window: checks every frame until it connects or the window closes
        yield return new WaitForSeconds(hitDelay - soundDelay);
        hitActive = true;
        float windowEnd = Time.time + hitWindow;
        do
        {
            if (CheckHit()) break;
            yield return null;
        } while (Time.time < windowEnd);
        hitActive = false;

        // Finish out the rest of the attack
        yield return new WaitForSeconds(Mathf.Max(0f, attackDuration - (Time.time - attackStart)));

        lastAttackTime = Time.time;
        if (target != null && (playerHealth == null || !playerHealth.IsDead))
        {
            lastSeenTime = Time.time;
            lastKnownPosition = target.position;
        }
        isAttacking = false;
        agent.isStopped = false;
    }

    bool CheckHit()
    {
        if (target == null || playerHealth == null) return false;

        bool armed = weaponHitbox != null && weaponHitbox.transform.IsChildOf(transform);
        bool hit = armed ? weaponHitbox.Touches(target) : InHitArc();
        if (!hit) return false;

        if (voiceSource != null && impactClip != null)
            voiceSource.PlayOneShot(impactClip);
        playerHealth.TakeDamage(damage, transform.position);
        return true;
    }

    bool InHitArc()
    {
        Vector3 toPlayer = target.position - transform.position;
        toPlayer.y = 0f;

        bool hit = toPlayer.magnitude <= hitRange
            && Vector3.Angle(transform.forward, toPlayer) <= hitAngle;

        // Green line = hit, red = miss (Scene view, or Game view with Gizmos on)
        if (showHitDebug)
            Debug.DrawLine(transform.position + Vector3.up, target.position + Vector3.up,
                hit ? Color.green : Color.red, 1f);
        return hit;
    }

    void UpdateAnimator()
    {
        float speed = agent.isStopped ? 0f : agent.desiredVelocity.magnitude;
        if (!agent.pathPending && agent.remainingDistance < 0.5f)
            speed = 0f;
        animator.SetFloat("Speed", speed);
    }

    void UpdateFootsteps()
    {
        if (footsteps == null) return;

        bool moving = agent.velocity.magnitude > 0.1f;
        if (moving && !footsteps.isPlaying) footsteps.Play();
        else if (!moving && footsteps.isPlaying) footsteps.Stop();
    }

    // Always drawn: lights up the hit wedge only while the window is open
    void OnDrawGizmos()
    {
        if (!showHitDebug || !hitActive || weaponHitbox != null) return;
        Gizmos.color = Color.magenta;
        if (weaponHitbox == null) DrawHitWedge(0.1f);
    }

    // Drawn when selected: sight, attack trigger range, hit area
    void OnDrawGizmosSelected()
    {

        // Awareness bar: grows and goes yellow to red as it notices the player
        if (showAwarenessDebug && Application.isPlaying && enabled && awareness > 0f)
        {
            Gizmos.color = Color.Lerp(Color.yellow, Color.red, awareness);
            Vector3 bottom = transform.position + Vector3.up * (eyeHeight + 0.6f);
            Gizmos.DrawCube(bottom + Vector3.up * (awareness * 0.5f), new Vector3(0.1f, awareness, 0.1f));
        }

        // Sight (yellow)
        Vector3 eyes = transform.position + Vector3.up * eyeHeight;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectionRange);
        Vector3 left = Quaternion.Euler(0, -viewAngle * 0.5f, 0) * transform.forward;
        Vector3 right = Quaternion.Euler(0, viewAngle * 0.5f, 0) * transform.forward;
        Gizmos.DrawRay(eyes, left * detectionRange);
        Gizmos.DrawRay(eyes, right * detectionRange);

        // Attack trigger range (orange): how close before he starts swinging
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, attackRange);

        // Hit area (red): where you must be while the window is open
        Gizmos.color = Color.red;
        DrawHitWedge(0.1f);
    }

    void DrawHitWedge(float height)
    {
        Vector3 origin = transform.position + Vector3.up * height;
        Vector3 prev = origin + Quaternion.Euler(0, -hitAngle, 0) * transform.forward * hitRange;
        Gizmos.DrawLine(origin, prev);
        for (int i = 1; i <= 20; i++)
        {
            float a = Mathf.Lerp(-hitAngle, hitAngle, i / 20f);
            Vector3 next = origin + Quaternion.Euler(0, a, 0) * transform.forward * hitRange;
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
        Gizmos.DrawLine(prev, origin);
    }

    void OnSpotted()
    {
        nextChaseSoundTime = Time.time + Random.Range(chaseSoundInterval.x, chaseSoundInterval.y);
        if (voiceSource == null || spottedSting == null) return;
        if (Time.time < lastStingTime + stingCooldown) return;
        voiceSource.PlayOneShot(spottedSting);
        lastStingTime = Time.time;
    }

    void HearNoise(Vector3 position)
    {
        if (Time.time - lastSeenTime <= loseTrackTime) return; // already chasing, ignore
        WakeUp();
        SetAsleep(false);
        StartInvestigate(position);
    }

    void StartInvestigate(Vector3 position)
    {
        if (isRetreating) return;
        if (NavMesh.SamplePosition(position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            isInvestigating = true;
            investigateTimer = 0f;
            agent.isStopped = false;
            agent.SetDestination(hit.position);
        }
    }

    void Investigate()
    {
        agent.speed = investigateSpeed;

        // Pause on arrival, un-pause if it still has distance to cover
        bool arrived = !agent.pathPending && agent.remainingDistance < 0.5f;
        if (arrived && !agent.isStopped)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
        else if (!arrived && agent.isStopped)
        {
            agent.isStopped = false;
        }

        // Also gives up if it can't get there
        if (arrived || agent.velocity.sqrMagnitude < 0.01f)
        {
            investigateTimer += Time.deltaTime;
            if (investigateTimer >= investigateWaitTime)
            {
                isInvestigating = false;
                wanderTimer = 0f;
            }
        }
    }

    void HandleDamaged(int amount, Vector3 hitPoint)
    {
        NoticePlayer();
        Interrupt(staggerDuration);
    }

    // No damage. Stuns if allowed, otherwise only nudges it back
    public void GetShoved(Vector3 direction, float distance, bool canStun)
    {
        if (!enabled) return;   // dead

        NoticePlayer();
        if (canStun && Time.time >= shoveImmuneUntil)
        {
            shoveImmuneUntil = Time.time + shoveStunDuration + shoveImmuneTime;
            Interrupt(shoveStunDuration);
            lastAttackTime = Time.time;
        }

        if (knockbackCoroutine != null) StopCoroutine(knockbackCoroutine);
        knockbackCoroutine = StartCoroutine(Knockback(direction * distance));
    }

    void NoticePlayer()
    {
        WakeUp();
        SetAsleep(false);
        StopRiser();

        if (target == null || DevCheats.IsOn(DevCheat.Invisible)) return;
        awareness = 1f;
        lastSeenTime = Time.time;
        lastKnownPosition = target.position;
        isInvestigating = false;
    }

    // Cancels a swing in progress and staggers
    void Interrupt(float duration)
    {
        if (attackCoroutine != null)
        {
            StopCoroutine(attackCoroutine);
            attackCoroutine = null;
            isAttacking = false;
            hitActive = false;
            lastAttackTime = Time.time;
            animator.ResetTrigger("Attack");
        }

        // Before the stagger, so it stands still first and then retreats
        if (staysInDark != null && staysInDark.PlayerLit) StartRetreat();

        if (staggerCoroutine != null) StopCoroutine(staggerCoroutine);
        staggerCoroutine = StartCoroutine(StaggerRoutine(duration));
    }

    // agent.Move keeps it on the NavMesh, so it can't go through walls
    IEnumerator Knockback(Vector3 offset)
    {
        float t = 0f;
        while (t < 1f)
        {
            float next = Mathf.Min(1f, t + Time.deltaTime / knockbackTime);
            if (agent.enabled && agent.isOnNavMesh) agent.Move(offset * (next - t));
            t = next;
            yield return null;
        }
        knockbackCoroutine = null;
    }

    IEnumerator StaggerRoutine(float duration)
    {
        isStaggered = true;
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        animator.SetFloat("Speed", 0f);
        string hitState = hitStates[Random.Range(0, hitStates.Length)];
        animator.CrossFade(hitState, 0.1f, 0, 0f);

        yield return new WaitForSeconds(duration);
        if (target != null && (playerHealth == null || !playerHealth.IsDead))
        {
            lastSeenTime = Time.time;
            lastKnownPosition = target.position;
        }
        isStaggered = false;
        agent.isStopped = false;
        staggerCoroutine = null;
    }

    void HandleDied()
    {
        SetAsleep(false);
        if (headLook != null) headLook.SetTracking(false);
        StopRiser();
        StopAllCoroutines();
        isAttacking = false;
        isStaggered = false;
        hitActive = false;

        agent.isStopped = true;
        agent.velocity = Vector3.zero;
        agent.enabled = false;

        animator.ResetTrigger("Attack");
        animator.ResetTrigger("Hit");
        animator.SetFloat("Speed", 0f);
        string state = deathStates[Random.Range(0, deathStates.Length)];
        animator.CrossFade(state, 0.1f);

        if (voiceSource != null && deathClip != null)
        {
            voiceSource.Stop();                 // cut any chase sound mid-play
            voiceSource.PlayOneShot(deathClip);
        }

        if (chaseSource != null) chaseSource.Stop();

        if (ambientSource != null) ambientSource.Stop();

        if (bodyCollider != null) bodyCollider.enabled = false;

        StartCoroutine(BodyFallRoutine());

        enabled = false;
    }

    IEnumerator BodyFallRoutine()
    {
        yield return new WaitForSeconds(bodyFallDelay);
        if (voiceSource != null && bodyFallClip != null)
            voiceSource.PlayOneShot(bodyFallClip);
    }
    public void Revive()
    {
        enabled = true;                                   // OnEnable re-subscribes to health/hearing
        dormant = false;
        isRetreating = false;
        if (bodyCollider != null) bodyCollider.enabled = true;

        agent.enabled = true;
        agent.Warp(transform.position);
        agent.isStopped = false;

        // Comes back already hunting the player
        awareness = 1f;
        lastSeenTime = Time.time;
        lastKnownPosition = target != null ? target.position : transform.position;
        isInvestigating = false;

        if (ambientSource != null) ambientSource.Play();
    }

    // ---- Stuck report (debug only, never changes behaviour) ----

    void CheckStuck()
    {
        // Moving more than half a metre, or finishing an attack, counts as progress
        if ((transform.position - stuckAnchor).sqrMagnitude > 0.25f)
        {
            stuckAnchor = transform.position;
            stuckSince = Time.time;
        }
        stuckSince = Mathf.Max(stuckSince, lastAttackTime);

        float normalWait = Mathf.Max(wanderInterval, investigateWaitTime);
        if (Time.time - stuckSince < normalWait + stuckTime) return;

        stuckLogged = true;
        LogStuckReport();
    }

    void LogStuckReport()
    {
        float distance = target != null
            ? Vector3.Distance(transform.position, target.position)
            : Mathf.Infinity;
        bool canSee = CanSeePlayer(distance);
        bool chasing = Time.time - lastSeenTime <= loseTrackTime;

        string state = isAttacking ? "Attacking"
            : isStaggered ? "Staggered"
            : chasing ? "Chasing"
            : canSee && awareness >= suspiciousThreshold ? "Suspicious (staring)"
            : isInvestigating ? "Investigating"
            : "Wandering";

        string report = $"state: {state}, awareness {awareness:F2}, sees player: {canSee}, player distance {distance:F1}\n"
            + $"position: {transform.position}, wander timer {wanderTimer:F1}/{wanderInterval}\n";
        string cause;

        if (!agent.enabled || !agent.isOnNavMesh)
        {
            cause = "NOT ON THE NAVMESH";
            report += $"agent enabled: {agent.enabled}, on NavMesh: {agent.isOnNavMesh}\n";
        }
        else
        {
            float remaining = agent.remainingDistance;
            bool hasFurtherToGo = !agent.pathPending && remaining >= 0.5f;

            if (isAttacking || isStaggered)
                cause = "LOGIC: attack/stagger started and never finished";
            else if (agent.isStopped && hasFurtherToGo)
                cause = "LOGIC: agent is paused partway along a path";
            else if (hasFurtherToGo && remaining <= agent.stoppingDistance + 0.05f)
                cause = "SETTING: Stopping Distance is too big, it must be under 0.5";
            else if (agent.speed <= 0.01f)
                cause = "SETTING: move speed is 0";
            else if (agent.pathPending)
                cause = "PATH: still waiting for a path";
            else if (agent.pathStatus != NavMeshPathStatus.PathComplete)
                cause = "PATH: can't fully reach its destination";
            else if (hasFurtherToGo && agent.desiredVelocity.magnitude > 0.1f)
                cause = "BLOCKED: trying to move but something is holding it (see nearby)";
            else
                cause = "UNCLEAR: see details";

            report += $"isStopped: {agent.isStopped}, speed {agent.speed}, "
                + $"wants to move {agent.desiredVelocity.magnitude:F2}, actually moving {agent.velocity.magnitude:F2}\n"
                + $"destination: {agent.destination}, remaining {remaining:F2}, stopping distance {agent.stoppingDistance}\n"
                + $"path: {agent.pathStatus}, has path {agent.hasPath}, pending {agent.pathPending}\n";

            // Cyan line to where it was trying to go (Scene view, or Game view with Gizmos on)
            Debug.DrawLine(transform.position, agent.destination, Color.cyan, 30f);
        }

        report += $"nearby: {NearbyColliders()}";

        // Passing gameObject means clicking the log highlights this enemy
        Debug.LogWarning($"[STUCK] {name}: {cause}\n{report}", gameObject);
    }

    string NearbyColliders()
    {
        float radius = agent.radius + 0.3f;
        Vector3 bottom = transform.position + Vector3.up * (radius + 0.1f);   // skips most of the floor
        Vector3 top = transform.position + Vector3.up * Mathf.Max(radius + 0.1f, agent.height - radius);

        string names = "";
        foreach (Collider c in Physics.OverlapCapsule(bottom, top, radius, ~0, QueryTriggerInteraction.Ignore))
        {
            if (c.transform.IsChildOf(transform)) continue;
            if (names != "") names += ", ";
            names += $"{c.name} ({LayerMask.LayerToName(c.gameObject.layer)})";
        }
        return names == "" ? "nothing" : names;
    }
    public void SetAsleep(bool sleep)
    {
        if (asleep == sleep) return;
        asleep = sleep;
        animator.enabled = !sleep;

        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.isStopped = sleep;
            if (sleep) agent.velocity = Vector3.zero;
        }

        if (sleep)
        {
            if (footsteps != null) footsteps.Stop();
            if (headLook != null) headLook.SetTracking(false);
        }
        else
        {
            stuckAnchor = transform.position;
            stuckSince = Time.time;
        }
    }
    // How lit the player is, 0 to 1. Counts as fully lit if there's no PlayerLightLevel
    float PlayerLight => PlayerLightLevel.Instance != null ? PlayerLightLevel.Instance.Level : 1f;
}