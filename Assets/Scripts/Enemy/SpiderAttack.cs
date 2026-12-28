using System.Collections;
using UnityEngine;

// Hurts the player: a lunge on the floor, and landing on them from a drop.
// Something else decides when to try (test driver for now, SpiderBrain later).
[RequireComponent(typeof(SpiderMovement))]
public class SpiderAttack : MonoBehaviour
{
    [Header("Lunge")]
    [SerializeField] private int lungeDamage = 34;
    [Tooltip("Starts a lunge when the player is this close")]
    [SerializeField] private float lungeRange = 2.5f;
    [Tooltip("Rears up this long first. This is the player's warning")]
    [SerializeField] private float windup = 0.5f;
    [Tooltip("Stops tracking the player this long before it jumps, so it can be dodged")]
    [SerializeField] private float aimLock = 0.15f;
    [SerializeField] private float lungeTime = 0.3f;
    [SerializeField] private float lungeHeight = 0.5f;
    [Tooltip("Lands this short of where the player was standing")]
    [SerializeField] private float stopShort = 0.6f;
    [SerializeField] private float recover = 0.6f;
    [SerializeField] private float cooldown = 2f;
    [Tooltip("Shortest time between two different spiders starting a lunge")]
    [SerializeField] private float groupGap = 0.8f;

    [Header("Bite (checked during the lunge)")]
    [SerializeField] private float biteRange = 1.2f;
    [Tooltip("Degrees each side of straight ahead")]
    [SerializeField] private float biteAngle = 60f;

    [Header("Strike (while clinging to something, no jump)")]
    [SerializeField] private int strikeDamage = 34;
    [Tooltip("Reach from its body to the nearest part of the player")]
    [SerializeField] private float strikeRange = 1.3f;
    [SerializeField] private float strikeWindup = 0.45f;

    [Header("Drop")]
    [SerializeField] private int dropDamage = 34;
    [Tooltip("Hits the player if it lands within this distance")]
    [SerializeField] private float dropHitRadius = 1.4f;

    [Header("Audio (all optional)")]
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private AudioClip windupClip;
    [SerializeField] private AudioClip lungeClip;
    [SerializeField] private AudioClip biteClip;

    private SpiderMovement movement;
    private SpiderLegs legs;
    private EnemyHealth health;
    private Transform player;
    private PlayerHealth playerHealth;
    private float nextLunge;
    private static float lastGroupLunge = -1000f;

    public bool IsBusy { get; private set; }

    private void Awake()
    {
        movement = GetComponent<SpiderMovement>();
        legs = GetComponent<SpiderLegs>();
        health = GetComponent<EnemyHealth>();
    }

    private void OnEnable()
    {
        movement.Landed += HandleLanded;
        if (health != null) health.OnDied += HandleDied;
    }

    private void OnDisable()
    {
        movement.Landed -= HandleLanded;
        if (health != null) health.OnDied -= HandleDied;
        IsBusy = false;
    }

    // Lunges if the player is close enough and it's ready. Safe to call every frame.
    public bool TryLunge()
    {
        if (IsBusy || Time.time < nextLunge || movement.IsStaggered || !FindPlayer()) return false;

        Vector3 offset = player.position - transform.position;
        if (Mathf.Abs(offset.y) > 1f || Flat(offset).magnitude > lungeRange) return false;
        if (!movement.CanLunge(player.position)) return false;

        // Take turns. The second check covers the clock restarting between plays
        float sinceGroup = Time.time - lastGroupLunge;
        if (sinceGroup >= 0f && sinceGroup < groupGap) return false;
        lastGroupLunge = Time.time;

        StartCoroutine(LungeRoutine());
        return true;
    }

    // For reaching a player who's up on something. Safe to call every frame.
    public bool TryStrike()
    {
        if (IsBusy || Time.time < nextLunge || movement.IsStaggered || !movement.IsCrawling || movement.IsFalling) return false;
        if (!FindPlayer() || !CanReach(strikeRange)) return false;

        float sinceGroup = Time.time - lastGroupLunge;
        if (sinceGroup >= 0f && sinceGroup < groupGap) return false;
        lastGroupLunge = Time.time;

        StartCoroutine(StrikeRoutine());
        return true;
    }

