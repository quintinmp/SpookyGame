using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// One of the small invisible enemies in the dark. Has to be a child of a DarkPack.
// Player in light: wanders in the dark and ignores them. Player in the dark: runs at them and attacks.
// Used instead of MonsterChase. Getting shot doesn't affect it.
[RequireComponent(typeof(NavMeshAgent))]
public class DarkEnemy : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float walkSpeed = 1f;
    [SerializeField] private float runSpeed = 6f;
    [SerializeField] private float wanderRadius = 6f;
    [Tooltip("Random pause between walks, in seconds")]
    [SerializeField] private Vector2 wanderPause = new Vector2(1f, 4f);
    [Tooltip("How far ahead on its path it checks for light, in meters")]
    [SerializeField] private float lookAhead = 1f;

    [Header("Attack")]
    [Tooltip("Starts an attack this close")]
    [SerializeField] private float attackRange = 1.3f;
    [Tooltip("The attack connects if the player is still this close")]
    [SerializeField] private float hitRange = 1.8f;
    [Tooltip("Seconds into the attack when it hits")]
    [SerializeField] private float hitDelay = 0.4f;
    [SerializeField] private float attackDuration = 1f;
    [SerializeField] private float attackCooldown = 0.5f;
    [SerializeField] private int damage = 34;
    [Tooltip("Layers it can't attack through, like walls and fences")]
    [SerializeField] private LayerMask walls;

    [Header("Audio (optional)")]
    [SerializeField] private AudioSource footsteps;
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private AudioClip swingClip;
    [SerializeField] private AudioClip impactClip;

    private const float CheckEvery = 0.1f;
    private const float HitHeight = 2f;     // how far above or below it the player can be

    private DarkPack pack;
    private NavMeshAgent agent;
    private Animator animator;
    private EnemyEyeGlow eyeGlow;
    private AnimatronicLook headLook;
    private bool hunting;
    private bool aheadLit;
    private float nextCheck;
    private float pauseUntil;
    private float nextAttackTime;

    public NavMeshAgent Agent => agent;
    public bool IsAttacking { get; private set; }
    public float BlockedTime { get; private set; }  // how long light has kept it from the player

    private void Awake()
    {
        pack = GetComponentInParent<DarkPack>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        eyeGlow = GetComponent<EnemyEyeGlow>();
        headLook = GetComponent<AnimatronicLook>();

        if (pack == null)
        {
            Debug.LogError($"{name} has to be a child of a DarkPack", this);
            enabled = false;
        }
    }

    private void OnDisable()
    {
        // Turning the object off kills the attack coroutine
        StopAllCoroutines();
        IsAttacking = false;
    }

    private void Update()
    {
        if (pack.Player == null || !agent.isOnNavMesh) return;

        if (DevCheats.IsOn(DevCheat.PauseAI))
        {
            Stop();
            UpdateMovementEffects();
            return;
        }

        if (hunting != pack.PlayerInDark) SetHunting(pack.PlayerInDark);

        if (!IsAttacking)
        {
            if (hunting) Hunt();
            else Wander();
        }

        UpdateMovementEffects();
    }

    private void SetHunting(bool value)
    {
        hunting = value;
        aheadLit = false;
        nextCheck = 0f;
        BlockedTime = 0f;
        pauseUntil = Time.time + Random.Range(wanderPause.x, wanderPause.y);

        if (eyeGlow != null) eyeGlow.SetAware(value);
        if (headLook != null) headLook.SetTracking(value);
        if (!value) agent.ResetPath();
    }

    private void Hunt()
    {
        Vector3 target = pack.Player.position;

        if (CanReach(attackRange))
        {
            Stop();
            BlockedTime = 0f;
            Face(target);
            if (Time.time >= nextAttackTime) StartCoroutine(AttackRoutine());
            return;
        }

        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + CheckEvery;
            CheckAhead();
            agent.SetDestination(target);
        }

        if (aheadLit)
        {
            Stop();
            Face(target);
            BlockedTime += Time.deltaTime;
            return;
        }

        BlockedTime = 0f;
        agent.speed = runSpeed;
        agent.isStopped = false;
    }

    private void Wander()
    {
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + CheckEvery;
            CheckAhead();
        }

        // Arrived, or its path goes into light: wait a bit, then pick somewhere else
        bool walking = agent.pathPending || (agent.hasPath && agent.remainingDistance > 0.5f);
        if (walking && !aheadLit)
        {
            pauseUntil = Time.time + Random.Range(wanderPause.x, wanderPause.y);
            return;
        }

        Stop();
        if (Time.time < pauseUntil) return;

        if (pack.FindWanderSpot(this, wanderRadius, out Vector3 spot))
        {
            agent.speed = walkSpeed;
            agent.isStopped = false;
            agent.SetDestination(spot);
            aheadLit = false;
        }
        pauseUntil = Time.time + Random.Range(wanderPause.x, wanderPause.y);
    }

    // Is the next bit of its path in light
    private void CheckAhead()
    {
        if (agent.pathPending) return;

        aheadLit = false;
        if (!agent.hasPath) return;

        agent.SamplePathPosition(NavMesh.AllAreas, lookAhead, out NavMeshHit hit);
        aheadLit = pack.IsLit(hit.position);
    }

    private IEnumerator AttackRoutine()
    {
        IsAttacking = true;
        animator.SetTrigger("Attack");
        Play(swingClip);

        yield return new WaitForSeconds(hitDelay);

        // Getting to light in time saves the player
        if (pack.PlayerInDark && pack.PlayerHealth != null && CanReach(hitRange))
        {
            pack.PlayerHealth.TakeDamage(damage, transform.position);
            Play(impactClip);
        }

        yield return new WaitForSeconds(Mathf.Max(0f, attackDuration - hitDelay));
        nextAttackTime = Time.time + attackCooldown;
        IsAttacking = false;
    }

    private bool CanReach(float range)
    {
        Vector3 target = pack.Player.position;
        if (DarkPack.FlatDistance(transform.position, target) > range) return false;
        if (Mathf.Abs(target.y - transform.position.y) > HitHeight) return false;

        return !Physics.Linecast(transform.position + Vector3.up * 0.5f, target + Vector3.up * 0.5f,
            walls, QueryTriggerInteraction.Ignore);
    }

    // Called by the pack to move it somewhere else instantly
    public void PlaceAt(Vector3 spot)
    {
        if (!agent.Warp(spot)) return;

        agent.ResetPath();
        transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
        aheadLit = false;
        nextCheck = 0f;
        pauseUntil = 0f;
        BlockedTime = 0f;
    }

    private void Stop()
    {
        agent.isStopped = true;
        agent.velocity = Vector3.zero;
    }

    private void Face(Vector3 target)
    {
        Vector3 direction = target - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.001f) return;
        transform.rotation = Quaternion.Slerp(transform.rotation,
            Quaternion.LookRotation(direction), Time.deltaTime * 12f);
    }

    private void UpdateMovementEffects()
    {
        animator.SetFloat("Speed", agent.isStopped ? 0f : agent.desiredVelocity.magnitude);

        if (footsteps == null) return;
        bool moving = agent.velocity.magnitude > 0.1f;
        if (moving && !footsteps.isPlaying) footsteps.Play();
        else if (!moving && footsteps.isPlaying) footsteps.Stop();
    }

    private void Play(AudioClip clip)
    {
        if (voiceSource != null && clip != null) voiceSource.PlayOneShot(clip);
    }
}