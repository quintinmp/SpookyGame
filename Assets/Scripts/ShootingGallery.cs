using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(PersistentID))]
public class ShootingGallery : MonoBehaviour
{
    [Serializable]
    public class GalleryRound
    {
        public string label = "Round";
        public float roundTime = 30f;                       // 0 = no timer
        [Range(0f, 100f)] public float beatPercent = 50f;   // score needed to beat it
        public int tokenReward = 1;                         // paid once, on the first beat
        public AmmoType gunType = AmmoType.Pistol;          // gun forced for this round
    }

    [SerializeField] private Transform targetsRoot;         // every Breakable under here is a target
    [SerializeField] private int defaultPoints = 1;         // targets without a GalleryTarget
    [SerializeField] private int countdownSeconds = 3;
    [SerializeField] private float endDelay = 0.5f;         // lets the last break play out
    [SerializeField] private GalleryHUD hud;

    [Header("Start")]
    [SerializeField] private Transform standPoint;     // player's feet; blue Z arrow faces the shelves
    [SerializeField] private float lookPitch = 0f;     // 0 = level, positive = looking down
    [SerializeField] private float fadeDuration = 0.4f;
    [SerializeField] private float blackHold = 0.3f;   // time held on black between fades

    [Header("Rounds")]
    [SerializeField] private List<GalleryRound> rounds = new List<GalleryRound>();
    [SerializeField] private bool replayFinalRound;         // all beaten: final round stays playable, no rewards

    [Header("Prizes")]
    [SerializeField] private List<GalleryPrize> prizes = new List<GalleryPrize>();
    [SerializeField] private Transform chute;            // drop point; blue Z = push direction
    [SerializeField] private float chuteSpeed = 0.5f;    // push out of the hole
    [SerializeField] private float dropDelay = 0.6f;     // after the result shows
    [SerializeField] private float dropInterval = 0.3f;
    [SerializeField] private AudioClip payoutClip;       // optional jingle as the drop starts
    [SerializeField] private Transform prizeLookTarget;    // where the camera turns to (bin); empty = chute
    [SerializeField] private float turnDuration = 0.8f;
    [SerializeField] private float settleTime = 1.5f;      // after the last coin drops
    [SerializeField] private UnityEvent<bool> onPrizesWaiting;   // true while uncollected prizes exist

