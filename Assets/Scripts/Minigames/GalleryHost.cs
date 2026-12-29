using System.Collections;
using UnityEngine;

public class GalleryHost : MonoBehaviour
{
    [SerializeField] private Transform model;          // the part that moves
    [SerializeField] private Light hatchLight;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip openClip;
    [SerializeField] private AudioClip closeClip;
    [SerializeField] private DialogueSpeaker speaker;
    [SerializeField] private int showAfterStage = 0;   // stages beaten before he shows up, 0 = always there


    [Header("Hellfire Loop")]
    [SerializeField] private AudioSource loopSource;     // its own source, not the one for open/close
    [SerializeField] private float loopVolume = 0.7f;
    [SerializeField] private float loopFadeIn = 0.15f;
    [SerializeField] private float loopFadeOut = 0.3f;

    [Header("Movement")]
    [SerializeField] private float bobHeight = 0.15f;  // little hop before the drop, overshoot on the way up
    [SerializeField] private float bobTime = 0.2f;
    [SerializeField] private float dropDistance = 2.5f;
    [SerializeField] private float dropTime = 0.35f;
    [SerializeField] private float riseTime = 0.3f;

    [Header("Timing")]
    [SerializeField] private float dropDelay = 1f;     // counts from when the screen is black
    [SerializeField] private float riseDelay = 0.5f;   // counts from when the player gets control back
    [SerializeField] private float openPause = 0.3f;   // hatch open, before he moves
    [SerializeField] private float closePause = 0.2f;  // he's done moving, before the hatch closes

    [Header("Particles")]
    [SerializeField] private ParticleSystem openBurst;    // optional
    [SerializeField] private ParticleSystem closeBurst;   // optional

    private Vector3 _home;
    private float _height;   // current offset from home
    private Coroutine _move;
    private Coroutine _loopFade;
    private Vector3 _headHome;

    private void Awake()
    {
        _home = model.position;
        hatchLight.enabled = false;
        _headHome = speaker.LookTarget.position;
    }

    // The gallery waits on this. He's already in the pose when he pops up.
    public void Drop()
    {
        IsUp = false;
        Play(DropRoutine());
    }

    // The gallery waits on this. With a pose, he's already in it when he pops up.
    public Coroutine Rise(NPCAnimator.Pose? pose = null)
    {
        IsUp = true;
        if (pose.HasValue && Npc != null) Npc.Hold(pose.Value);
        return Play(RiseRoutine());
    }

    private Coroutine Play(IEnumerator routine)
    {
        if (_move != null) StopCoroutine(_move);
        _move = StartCoroutine(routine);
        return _move;
    }

    private IEnumerator DropRoutine()
    {
        yield return new WaitForSeconds(dropDelay);
        SetHatch(true);
        yield return new WaitForSeconds(openPause);

        yield return MoveTo(bobHeight, bobTime, k => Mathf.SmoothStep(0f, 1f, k));
        yield return MoveTo(-dropDistance, dropTime, k => k * k);   // speeds up like a fall

        yield return new WaitForSeconds(closePause);
        SetHatch(false);
    }

    private IEnumerator RiseRoutine()
    {
        yield return new WaitForSeconds(riseDelay);
        SetHatch(true);
        yield return new WaitForSeconds(openPause);

        yield return MoveTo(bobHeight, riseTime, k => 1f - (1f - k) * (1f - k));   // fast, slows at the top
        yield return MoveTo(0f, bobTime, k => Mathf.SmoothStep(0f, 1f, k));

        yield return new WaitForSeconds(closePause);
        SetHatch(false);
    }

    private IEnumerator MoveTo(float target, float duration, System.Func<float, float> ease)
    {
        float start = _height;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            SetHeight(Mathf.Lerp(start, target, ease(Mathf.Clamp01(elapsed / duration))));
            yield return null;
        }
        SetHeight(target);
    }

    private void SetHeight(float height)
    {
        _height = height;
        model.position = _home + Vector3.up * height;
    }

    private void SetHatch(bool open)
    {
        hatchLight.enabled = open;
        ParticleSystem burst = open ? openBurst : closeBurst;
        if (burst != null)
        {
            burst.Stop(true, ParticleSystemStopBehavior.StopEmitting);   // so it can fire again
            burst.Play();
        }
        AudioClip clip = open ? openClip : closeClip;
        if (clip != null) audioSource.PlayOneShot(clip);

        if (loopSource == null || loopSource.clip == null) return;
        if (_loopFade != null) StopCoroutine(_loopFade);
        _loopFade = StartCoroutine(FadeLoop(open));
    }

    private IEnumerator FadeLoop(bool open)
    {
        if (open && !loopSource.isPlaying)
        {
            loopSource.volume = 0f;
            loopSource.Play();
            loopSource.time = Random.Range(0f, loopSource.clip.length * 0.99f);   // random part each time
        }

        float start = loopSource.volume;
        float target = open ? loopVolume : 0f;
        float duration = open ? loopFadeIn : loopFadeOut;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            loopSource.volume = Mathf.Lerp(start, target, elapsed / duration);
            yield return null;
        }
        loopSource.volume = target;

        if (!open) loopSource.Stop();
        _loopFade = null;
    }
    // Already down when the scene starts, no hatch
    public void StartDown()
    {
        IsUp = false;
        SetHeight(-dropDistance);
    }

    public Vector3 HeadHome => _headHome;   // where his head is when he's up
    public DialogueSpeaker Speaker => speaker;
    public NPCAnimator Npc => speaker.Npc;
    public int ShowAfterStage => showAfterStage;
    public bool IsUp { get; private set; } = true;

}