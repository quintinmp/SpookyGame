using StarterAssets;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Runs one stage of the hammer game: fade in, countdown, race, finish shot, fade out
[DefaultExecutionOrder(50)]   // after crouch, lean and look
public class MashSequence : MonoBehaviour
{
    [Header("Stages")]
    [SerializeField] private List<MashStage> stages = new List<MashStage>();
    [SerializeField] private bool replayFinalStage;   // all beaten: last stage stays playable, no tokens

    [Header("Tokens")]
    [SerializeField] private List<GalleryPrize> prizes = new List<GalleryPrize>();
    [SerializeField] private Transform chute;             // drop point, blue Z = push direction
    [SerializeField] private Transform binLook;           // where the camera looks during the payout
    [SerializeField] private Transform payoutStand;       // optional: player's feet for the payout. Empty = stay put
    [SerializeField] private float chuteSpeed = 0.5f;
    [SerializeField] private float tokenDelay = 0.6f;     // after the fade in
    [SerializeField] private float tokenInterval = 0.3f;
    [SerializeField] private float tokenSettle = 1.5f;    // after the last one drops
    [SerializeField] private UnityEvent<bool> onPrizesWaiting;

    [Header("Start and end")]
    [SerializeField] private float fadeDuration = 0.4f;
    [SerializeField] private float blackHold = 0.5f;
    [SerializeField] private float settleIn = 1f;       // after the fade in, before the countdown
    [SerializeField] private int countdownSeconds = 3;
    [SerializeField] private GalleryHUD hud;

    [Header("Camera views (empties)")]
    [SerializeField] private Transform startView;
    [SerializeField] private Transform impactView;

    [Header("Hammers")]
    [SerializeField] private MashHammer playerHammer;
    [SerializeField] private MashHammer opponentHammer;

    [Header("Impact")]
    [SerializeField] private float tiltLead = 0.1f;     // camera starts this long before the drop
    [SerializeField] private float shakeAmount = 0.06f;
    [SerializeField] private float shakeTime = 0.3f;
    [SerializeField] private float holdAfterImpact = 0.15f;

    [Header("Flyer")]
    [SerializeField] private Transform flyer;      // the parent (cylinder)
    [SerializeField] private Transform flyerTip;   // the cube, what the camera tracks
    [SerializeField] private Transform hitPoint;   // where the cube ends up when it hits the head
    [SerializeField] private float flightTime = 1.2f;
    [SerializeField, Range(0f, 0.9f)] private float launchKick = 0.6f;

    [Header("Head")]
    [SerializeField] private Hitbox head;
    [SerializeField] private HeadSwap headSwap;
    [SerializeField] private Animator headAnimator;

    [Header("End of the shot")]
    [SerializeField] private Transform headView;
    [SerializeField] private Transform endView;
    [SerializeField] private float settleTime = 1.5f;   // head to ceiling corner
    [SerializeField] private float endHold = 2f;        // win or lose text

    [Header("Slow-mo")]
    [SerializeField, Range(0.05f, 1f)] private float slowScale = 0.25f;
    [SerializeField] private float slowDistance = 0.7f;
    [SerializeField, Range(0f, 0.9f)] private float slowRelease = 0.15f;

    [Header("Lights")]
    [SerializeField] private MashLights lights;

    public static bool Playing { get; private set; }   // the crosshair hides on this
    public bool IsRunning { get; private set; }
    public int CurrentStage => _pid.GetInt(StageKey, 0);
    public bool IsFinished => CurrentStage >= stages.Count;
    public bool CanPlay => stages.Count > 0 && (!IsFinished || replayFinalStage);
    private int PlayIndex => Mathf.Min(CurrentStage, stages.Count - 1);
    public int StageNumber => PlayIndex + 1;