    [Header("Audio")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioClip startClip;      // countdown begins
    [SerializeField] private AudioClip musicClip;      // loops during play
    [SerializeField] private AudioClip finishClip;     // time's up / perfect
    [SerializeField] private AudioClip winClip;        // optional, with the result
    [SerializeField] private AudioClip loseClip;       // optional, with the result
    [SerializeField] private float sfxVolume = 1f;
    [SerializeField] private float musicVolume = 0.6f;
    [SerializeField] private float musicFadeOut = 0.5f;

    [SerializeField] private UnityEvent onRoundStarted;
    [SerializeField] private UnityEvent onRoundEnded;

    private const string RoundKey = "gallery.round";

    private readonly Dictionary<Breakable, int> _targets = new Dictionary<Breakable, int>();
    private PersistentID _pid;
    private bool _running;   // countdown through end
    private bool _live;      // hits count
    private int _score, _hits, _maxScore;

    private GunShoot _gun;
    private WeaponEquip _weapons;
    private StarterAssets.FirstPersonController _controller;
    private PlayerFootsteps _footsteps;
    private bool _prizesWaiting;
    private Coroutine _musicFade;

    public bool IsRunning => _running;
    public int CurrentRound => _pid.GetInt(RoundKey, 0);
    public bool IsFinished => CurrentRound >= rounds.Count;
    public bool CanPlay => rounds.Count > 0 && (!IsFinished || replayFinalRound);
    private int PlayIndex => Mathf.Min(CurrentRound, rounds.Count - 1);
    public int StageNumber => PlayIndex + 1;

    private void Awake()
    {
        _pid = GetComponent<PersistentID>();

        foreach (Breakable b in targetsRoot.GetComponentsInChildren<Breakable>(true))
        {
            int points = b.TryGetComponent(out GalleryTarget t) ? t.Points : defaultPoints;
            _targets[b] = points;
            _maxScore += points;
            b.Broken += OnTargetBroken;
        }
        foreach (GalleryPrize p in prizes)
            if (p != null) p.Removed += OnPrizeRemoved;
    }

    private void OnDestroy()
    {
        foreach (Breakable b in _targets.Keys)
            if (b != null) b.Broken -= OnTargetBroken;
        foreach (GalleryPrize p in prizes)
            if (p != null) p.Removed -= OnPrizeRemoved;
    }

    private bool FindPlayer()
    {
        if (_weapons == null) _weapons = FindFirstObjectByType<WeaponEquip>(FindObjectsInactive.Include);
        if (_controller == null) _controller = FindFirstObjectByType<StarterAssets.FirstPersonController>();
        if (_footsteps == null) _footsteps = FindFirstObjectByType<PlayerFootsteps>();
        return _weapons != null && _controller != null;
    }

    private GunShoot GunFor(AmmoType type)
    {
        foreach (GunShoot g in _weapons.Guns)
            if (g.AmmoType == type) return g;
        return null;
    }

    public void TryStartRound()
    {
        if (_running || !CanPlay) return;
        if (!FindPlayer()) { Debug.LogWarning("[Gallery] Missing player or WeaponEquip"); return; }

        AmmoType type = rounds[PlayIndex].gunType;
        _gun = GunFor(type);
        if (_gun == null) { Debug.LogWarning($"[Gallery] No {type} gun in WeaponEquip"); return; }
        if (_weapons.Current.IsReloading) { Debug.Log("[Gallery] Finish reloading first"); return; }
        if (_gun.IsJammed) { Debug.Log("[Gallery] Clear the jam first"); return; }

        StartCoroutine(Round());
    }

    [ContextMenu("Start Round")]
    private void StartRoundDebug() => TryStartRound();

    [ContextMenu("Reset Progress")]
    private void ResetProgressDebug() => _pid.SetInt(RoundKey, 0);

    private IEnumerator Round()
    {
        int index = PlayIndex;
        bool paysOut = !IsFinished;   // replaying the final round after beating it pays nothing
        GalleryRound round = rounds[index];
        int needed = Mathf.CeilToInt(_maxScore * round.beatPercent / 100f);

        _running = true;
        _controller.MovementLocked = true;
        HUDState.Hidden = true;

        ScreenFade fade = ScreenFade.Instance;
        if (fade != null) yield return fade.FadeOut(fadeDuration);

        // --- while black ---
        if (standPoint != null)
        {
            _controller.Teleport(standPoint.position, standPoint.eulerAngles.y, lookPitch);
            if (_footsteps != null) _footsteps.ResetGrounding();   // no landing thump from the drop
        }

        ResetTargets();
        _weapons.ForceGun(_gun);
        if (FlashlightToggle.Instance != null) FlashlightToggle.Instance.ForceOff();
        onRoundStarted?.Invoke();

        yield return new WaitUntil(() => _weapons.IsEquipped && _weapons.Current == _gun);
        _gun.BeginGallery();

        yield return new WaitForSeconds(blackHold);
        if (fade != null) yield return fade.FadeIn(fadeDuration);
        // --- back in ---

        if (hud != null) hud.ShowStage(index + 1, needed, round.roundTime);
        PlaySfx(startClip);
        StartMusic();
        Debug.Log($"[Gallery] Stage {index + 1}/{rounds.Count}, need {needed}/{_maxScore}");

        for (int i = countdownSeconds; i > 0; i--)
        {
            if (hud != null) hud.SetBig(i.ToString());
            yield return new WaitForSeconds(1f);
        }

        ResetTargets();   // anything shot during the countdown comes back
        _score = 0;
        _hits = 0;
        _live = true;

        if (hud != null) { hud.SetScore(0); hud.Flash("GO!", 0.75f); }

        float timeLeft = round.roundTime;
        bool timedOut = false;
        while (_hits < _targets.Count)
        {
            if (round.roundTime > 0f)
            {
                timeLeft -= Time.deltaTime;
                if (hud != null) hud.SetTimer(timeLeft);
                if (timeLeft <= 0f) { timedOut = true; break; }
            }
            yield return null;
        }

        _live = false;
        StopMusic();
        PlaySfx(finishClip);
        if (hud != null) hud.SetBig(timedOut ? "TIME'S UP!" : "PERFECT!");
        yield return new WaitForSeconds(endDelay);

        _gun.EndGallery();

        bool beat = _score >= needed;
        bool payout = beat && paysOut && round.tokenReward > 0;
        string big, sub;

        if (beat && paysOut)
        {
            _pid.SetInt(RoundKey, index + 1);
            big = "STAGE CLEAR!";
            sub = $"+{round.tokenReward} {(round.tokenReward == 1 ? "token" : "tokens")}\n"
                + (index + 1 < rounds.Count ? $"Stage {index + 2} unlocked" : "All stages complete!");
        }
        else if (beat)
        {
            big = "STAGE CLEAR!";
            sub = "Already won, no prize";
        }
        else
        {
            big = "TRY AGAIN";
            sub = $"{_score} / {needed} needed";
        }

        Debug.Log($"[Gallery] {big} {sub.Replace('\n', ' ')} (score {_score}/{_maxScore})");
        PlaySfx(beat ? winClip : loseClip);
        if (hud != null) hud.ShowResult(big, sub);

        // Win: look at the bin, watch the coins drop and settle
        if (payout)
        {
            _controller.LookLocked = true;
            Vector3 lookPoint = prizeLookTarget != null ? prizeLookTarget.position : chute.position;
            yield return TurnToward(lookPoint, turnDuration);
            yield return DropPrizes(round.tokenReward);
            yield return new WaitForSeconds(settleTime);
            _controller.LookLocked = false;
        }

        _weapons.ReleaseForcedGun();
        HUDState.Hidden = false;
        if (FlashlightToggle.Instance != null) FlashlightToggle.Instance.ReleaseForceOff();
        _controller.MovementLocked = false;
        onRoundEnded?.Invoke();

        _running = false;
    }

    private void ResetTargets()
    {
        foreach (Breakable b in _targets.Keys)
            b.ResetBreakable();
    }

    private void OnTargetBroken(Breakable b)
    {
        if (!_live) return;
        _hits++;
        _score += _targets[b];
        if (hud != null) hud.SetScore(_score);
    }
    private void PlaySfx(AudioClip clip)
    {
        if (clip != null && sfxSource != null) sfxSource.PlayOneShot(clip, sfxVolume);
    }

    private void StartMusic()
    {
        if (musicClip == null || musicSource == null) return;
        if (_musicFade != null) { StopCoroutine(_musicFade); _musicFade = null; }

        musicSource.clip = musicClip;
        musicSource.loop = true;
        musicSource.volume = musicVolume;
        musicSource.Play();
    }

    private void StopMusic()
    {
        if (musicSource == null || !musicSource.isPlaying) return;
        _musicFade = StartCoroutine(FadeMusic());
    }

    private IEnumerator FadeMusic()
    {
        float start = musicSource.volume;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / musicFadeOut;
            musicSource.volume = Mathf.Lerp(start, 0f, t);
            yield return null;
        }
        musicSource.Stop();
        _musicFade = null;
    }
    private IEnumerator DropPrizes(int count)
    {
        // Claim them all up front so leaving mid-drop can't lose any
        var batch = new List<GalleryPrize>();
        foreach (GalleryPrize p in prizes)
        {
            if (batch.Count == count) break;
            if (p != null && !p.IsReleased) batch.Add(p);
        }
        if (batch.Count < count)
            Debug.LogWarning($"[Gallery] Only {batch.Count} prize tokens left for a {count} token payout");

        foreach (GalleryPrize p in batch) p.MarkReleased(chute.position);

        UpdatePrizeState();   // lights on as the payout starts

        yield return new WaitForSeconds(dropDelay);
        PlaySfx(payoutClip);

        foreach (GalleryPrize p in batch)
        {
            Vector3 jitter = UnityEngine.Random.insideUnitSphere * 0.03f;
            p.Drop(chute.position + jitter, chute.forward * chuteSpeed);
            yield return new WaitForSeconds(dropInterval);
        }
    }
    private void Start() => UpdatePrizeState(true);   // lights match leftover coins on scene load

    private void OnPrizeRemoved(GalleryPrize p)
    {
        if (this != null) UpdatePrizeState();   // also fires on scene unload, when the booth may be gone
    }

    private void UpdatePrizeState(bool force = false)
    {
        bool waiting = false;
        foreach (GalleryPrize p in prizes)
            if (p != null && p.IsWaiting) { waiting = true; break; }

        if (!force && waiting == _prizesWaiting) return;
        _prizesWaiting = waiting;
        onPrizesWaiting?.Invoke(waiting);
    }

    private IEnumerator TurnToward(Vector3 point, float duration)
    {
        Vector3 eye = _controller.CinemachineCameraTarget.transform.position;
        Vector3 dir = point - eye;

        float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float targetPitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;   // positive = down

        float startYaw = _controller.transform.eulerAngles.y;
        float startPitch = _controller.Pitch;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            float k = Mathf.SmoothStep(0f, 1f, t);
            _controller.SetLook(Mathf.LerpAngle(startYaw, targetYaw, k), Mathf.Lerp(startPitch, targetPitch, k));
            yield return null;
        }
    }
}