using System.Collections;
using UnityEngine;

// What the spider's body does when EnemyHealth says it was hit or killed.
// No animation clips: flinches, falls and the death curl are all done in script.
[RequireComponent(typeof(EnemyHealth))]
public class SpiderDamage : MonoBehaviour
{
    [Header("Flinch")]
    [Tooltip("How far the body gets knocked by a hit (multiple of leg length)")]
    [SerializeField] private float jolt = 0.25f;
    [SerializeField] private float staggerTime = 0.35f;
    [Tooltip("Shortest time between staggers, so fast shooting can't lock it in place")]
    [SerializeField] private float staggerCooldown = 1.5f;

    [Header("Shot off walls and ceilings")]
    [Tooltip("Damage in one shot (all shotgun pellets added up) that makes it lose its grip")]
    [SerializeField] private int knockOffDamage = 40;
    [Tooltip("How long it's stunned after hitting the floor")]
    [SerializeField] private float knockOffStun = 1f;

    [Header("Audio (all optional)")]
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private AudioClip[] hurtClips;
    [SerializeField] private AudioClip deathClip;
    [SerializeField] private AudioClip landClip;

    private EnemyHealth health;
    private SpiderMovement movement;
    private SpiderLegs legs;
    private float lastStagger = -Mathf.Infinity;
    private float lastHit = -Mathf.Infinity;
    private int recentDamage;

    private void Awake()
    {
        health = GetComponent<EnemyHealth>();
        movement = GetComponent<SpiderMovement>();
        legs = GetComponent<SpiderLegs>();
    }

    private void OnEnable()
    {
        health.OnDamaged += HandleDamaged;
        health.OnDied += HandleDied;
        movement.Landed += HandleLanded;
    }

    private void OnDisable()
    {
        health.OnDamaged -= HandleDamaged;
        health.OnDied -= HandleDied;
        movement.Landed -= HandleLanded;
    }

    private void HandleDamaged(int amount, Vector3 hitPoint)
    {
        // Shotgun pellets arrive one by one, so add up anything that lands together
        bool newShot = Time.time - lastHit > 0.1f;
        if (newShot) recentDamage = 0;
        recentDamage += amount;
        lastHit = Time.time;

        if (newShot)
        {
            legs.Jolt(movement.BodyCenter - hitPoint, jolt);
            if (hurtClips != null && hurtClips.Length > 0) Play(hurtClips[Random.Range(0, hurtClips.Length)]);
        }

        if (recentDamage >= knockOffDamage && movement.IsClimbing)
        {
            movement.KnockOff(knockOffStun);
        }
        else if (Time.time - lastStagger >= staggerCooldown)
        {
            lastStagger = Time.time;
            movement.Stagger(staggerTime);
        }
    }

    private void HandleDied()
    {
        SpiderTestDriver driver = GetComponent<SpiderTestDriver>();
        if (driver != null) driver.enabled = false;

        if (voiceSource != null) voiceSource.Stop();
        Play(deathClip);
        movement.Die();
        StartCoroutine(SettleCorpse());
    }

    private void HandleLanded()
    {
        Play(landClip);
    }

    // Once the twitching is over there's nothing left to update
    private IEnumerator SettleCorpse()
    {
        while (movement.IsFalling) yield return null;
        yield return new WaitForSeconds(6f);
        legs.enabled = false;
    }

    private void Play(AudioClip clip)
    {
        if (voiceSource != null && clip != null) voiceSource.PlayOneShot(clip);
    }
}