    private MashTest _mash;
    private FirstPersonController _player;
    private WeaponEquip _weapons;
    private PlayerFootsteps _footsteps;
    private Transform _camera;
    private Vector3 _cameraLocal;   // where the camera sits on the player normally
    private Vector3 _flyerHome, _pos, _shake;
    private Quaternion _rot;
    private float _fixedStep;
    private bool _hasCamera, _raceOver, _playerWon;
    private const string StageKey = "mash.stage";
    private PersistentID _pid;
    private bool _prizesWaiting;

    private void Awake()
    {
        _pid = GetComponent<PersistentID>();
        _flyerHome = flyer.position;
        _fixedStep = Time.fixedDeltaTime;

        foreach (GalleryPrize p in prizes)
            if (p != null) p.Removed += OnPrizeRemoved;
    }

    private void OnEnable() => MashTest.RaceEnded += OnRaceEnded;

    private void OnDisable()
    {
        MashTest.RaceEnded -= OnRaceEnded;
        if (IsRunning) GiveBack();   // scene closed mid-game
    }

    private void OnRaceEnded(bool playerWon)
    {
        _playerWon = playerWon;
        _raceOver = true;
    }

    public void TryStart()
    {
        if (IsRunning || !CanPlay) return;
        if (_mash == null) _mash = FindFirstObjectByType<MashTest>(FindObjectsInactive.Include);
        if (_player == null) _player = FindFirstObjectByType<FirstPersonController>();
        if (_weapons == null) _weapons = FindFirstObjectByType<WeaponEquip>(FindObjectsInactive.Include);
        if (_footsteps == null) _footsteps = FindFirstObjectByType<PlayerFootsteps>();
        if (_mash == null || _player == null || _weapons == null) { Debug.LogWarning("[Mash] Missing MashTest, player or WeaponEquip"); return; }
        if (_weapons.Current.IsReloading) { Debug.Log("[Mash] Finish reloading first"); return; }

        StartCoroutine(Round());
    }

    private IEnumerator Round()
    {
        int index = PlayIndex;
        bool paysOut = !IsFinished;   // replaying the last stage pays nothing
        MashStage stage = stages[index];
        IsRunning = Playing = true;
        _player.MovementLocked = true;
        _player.LookLocked = true;
        HUDState.Hidden = true;

        ScreenFade fade = ScreenFade.Instance;
        if (fade != null) yield return fade.FadeOut(fadeDuration);

        // --- while black ---
        _weapons.ForceHolster();
        if (FlashlightToggle.Instance != null) FlashlightToggle.Instance.ForceOff();
        _mash.gameObject.SetActive(true);
        TakeCamera();
        ResetStage();
        yield return new WaitForSeconds(blackHold);
        if (fade != null) yield return fade.FadeIn(fadeDuration);
        // --- back in ---

        yield return new WaitForSeconds(settleIn);
        lights.GameOn();
        _mash.Prepare(stage);
        hud.ShowStage(index + 1, 0, 0f);
        for (int i = countdownSeconds; i > 0; i--)
        {
            hud.SetBig(i.ToString());
            yield return new WaitForSeconds(1f);
        }

        _raceOver = false;
        _mash.Go();
        hud.Flash("GO!", 0.75f);
        yield return new WaitUntil(() => _raceOver);

        yield return Finish(_playerWon ? playerHammer : opponentHammer);
        List<GalleryPrize> won = null;
        string sub = "";
        if (_playerWon && paysOut)
        {
            _pid.SetInt(StageKey, index + 1);
            won = ClaimPrizes(stage.tokenReward);   // claimed now, so nothing can be lost
            sub = $"+{stage.tokenReward} {(stage.tokenReward == 1 ? "token" : "tokens")}\n"
                + (index + 1 < stages.Count ? $"Stage {index + 2} unlocked" : "All stages complete!");
        }
        else if (_playerWon) sub = "Already won, no prize";

        hud.ShowResult(_playerWon ? "YOU WIN!" : "YOU LOSE", sub);
        yield return new WaitForSeconds(endHold);
        if (fade != null) yield return fade.FadeOut(fadeDuration);

        // --- while black ---
        bool payout = won != null && won.Count > 0;
        _mash.gameObject.SetActive(false);
        if (payout) FaceBin();
        else GiveBack();
        yield return new WaitForSeconds(blackHold);
        if (fade != null) yield return fade.FadeIn(fadeDuration);

        if (payout)
        {
            yield return DropPrizes(won);
            GiveBack();
        }
        IsRunning = false;
    }

