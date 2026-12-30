using System.Collections;
using UnityEngine;

public class HeadlessRevive : MonoBehaviour
{
    [SerializeField] private float reviveDelay = 4f;
    [SerializeField] private int reviveHealth = 100;
    [SerializeField, Range(0f, 1f)] private float reviveChance = 1f;
    [SerializeField] private Vector2 reviveDelayRange = new Vector2(3f, 8f);   // min, max seconds
    [SerializeField] private RuntimeAnimatorController headlessController;
    [SerializeField] private float getUpDuration = 2f;    // roughly the GetUp clip length
    [SerializeField] private float headlessRunSpeed = 4f;
    [SerializeField] private AudioSource silenceOnRevive;
    [SerializeField] private AudioClip headlessDeathClip;
    [SerializeField] private AudioClip headlessSwingClip;
    [SerializeField] private AudioClip[] headlessChaseClips;
    [SerializeField] private ParticleSystem reviveParticles;
    [SerializeField] private ParticleSystem reviveParticles2;
    [SerializeField] private float particleStopDelay = 0.5f;   // how long they keep going after the second death

    private EnemyHealth health;

    private bool started;

    public void Begin()
    {
        if (started) return;   // only ever rolls once
        started = true;

        if (Random.value > reviveChance) return;   // stays dead
        Pending = true;
        StartCoroutine(ReviveRoutine());
    }

    IEnumerator ReviveRoutine()
    {
        yield return new WaitForSeconds(Random.Range(reviveDelayRange.x, reviveDelayRange.y));

        Animator animator = GetComponent<Animator>();
        animator.enabled = true;

        // Where the body is actually lying (read before the swap resets the pose)
        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        Vector3? lying = hips != null ? hips.position : (Vector3?)null;

        if (headlessController != null) animator.runtimeAnimatorController = headlessController;
        yield return null;

        // Move the root under the body in the same frame the get-up starts
        if (lying.HasValue)
            transform.position = new Vector3(lying.Value.x, transform.position.y, lying.Value.z);
        animator.Play("GetUp");

        yield return new WaitForSeconds(getUpDuration);

        MonsterChase chase = GetComponent<MonsterChase>();
        chase.runSpeed = headlessRunSpeed;
        chase.deathClip = headlessDeathClip;
        chase.swingClip = headlessSwingClip;
        chase.chaseClips = headlessChaseClips;

        health = GetComponent<EnemyHealth>();
        health.Revive(reviveHealth);
        health.OnDied += HandleSecondDeath;
        chase.Revive();

        if (reviveParticles != null) reviveParticles.Play();
        if (reviveParticles2 != null) reviveParticles2.Play();
        Pending = false;

        if (silenceOnRevive != null)
        {
            silenceOnRevive.Stop();
            silenceOnRevive.enabled = false;   // nothing can start it again
        }
    }

    void HandleSecondDeath()
    {
        health.OnDied -= HandleSecondDeath;
        if (reviveParticles != null) StartCoroutine(StopParticles());
    }

    IEnumerator StopParticles()
    {
        yield return new WaitForSeconds(particleStopDelay);
        reviveParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        reviveParticles2.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void OnDisable()
    {
        if (health != null) health.OnDied -= HandleSecondDeath;
    }
    public bool Pending { get; private set; }
}