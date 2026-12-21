using System.Collections;
using UnityEngine;

// Spins the head on top of the animation + IK. Stacks in LateUpdate,
// so a head tracking the player spins round and ends up tracking again.
public class HeadSpin : MonoBehaviour
{
    public enum SpinType { Smooth, Ticks, Whip }

    [Header("Timing")]
    [SerializeField] private bool autoSpin = true;
    [SerializeField] private Vector2 interval = new Vector2(8f, 20f);

    [Header("Odds")]
    [SerializeField] private float smoothWeight = 6f;
    [SerializeField] private float ticksWeight = 3f;
    [SerializeField] private float whipWeight = 1f;

    [Header("Smooth")]
    [SerializeField] private Vector2 smoothDuration = new Vector2(1.2f, 1.8f);
    [Range(0f, 1f)][SerializeField] private float glitchChance = 0.5f;

    [Header("Ticks")]
    [SerializeField] private Vector2 tickStep = new Vector2(30f, 45f);     // degrees per tick
    [SerializeField] private float tickMoveTime = 0.06f;
    [SerializeField] private Vector2 tickPause = new Vector2(0.15f, 0.35f);

    [Header("Whip")]
    [SerializeField] private float whipTime = 0.35f;
    [SerializeField] private float whipOvershoot = 25f;
    [SerializeField] private float whipSettle = 0.15f;

    [Header("Audio / FX (all optional)")]
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip smoothClip;
    [SerializeField] private AudioClip tickClip;
    [SerializeField] private AudioClip whipClip;
    [SerializeField] private AudioClip glitchClip;
    [SerializeField] private ParticleSystem sparks;

    private Transform head;
    private float angle;      // extra spin added on top of the pose
    private float timer;

    public bool IsSpinning { get; private set; }

    void Start()
    {
        head = GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        ResetTimer();
    }

    public void ResetTimer() => timer = Random.Range(interval.x, interval.y);

    void Update()
    {
        if (!autoSpin || IsSpinning) return;
        timer -= Time.deltaTime;
        if (timer <= 0f) StartSpin(PickType());
    }

    void LateUpdate()
    {
        if (head == null || angle == 0f) return;
        head.rotation = Quaternion.AngleAxis(angle, transform.up) * head.rotation;
    }

    public Coroutine StartSpin(SpinType type, float dir = 0f)
    {
        if (IsSpinning) return null;
        if (dir == 0f) dir = Random.value < 0.5f ? 1f : -1f;
        return StartCoroutine(SpinRoutine(type, dir));
    }

    SpinType PickType()
    {
        float r = Random.Range(0f, smoothWeight + ticksWeight + whipWeight);
        if (r < smoothWeight) return SpinType.Smooth;
        if (r < smoothWeight + ticksWeight) return SpinType.Ticks;
        return SpinType.Whip;
    }

    IEnumerator SpinRoutine(SpinType type, float dir)
    {
        IsSpinning = true;
        switch (type)
        {
            case SpinType.Smooth: yield return SmoothSpin(dir); break;
            case SpinType.Ticks: yield return TickSpin(dir); break;
            case SpinType.Whip: yield return WhipSpin(dir); break;
        }
        angle = 0f;   // 360 = back where it started
        IsSpinning = false;
        ResetTimer();
    }

    // ---------- Spin types ----------

    IEnumerator SmoothSpin(float dir)
    {
        float duration = Random.Range(smoothDuration.x, smoothDuration.y);
        float glitchAt = Random.value < glitchChance ? Random.Range(0.25f, 0.75f) : -1f;
        Play(smoothClip);

        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float p = t / duration;
            if (glitchAt > 0f && p >= glitchAt)
            {
                glitchAt = -1f;
                yield return Glitch(dir);   // time stops while it glitches, then carries on
            }
            angle = dir * 360f * Smooth(p);
            yield return null;
        }
    }

    IEnumerator Glitch(float dir)
    {
        float baseAngle = angle;
        Play(glitchClip);

        if (sparks != null && Random.value < 0.5f) sparks.Play();

        switch (Random.Range(0, 3))
        {
            case 0:   // hitch: freeze
                yield return new WaitForSeconds(Random.Range(0.1f, 0.3f));
                break;

            case 1:   // jitter in place
                for (float t = 0f; t < 0.25f; t += Time.deltaTime)
                {
                    angle = baseAngle + Random.Range(-6f, 6f);
                    yield return null;
                }
                break;

            case 2:   // stutter backwards, then recover
                yield return Move(baseAngle, baseAngle - dir * 25f, 0.08f);
                yield return Move(baseAngle - dir * 25f, baseAngle, 0.15f);
                break;
        }
        angle = baseAngle;
    }

    IEnumerator TickSpin(float dir)
    {
        float total = 0f;
        while (total < 360f)
        {
            float step = Mathf.Min(Random.Range(tickStep.x, tickStep.y), 360f - total);
            yield return Move(dir * total, dir * (total + step), tickMoveTime);
            total += step;
            Play(tickClip);
            if (total < 360f) yield return new WaitForSeconds(Random.Range(tickPause.x, tickPause.y));
        }
    }

    IEnumerator WhipSpin(float dir)
    {
        Play(whipClip);
        if (sparks != null) sparks.Play();

        float far = dir * (360f + whipOvershoot);
        for (float t = 0f; t < whipTime; t += Time.deltaTime)
        {
            float p = t / whipTime;
            angle = far * (1f - (1f - p) * (1f - p));   // fast start, eases into the overshoot
            yield return null;
        }
        yield return Move(far, dir * 360f, whipSettle);
    }

    // ---------- Helpers ----------

    IEnumerator Move(float from, float to, float duration)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            angle = Mathf.Lerp(from, to, Smooth(t / duration));
            yield return null;
        }
        angle = to;
    }

    static float Smooth(float p) => p * p * (3f - 2f * p);

    void Play(AudioClip clip)
    {
        if (source != null && clip != null) source.PlayOneShot(clip);
    }
}