    private IEnumerator StrikeRoutine()
    {
        IsBusy = true;
        movement.Stop();
        legs.Threaten(true);
        Play(windupClip);

        for (float t = 0f; t < strikeWindup; t += Time.deltaTime)
        {
            if (movement.IsStaggered || movement.IsFalling)
            {
                Finish();
                yield break;
            }
            movement.Watch(player.position);
            yield return null;
        }

        // Snap toward them, and it only hurts if they're still there
        legs.Threaten(false);
        legs.Jolt(player.position + Vector3.up * 0.8f - movement.BodyCenter, 0.6f);
        Play(lungeClip);
        yield return new WaitForSeconds(0.08f);

        if (!movement.IsFalling && !playerHealth.IsDead && CanReach(strikeRange * 1.15f))
        {
            Play(biteClip);
            playerHealth.TakeDamage(strikeDamage, transform.position);
        }

        yield return new WaitForSeconds(recover);
        Finish();
    }

    private bool CanReach(float range)
    {
        // Nearest point between the player's feet and head
        Vector3 from = movement.BodyCenter;
        Vector3 nearest = player.position;
        nearest.y = Mathf.Clamp(from.y, player.position.y + 0.1f, player.position.y + 1.6f);
        if (Vector3.Distance(from, nearest) > range) return false;

        // Not through walls. Any part of the player it can see will do
        for (float height = 0.2f; height < 1.7f; height += 0.7f)
        {
            Vector3 offset = player.position + Vector3.up * height - from;
            if (!Physics.Raycast(from, offset.normalized, offset.magnitude, legs.GroundMask, QueryTriggerInteraction.Ignore)) return true;
        }
        return false;
    }

    private IEnumerator LungeRoutine()
    {
        IsBusy = true;
        movement.Stop();
        legs.Threaten(true);
        Play(windupClip);

        Vector3 aim = player.position;
        for (float t = 0f; t < windup; t += Time.deltaTime)
        {
            // Shooting it hard enough to stagger it cancels the lunge
            if (movement.IsStaggered)
            {
                Finish();
                yield break;
            }

            if (t < windup - aimLock)
            {
                aim = player.position;
                movement.Watch(aim);
            }
            yield return null;
        }

        legs.Threaten(false);
        Play(lungeClip);

        Vector3 offset = Flat(aim - transform.position);
        float distance = Mathf.Clamp(offset.magnitude - stopShort, 0.4f, lungeRange);
        movement.Lunge(offset.normalized * distance, lungeTime, lungeHeight);

        bool bitten = false;
        while (movement.IsLunging)
        {
            if (!bitten && CanBite())
            {
                bitten = true;
                Play(biteClip);
                playerHealth.TakeDamage(lungeDamage, transform.position);
            }
            yield return null;
        }

        yield return new WaitForSeconds(recover);
        Finish();
    }

    private void Finish()
    {
        legs.Threaten(false);
        nextLunge = Time.time + cooldown;
        IsBusy = false;
    }

    private bool CanBite()
    {
        if (playerHealth == null || playerHealth.IsDead) return false;
        Vector3 offset = player.position - transform.position;
        return Mathf.Abs(offset.y) < 1.5f
            && Flat(offset).magnitude <= biteRange
            && Vector3.Angle(transform.forward, Flat(offset)) <= biteAngle;
    }

    private void HandleLanded()
    {
        // Only a drop it chose to make. Being shot down doesn't count
        if (!movement.WasDropAttack || !FindPlayer()) return;

        Vector3 offset = player.position - transform.position;
        if (Mathf.Abs(offset.y) > 1.5f || Flat(offset).magnitude > dropHitRadius) return;

        Play(biteClip);
        playerHealth.TakeDamage(dropDamage, transform.position);
    }

    private void HandleDied()
    {
        StopAllCoroutines();
        legs.Threaten(false);
        enabled = false;
    }

    private bool FindPlayer()
    {
        if (player == null && BootstrapLoader.Instance != null && BootstrapLoader.Instance.Player != null)
        {
            player = BootstrapLoader.Instance.Player;
            playerHealth = player.GetComponent<PlayerHealth>();
        }
        return player != null && playerHealth != null && !playerHealth.IsDead;
    }

    private static Vector3 Flat(Vector3 v)
    {
        return Vector3.ProjectOnPlane(v, Vector3.up);
    }

    private void Play(AudioClip clip)
    {
        if (voiceSource != null && clip != null) voiceSource.PlayOneShot(clip);
    }
    // Shoved: drops whatever attack it was doing
    public void Cancel()
    {
        if (!IsBusy) return;
        StopAllCoroutines();
        Finish();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f);     // orange: starts a lunge
        Gizmos.DrawWireSphere(transform.position, lungeRange);
        Gizmos.color = Color.red;                   // red: bite reach
        Gizmos.DrawWireSphere(transform.position, biteRange);
    }
}