    private void TakeCamera()
    {
        _camera = _player.CinemachineCameraTarget.transform;
        _cameraLocal = _camera.localPosition;

        // stand the body on the floor under the start view
        Vector3 feet = _player.transform.position;
        if (Physics.Raycast(startView.position, Vector3.down, out RaycastHit hit, 20f, _player.GroundLayers, QueryTriggerInteraction.Ignore))
            feet = hit.point;
        _player.Teleport(feet, startView.eulerAngles.y, 0f);
        if (_footsteps != null) _footsteps.ResetGrounding();

        SnapTo(startView);
        _hasCamera = true;
    }

    // Puts everything back before a race, while the screen is black
    private void ResetStage()
    {
        lights.ResetRungs();
        flyer.position = _flyerHome;
        headSwap.Restore();
        headAnimator.enabled = true;
    }

    // Player gets everything back. The tower stays a mess until the next race
    private void GiveBack()
    {
        SetSpeed(1f);
        _shake = Vector3.zero;
        Playing = false;
        HUDState.Hidden = false;
        if (lights != null) lights.GameOff();
        if (_mash != null) _mash.gameObject.SetActive(false);
        if (_weapons != null) _weapons.ReleaseHolster();
        if (FlashlightToggle.Instance != null) FlashlightToggle.Instance.ReleaseForceOff();

        if (_player == null) return;
        ReturnCamera();
        _player.MovementLocked = false;
        _player.LookLocked = false;
    }

    private void LateUpdate()
    {
        if (_hasCamera) _camera.SetPositionAndRotation(_pos + _shake, _rot);
    }

    private IEnumerator Finish(MashHammer hammer)
    {
        // Starts just before the drop and arrives as the hammer lands
        float lead = Mathf.Min(tiltLead, hammer.HangTime);
        yield return new WaitForSeconds(hammer.HangTime - lead);
        yield return MoveTo(impactView, lead + hammer.DropTime);

        StartCoroutine(Shake());
        yield return new WaitForSeconds(holdAfterImpact);
        yield return FlyUp();
    }

    private IEnumerator FlyUp()
    {
        Vector3 start = _pos, headPos = headView.position, end = endView.position;
        Quaternion startRot = _rot;
        float travel = hitPoint.position.y - flyerTip.position.y;

        // camera speed as it passes the head, shared by both halves so it never stops
        Vector3 pass = (end - start) / (flightTime + settleTime);
        float limit = 2.5f * Mathf.Min(Vector3.Distance(start, headPos) / flightTime, Vector3.Distance(headPos, end) / settleTime);
        pass = Vector3.ClampMagnitude(pass, limit);

        for (float t = 0f; t < 1f; t += Time.deltaTime / flightTime)
        {
            flyer.position = _flyerHome + Vector3.up * (travel * (t + launchKick * t * (1f - t)));
            lights.Reach(flyerTip.position.y);
            _pos = Curve(start, Vector3.zero, headPos, pass * flightTime, t);

            // lock onto the flyer, then ease into the head framing
            Quaternion look = Quaternion.LookRotation(flyerTip.position - _pos);
            _rot = Quaternion.Slerp(startRot, look, Mathf.SmoothStep(0f, 1f, t / 0.3f));
            _rot = Quaternion.Slerp(_rot, headView.rotation, Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f));

            float left = hitPoint.position.y - flyerTip.position.y;
            SetSpeed(Mathf.SmoothStep(slowScale, 1f, left / slowDistance));
            yield return null;
        }

        flyer.position = _flyerHome + Vector3.up * travel;

