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
        public List<Transform> targetGroups = new List<Transform>();   // empty = all targets
        public List<MoverSpawn> movers = new List<MoverSpawn>();
        [Tooltip("Seconds after GO that movers spawn across. 0 = round time minus 4s.")]
        public float moverWindow = 0f;
        [TextArea] public string[] introLines;
        [TextArea] public string[] winLines;
        [TextArea] public string[] loseLines;
        public DialogueLine[] intro;
        public DialogueLine[] win;
        public DialogueLine[] lose;
    }
    public enum LaneChoice { Front, Back, Random }

    [Serializable]
    public class MoverSpawn
    {
        public GameObject prefab;
        public int count = 1;
        public LaneChoice lane = LaneChoice.Random;
        public Vector2 speedRange = new Vector2(1.5f, 2.5f);
    }

    [Serializable]
    public class Lane
    {
        public Transform pointA;
        public Transform pointB;   // movers go A→B or B→A at random
    }
    private class TargetSlot
    {
        public Transform parent;
        public Vector3 localPos;
        public Quaternion localRot;
        public Vector3 localScale;
        public GameObject prefab;
        public int points;
        public Breakable current;
    }

    private readonly List<TargetSlot> _slots = new List<TargetSlot>();

    [SerializeField] private Transform targetsRoot;         // every Breakable under here is a target
    [SerializeField] private GameObject targetPrefab;   // fresh bottle for refilling taken ones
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

    [Header("Movers")]
    [SerializeField] private Lane frontLane;
    [SerializeField] private Lane backLane;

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

    [Header("Score Popups")]
    [SerializeField] private ScorePopup popupPrefab;
    [SerializeField] private Color popupColor = new Color(1f, 0.85f, 0.2f);
    [SerializeField] private float popupHeight = 0.15f;   // above the target's centre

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

    [Header("Host")]
    [SerializeField] private GalleryHost host;
    [SerializeField, TextArea] private string retryQuestion = "Try again?";   // after a loss, empty = no question
    [SerializeField] private GalleryHost[] extras;   // the other hatch guys, not the host
    [SerializeField] private float hatchTime = 2f;   // after the fade in, before the countdown

    [SerializeField] private UnityEvent onRoundStarted;
    [SerializeField] private UnityEvent onRoundEnded;

    private const string RoundKey = "gallery.round";

    private readonly Dictionary<Breakable, int> _targets = new Dictionary<Breakable, int>();
    private PersistentID _pid;
    private bool _running;   // countdown through end
    private bool _live;      // hits count
    private int _score, _hits;

    private GunShoot _gun;
    private WeaponEquip _weapons;
    private StarterAssets.FirstPersonController _controller;
    private PlayerFootsteps _footsteps;
    private bool _prizesWaiting;
    private Coroutine _musicFade;
    private readonly HashSet<Breakable> _active = new HashSet<Breakable>();
    private int _activeMax;
    private Coroutine _spawner;
    private int _roundMax;
    private int _moversTotal, _moversHandled;

    public bool IsRunning => _running;
    public int CurrentRound => _pid.GetInt(RoundKey, 0);
    public bool IsFinished => CurrentRound >= rounds.Count;
    public bool CanPlay => rounds.Count > 0 && (!IsFinished || replayFinalRound);
    private int PlayIndex => Mathf.Min(CurrentRound, rounds.Count - 1);
    public int StageNumber => PlayIndex + 1;
    public GalleryHost Host => host;
    public DialogueLine[] Intro => rounds[PlayIndex].intro;

    private void Awake()
    {
        _pid = GetComponent<PersistentID>();

        foreach (Breakable b in targetsRoot.GetComponentsInChildren<Breakable>(true))
        {
            GalleryTarget gt = b.GetComponent<GalleryTarget>();
            int points = gt != null ? gt.Points : defaultPoints;

            _slots.Add(new TargetSlot
            {
                parent = b.transform.parent,
                localPos = b.transform.localPosition,
                localRot = b.transform.localRotation,
                localScale = b.transform.localScale,
                prefab = gt != null && gt.RespawnPrefab != null ? gt.RespawnPrefab : targetPrefab,
                points = points,
                current = b,
            });

            _targets[b] = points;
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
        foreach (GalleryMover m in GetComponentsInChildren<GalleryMover>(true))
        {
            m.Scored -= OnMoverScored;
            m.Escaped -= OnMoverEscaped;
        }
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
        RefillSlots();
        int index = PlayIndex;
        bool paysOut = !IsFinished;   // replaying the final round after beating it pays nothing
        GalleryRound round = rounds[index];
        SetupActiveTargets(round);
        _roundMax = _activeMax + MoverMax(round, out _moversTotal);
        int needed = Mathf.CeilToInt(_roundMax * round.beatPercent / 100f);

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

        ShowRoundTargets();
        ClearMovers();
        _weapons.ForceGun(_gun);
        _gun.FiringLocked = true;    // no shots during fade and countdown
        if (FlashlightToggle.Instance != null) FlashlightToggle.Instance.ForceOff();
        onRoundStarted?.Invoke();

        foreach (GalleryHost e in extras)
            if (e.IsUp) e.Drop();

        yield return new WaitUntil(() => _weapons.IsEquipped && _weapons.Current == _gun);
        _gun.BeginGallery();

        yield return new WaitForSeconds(blackHold);
        if (fade != null) yield return fade.FadeIn(fadeDuration);
        // --- back in ---
        yield return new WaitForSeconds(hatchTime);
        if (hud != null) hud.ShowStage(index + 1, needed, round.roundTime);
        PlaySfx(startClip);
        StartMusic();
        Debug.Log($"[Gallery] Stage {index + 1}/{rounds.Count}, need {needed}/{_roundMax}");

        for (int i = countdownSeconds; i > 0; i--)
        {
            if (hud != null) hud.SetBig(i.ToString());
            yield return new WaitForSeconds(1f);
        }

        ShowRoundTargets();
        _score = 0;
        _hits = 0;
        _moversHandled = 0;
        _spawner = StartCoroutine(SpawnMovers(round));
        _live = true;
        _gun.FiringLocked = false;

        if (hud != null) { hud.SetScore(0); hud.Flash("GO!", 0.75f); }

        float timeLeft = round.roundTime;
        bool timedOut = false;
        while (_hits < _active.Count || _moversHandled < _moversTotal)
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
        _gun.FiringLocked = true;    // no shots during results and payout
        StopSpawner();   // movers already flying keep going and leave on their own, no points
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

        Debug.Log($"[Gallery] {big} {sub.Replace('\n', ' ')} (score {_score}/{_roundMax})");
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
            if (host != null) yield return TurnToward(host.HeadHome, turnDuration);   // back to where he pops up
        }

        var rising = new List<Coroutine>();
        foreach (GalleryHost e in extras)
            if (!e.IsUp && CurrentRound >= e.ShowAfterStage) rising.Add(e.Rise());
        if (host != null) rising.Add(host.Rise(beat ? NPCAnimator.Pose.Celebrate : NPCAnimator.Pose.Lose));
        foreach (Coroutine c in rising) yield return c;   // dialogue waits for everyone

        RestoreUnusedTargets();
        _gun.FiringLocked = false;
        _weapons.ReleaseForcedGun();
        HUDState.Hidden = false;
        if (FlashlightToggle.Instance != null) FlashlightToggle.Instance.ReleaseForceOff();
        _controller.LookLocked = false;
        _controller.MovementLocked = false;
        onRoundEnded?.Invoke();

        _running = false;

        // same frame, so the player never gets control in between
        if (beat && round.win.Length > 0)
            DialogueBox.Instance.Show(host.Speaker, round.win);
        else if (!beat && (round.lose.Length > 0 || !string.IsNullOrEmpty(retryQuestion)))
            DialogueBox.Instance.Show(host.Speaker, round.lose, retryQuestion, TryStartRound);
        else
            host.Npc.EndDialogue();   // nothing to say, drop the win/lose pose
    }

    private void OnTargetBroken(Breakable b)
    {
        if (!_live || !_active.Contains(b)) return;
        _hits++;
        _score += _targets[b];
        if (hud != null) hud.SetScore(_score);
        SpawnPopup(b.gameObject, _targets[b]);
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
    private void Start()
    {
        UpdatePrizeState(true);   // lights match leftover coins on scene load

        foreach (GalleryHost e in extras)
            if (CurrentRound < e.ShowAfterStage) e.StartDown();
    }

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
    // Which targets count this round, and the max score from just those
    private void SetupActiveTargets(GalleryRound round)
    {
        _active.Clear();
        _activeMax = 0;

        if (round.targetGroups == null || round.targetGroups.Count == 0)
        {
            foreach (Breakable b in _targets.Keys) _active.Add(b);
        }
        else
        {
            foreach (Transform group in round.targetGroups)
            {
                if (group == null) continue;
                foreach (Breakable b in group.GetComponentsInChildren<Breakable>(true))
                {
                    if (b == null) continue;
                    if (_targets.ContainsKey(b)) _active.Add(b);
                    else Debug.LogWarning($"[Gallery] {b.name} is in a group but not under targetsRoot", b);
                }
            }
        }

        foreach (Breakable b in _active) _activeMax += _targets[b];
    }

    // Round targets come back, everything else is hidden
    private void ShowRoundTargets()
    {
        foreach (Breakable b in _targets.Keys)
        {
            if (b == null) continue;
            if (_active.Contains(b)) b.ResetBreakable();
            else b.gameObject.SetActive(false);
        }
    }

    // Unused targets come back after the round (shot ones stay broken until next play)
    private void RestoreUnusedTargets()
    {
        foreach (Breakable b in _targets.Keys)
        {
            if (b == null) continue;
            if (!_active.Contains(b)) b.gameObject.SetActive(true);
        }
    }
    private int PointsFor(GameObject root)
    {
        GalleryTarget t = root.GetComponentInChildren<GalleryTarget>(true);
        return t != null ? t.Points : defaultPoints;
    }

    private int MoverMax(GalleryRound round, out int count)
    {
        int max = 0;
        count = 0;
        foreach (MoverSpawn m in round.movers)
        {
            if (m.prefab == null || m.count <= 0) continue;
            max += PointsFor(m.prefab) * m.count;
            count += m.count;
        }
        return max;
    }

    private IEnumerator SpawnMovers(GalleryRound round)
    {
        var queue = new List<MoverSpawn>();
        foreach (MoverSpawn m in round.movers)
            if (m.prefab != null)
                for (int i = 0; i < m.count; i++) queue.Add(m);
        if (queue.Count == 0) yield break;

        // shuffle the order
        for (int i = queue.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (queue[i], queue[j]) = (queue[j], queue[i]);
        }

        // one slot per mover across the window, random time inside each slot
        float window = round.moverWindow > 0f ? round.moverWindow : Mathf.Max(1f, round.roundTime - 4f);
        float slot = window / queue.Count;
        float elapsed = 0f;

        for (int i = 0; i < queue.Count; i++)
        {
            float at = slot * i + UnityEngine.Random.Range(0.15f, 0.85f) * slot;
            yield return new WaitForSeconds(at - elapsed);
            elapsed = at;
            SpawnMover(queue[i]);
        }
    }

    private void SpawnMover(MoverSpawn spawn)
    {
        Lane lane = spawn.lane == LaneChoice.Front ? frontLane
                  : spawn.lane == LaneChoice.Back ? backLane
                  : UnityEngine.Random.value < 0.5f ? frontLane : backLane;

        if (lane == null || lane.pointA == null || lane.pointB == null)
        {
            Debug.LogWarning("[Gallery] Lane points missing");
            _moversHandled++;   // don't let a missing lane block the round end
            return;
        }

        bool flip = UnityEngine.Random.value < 0.5f;
        Vector3 from = flip ? lane.pointB.position : lane.pointA.position;
        Vector3 to = flip ? lane.pointA.position : lane.pointB.position;

        // parented to the booth so it lives in this scene, not whatever scene is active
        GameObject go = Instantiate(spawn.prefab, from, Quaternion.identity, transform);
        if (!go.TryGetComponent(out GalleryMover mover))
        {
            Debug.LogWarning($"[Gallery] {spawn.prefab.name} has no GalleryMover on its root", spawn.prefab);
            Destroy(go);
            _moversHandled++;
            return;
        }

        mover.Begin(from, to, UnityEngine.Random.Range(spawn.speedRange.x, spawn.speedRange.y));
        mover.Scored += OnMoverScored;
        mover.Escaped += OnMoverEscaped;
    }

    private void OnMoverScored(GalleryMover mover)
    {
        mover.Scored -= OnMoverScored;
        mover.Escaped -= OnMoverEscaped;
        _moversHandled++;

        if (_live)
        {
            int points = PointsFor(mover.gameObject);
            _score += points;
            if (hud != null) hud.SetScore(_score);
            SpawnPopup(mover.gameObject, points);
        }

        if (mover.DestroyOnScore) Destroy(mover.gameObject);   // balloon gone; enemy body stays
    }

    private void OnMoverEscaped(GalleryMover mover)
    {
        mover.Scored -= OnMoverScored;
        mover.Escaped -= OnMoverEscaped;
        _moversHandled++;
    }
    private void SpawnPopup(GameObject source, int points)
    {
        if (popupPrefab == null) return;

        Renderer r = source.GetComponentInChildren<Renderer>();
        Vector3 pos = (r != null ? r.bounds.center : source.transform.position) + Vector3.up * popupHeight;

        GalleryTarget gt = source.GetComponentInChildren<GalleryTarget>(true);
        Color color = gt != null && gt.PopupColor.a > 0f ? gt.PopupColor : popupColor;

        ScorePopup popup = Instantiate(popupPrefab, pos, Quaternion.identity, transform);
        popup.Show($"+{points}", color);
    }

    // Leftover movers and bodies from a previous round, cleared while the screen is black
    private void ClearMovers()
    {
        foreach (GalleryMover m in GetComponentsInChildren<GalleryMover>(true))
        {
            m.Scored -= OnMoverScored;
            m.Escaped -= OnMoverEscaped;
            Destroy(m.gameObject);
        }
    }

    private void StopSpawner()
    {
        if (_spawner != null) { StopCoroutine(_spawner); _spawner = null; }
    }
    // Leftover movers from a previous round, cleared while the screen is black
    // Targets destroyed since last round (picked up, thrown, etc.) are dropped for good
    // Bottles taken from their slot (destroyed, picked up, thrown) are let go and replaced with fresh ones
    private void RefillSlots()
    {
        int refilled = 0;
        foreach (TargetSlot slot in _slots)
        {
            Breakable b = slot.current;
            bool gone = b == null || b.transform.parent != slot.parent;
            if (!gone) continue;

            if (b != null) b.Broken -= OnTargetBroken;   // a normal world bottle from now on
            _targets.Remove(b);
            slot.current = null;

            if (slot.prefab == null) continue;

            GameObject go = Instantiate(slot.prefab, slot.parent);
            go.transform.localPosition = slot.localPos;
            go.transform.localRotation = slot.localRot;
            go.transform.localScale = slot.localScale;
            go.SetActive(false);   // ShowRoundTargets turns it on behind the fade

            Breakable fresh = go.GetComponentInChildren<Breakable>(true);
            if (fresh == null)
            {
                Debug.LogWarning($"[Gallery] {slot.prefab.name} has no Breakable", slot.prefab);
                Destroy(go);
                continue;
            }

            fresh.Broken += OnTargetBroken;
            _targets[fresh] = slot.points;
            slot.current = fresh;
            refilled++;
        }

        if (refilled > 0) Debug.Log($"[Gallery] Refilled {refilled} taken targets");
    }
    private void OnDrawGizmosSelected()
    {
        DrawLane(frontLane, Color.cyan);
        DrawLane(backLane, Color.magenta);
    }

    private static void DrawLane(Lane lane, Color color)
    {
        if (lane == null || lane.pointA == null || lane.pointB == null) return;
        Gizmos.color = color;
        Gizmos.DrawLine(lane.pointA.position, lane.pointB.position);
        Gizmos.DrawSphere(lane.pointA.position, 0.15f);
        Gizmos.DrawSphere(lane.pointB.position, 0.15f);
    }

}