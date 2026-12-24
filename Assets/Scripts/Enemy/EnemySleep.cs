using UnityEngine;

// Goes on enemies that use MonsterChase.
// Alive: stops everything while the player is far away. Dead: turns the Animator off once the body has settled.
[RequireComponent(typeof(MonsterChase))]
public class EnemySleep : MonoBehaviour
{
    [Tooltip("Falls asleep past this distance. Never goes below its detection range")]
    [SerializeField] private float sleepDistance = 30f;

    private const float CheckEvery = 0.5f;
    private const float WakeMargin = 3f;    // wakes this much closer than it falls asleep, so it can't flicker

    private MonsterChase chase;
    private EnemyHealth health;
    private HeadlessRevive revive;
    private Animator animator;
    private SkinnedMeshRenderer[] meshes;
    private Transform player;
    private float nextCheck;
    private float deadSince = -1f;

    private void Start()
    {
        chase = GetComponent<MonsterChase>();
        health = GetComponent<EnemyHealth>();
        revive = GetComponent<HeadlessRevive>();
        animator = GetComponent<Animator>();
        meshes = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        player = BootstrapLoader.Instance.Player;

        nextCheck = Time.time + Random.value * CheckEvery;   // so they don't all check on the same frame
    }

    private void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + CheckEvery;

        if (health != null && health.IsDead)
        {
            CheckBody();
            return;
        }

        deadSince = -1f;
        CheckDistance();
    }

    private void CheckDistance()
    {
        if (player == null) return;

        float sleepAt = Mathf.Max(sleepDistance, chase.detectionRange + WakeMargin);
        float distance = Vector3.Distance(transform.position, player.position);

        if (chase.IsAsleep)
        {
            if (distance < sleepAt - WakeMargin || IsOnScreen()) chase.SetAsleep(false);
        }
        else if (distance > sleepAt && chase.CanSleep && !IsOnScreen())
        {
            chase.SetAsleep(true);
        }
    }

    // So the player never sees one frozen at the end of a long hallway
    private bool IsOnScreen()
    {
        foreach (SkinnedMeshRenderer mesh in meshes)
            if (mesh != null && mesh.isVisible) return true;
        return false;
    }

    private void CheckBody()
    {
        // Might still get back up, so it needs its Animator
        if (deadSince < 0f || (revive != null && revive.Pending))
        {
            deadSince = Time.time;
            return;
        }

        if (!animator.enabled || Time.time - deadSince < 1f) return;

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        bool finished = !animator.IsInTransition(0) && !state.loop && state.normalizedTime >= 1f;
        if (finished) animator.enabled = false;    // keeps the last pose
    }
}