        lights.Reach(float.MaxValue);   // anything left, in case the cube stops just under the top bar
        head.HeadBurst(-headView.forward);   // out the front, toward the camera
        headAnimator.enabled = false;

        for (float t = 0f; t < 1f; t += Time.deltaTime / settleTime)
        {
            _pos = Curve(headPos, pass * settleTime, end, Vector3.zero, t);
            _rot = Quaternion.Slerp(headView.rotation, endView.rotation, Mathf.SmoothStep(0f, 1f, t));
            SetSpeed(Mathf.SmoothStep(slowScale, 1f, (t - slowRelease) / (1f - slowRelease)));
            yield return null;
        }
        SnapTo(endView);
        SetSpeed(1f);
    }

    private IEnumerator MoveTo(Transform view, float time)
    {
        Vector3 fromPos = _pos;
        Quaternion fromRot = _rot;
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            float s = Mathf.SmoothStep(0f, 1f, t);
            _pos = Vector3.Lerp(fromPos, view.position, s);
            _rot = Quaternion.Slerp(fromRot, view.rotation, s);
            yield return null;
        }
        SnapTo(view);
    }

    private IEnumerator Shake()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / shakeTime)
        {
            _shake = Random.insideUnitSphere * (shakeAmount * (1f - t));
            yield return null;
        }
        _shake = Vector3.zero;
    }

    private void SetSpeed(float speed)
    {
        if (Time.timeScale == 0f) return;   // paused, leave it alone
        Time.timeScale = speed;
        Time.fixedDeltaTime = _fixedStep * speed;   // keeps gibs smooth in slow-mo
    }

    private void SnapTo(Transform view)
    {
        _pos = view.position;
        _rot = view.rotation;
    }

    // Smooth path between two points with a set speed at each end
    private static Vector3 Curve(Vector3 a, Vector3 aSpeed, Vector3 b, Vector3 bSpeed, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * aSpeed
             + (-2f * t3 + 3f * t2) * b + (t3 - t2) * bSpeed;
    }

    private List<GalleryPrize> ClaimPrizes(int count)
    {
        var batch = new List<GalleryPrize>();
        foreach (GalleryPrize p in prizes)
        {
            if (batch.Count == count) break;
            if (p != null && !p.IsReleased) batch.Add(p);
        }
        if (batch.Count < count)
            Debug.LogWarning($"[Mash] Only {batch.Count} tokens left for a {count} token payout");

        foreach (GalleryPrize p in batch) p.MarkReleased(chute.position);
        return batch;
    }

    private IEnumerator DropPrizes(List<GalleryPrize> batch)
    {
        UpdatePrizeState();   // lights on as the payout starts
        yield return new WaitForSeconds(tokenDelay);
        foreach (GalleryPrize p in batch)
        {
            p.Drop(chute.position + Random.insideUnitSphere * 0.03f, chute.forward * chuteSpeed);
            yield return new WaitForSeconds(tokenInterval);
        }
        yield return new WaitForSeconds(tokenSettle);
    }

    private void FaceBin()
    {
        ReturnCamera();
        if (payoutStand != null) _player.Teleport(payoutStand.position, payoutStand.eulerAngles.y, 0f);

        Vector3 dir = binLook.position - _camera.position;
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
        _player.SetLook(yaw, pitch);
    }

    private void ReturnCamera()
    {
        if (!_hasCamera) return;
        _hasCamera = false;
        _camera.localPosition = _cameraLocal;
        _player.SetLook(_player.transform.eulerAngles.y, 0f);
    }
    private void Start() => UpdatePrizeState(true);   // match leftover tokens on load

    private void OnDestroy()
    {
        foreach (GalleryPrize p in prizes)
            if (p != null) p.Removed -= OnPrizeRemoved;
    }

    private void OnPrizeRemoved(GalleryPrize p)
    {
        if (this != null) UpdatePrizeState();   // also fires on scene unload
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
}