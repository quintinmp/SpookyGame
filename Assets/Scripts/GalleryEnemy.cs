using System.Collections;
using UnityEngine;

// Walk animation + death for a gallery walker. Stands in for the parts of MonsterChase it needs.
[RequireComponent(typeof(GalleryMover))]
public class GalleryEnemy : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private string speedParam = "Speed";
    [SerializeField] private AudioSource footsteps;            // optional looping footstep source

    [Header("Death")]
    [SerializeField] private string[] deathStates = { "Death" };
    [SerializeField] private Collider bodyCollider;            // root capsule, off at death
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private AudioClip deathClip;
    [SerializeField] private AudioClip bodyFallClip;
    [SerializeField] private float bodyFallDelay = 1f;

    private GalleryMover _mover;
    private EnemyHealth _health;

    private void Awake()
    {
        _mover = GetComponent<GalleryMover>();
        _health = GetComponentInChildren<EnemyHealth>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    private void OnEnable() { if (_health != null) _health.OnDied += HandleDied; }
    private void OnDisable() { if (_health != null) _health.OnDied -= HandleDied; }

    private void Update()
    {
        if (_health != null && _health.IsDead) return;

        float speed = _mover.Speed;
        animator.SetFloat(speedParam, speed);

        if (footsteps != null)
        {
            bool moving = speed > 0.1f;
            if (moving && !footsteps.isPlaying) footsteps.Play();
            else if (!moving && footsteps.isPlaying) footsteps.Stop();
        }
    }

    private void HandleDied()
    {
        animator.SetFloat(speedParam, 0f);
        animator.CrossFade(deathStates[Random.Range(0, deathStates.Length)], 0.1f);

        if (footsteps != null) footsteps.Stop();
        if (voiceSource != null && deathClip != null)
        {
            voiceSource.Stop();
            voiceSource.PlayOneShot(deathClip);
        }
        if (bodyCollider != null) bodyCollider.enabled = false;

        StartCoroutine(BodyFall());
    }

    private IEnumerator BodyFall()
    {
        yield return new WaitForSeconds(bodyFallDelay);
        if (voiceSource != null && bodyFallClip != null)
            voiceSource.PlayOneShot(bodyFallClip);
    }
}