using System.Collections;
using StarterAssets;
using UnityEngine;

// Drives the player camera through the hammer game's shots
[DefaultExecutionOrder(50)]   // after crouch, lean and look
public class MashSequence : MonoBehaviour
{
    [Header("Camera views (empties)")]
    [SerializeField] private Transform startView;
    [SerializeField] private Transform impactView;

    [Header("Hammers")]
    [SerializeField] private MashHammer playerHammer;
    [SerializeField] private MashHammer opponentHammer;

    [Header("Impact")]
    [SerializeField] private float shakeAmount = 0.06f;
    [SerializeField] private float shakeTime = 0.3f;
    [SerializeField] private float holdAfterImpact = 1.5f;
    [SerializeField] private float tiltLead = 0.1f;   // camera starts this long before the drop

    [Header("Flyer")]
    [SerializeField] private Transform flyer;      // the parent (cylinder)
    [SerializeField] private Transform flyerTip;   // the cube, what the camera tracks
    [SerializeField] private Transform hitPoint;   // where the cube ends up when it hits the head
    [SerializeField] private float flightTime = 1.2f;
    [SerializeField, Range(0f, 0.9f)] private float launchKick = 0.6f;   // higher = fast start, slower finish

    [Header("End of the shot")]
    [SerializeField] private Transform headView;
    [SerializeField] private Transform endView;
    [SerializeField] private float settleTime = 1.5f;   // head to ceiling corner
    [SerializeField] private float endHold = 2f;

    [Header("Slow-mo")]
    [SerializeField, Range(0.05f, 1f)] private float slowScale = 0.25f;     // 0.25 = quarter speed
    [SerializeField] private float slowDistance = 0.7f;                     // starts this many meters below the hit
    [SerializeField, Range(0f, 0.9f)] private float slowRelease = 0.15f;    // how far into the last move it starts speeding up

    [Header("Head")]
    [SerializeField] private Hitbox head;
    [SerializeField] private HeadSwap headSwap;
    [SerializeField] private Animator headAnimator;

    private FirstPersonController _player;
    private Transform _camera;
    private Vector3 _cameraLocal;   // where the camera sits on the player normally
    private Vector3 _pos, _shake;
    private Quaternion _rot;
    private bool _active;
    private Vector3 _flyerHome;
    private float _fixedStep;

    private void Awake()
    {
        _flyerHome = flyer.position;
        _fixedStep = Time.fixedDeltaTime;
    }

    private void OnEnable()
    {
        MashTest.Opened += TakeCamera;
        MashTest.Closed += ReleaseCamera;
        MashTest.RaceEnded += OnRaceEnded;
    }

    private void OnDisable()
    {
        MashTest.Opened -= TakeCamera;
        MashTest.Closed -= ReleaseCamera;
        MashTest.RaceEnded -= OnRaceEnded;
        ReleaseCamera();
    }

    private void TakeCamera()
    {
        if (_active) return;
        _player = FindFirstObjectByType<FirstPersonController>();
        _camera = _player.CinemachineCameraTarget.transform;
        _cameraLocal = _camera.localPosition;

        _player.MovementLocked = true;
        _player.LookLocked = true;
        HUDState.Hidden = true;

        // stand the body on the floor under the start view
        Vector3 feet = _player.transform.position;
        if (Physics.Raycast(startView.position, Vector3.down, out RaycastHit hit, 20f, _player.GroundLayers, QueryTriggerInteraction.Ignore))
            feet = hit.point;
        _player.Teleport(feet, startView.eulerAngles.y, 0f);

        ResetStage();
        SnapTo(startView);
        _active = true;
    }

    private void ReleaseCamera()
    {
        if (!_active) return;
        _active = false;
        StopAllCoroutines();
        SetSpeed(1f);
        _shake = Vector3.zero;
        HUDState.Hidden = false;

        if (_player == null) return;
        _camera.localPosition = _cameraLocal;
        _player.SetLook(startView.eulerAngles.y, 0f);
        _player.MovementLocked = false;
        _player.LookLocked = false;
    }

    private void LateUpdate()
    {
        if (_active) _camera.SetPositionAndRotation(_pos + _shake, _rot);
    }

    private void OnRaceEnded(bool playerWon)
    {
        if (_active) StartCoroutine(Finish(playerWon ? playerHammer : opponentHammer));
    }

    private IEnumerator Finish(MashHammer hammer)
    {
        // Starts during the hang and arrives as the hammer lands
        float lead = Mathf.Min(tiltLead, hammer.HangTime);
        yield return new WaitForSeconds(hammer.HangTime - lead);
        yield return MoveTo(impactView, lead + hammer.DropTime);

        StartCoroutine(Shake());
        yield return new WaitForSeconds(holdAfterImpact);
        yield return FlyUp();
        yield return new WaitForSeconds(endHold);

        ResetStage();  
        SnapTo(startView);
        MashTest.Instance.StartRace();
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

    private void SnapTo(Transform view)
    {
        _pos = view.position;
        _rot = view.rotation;
    }
    private IEnumerator FlyUp()
    {
        Vector3 start = _pos, head = headView.position, end = endView.position;
        Quaternion startRot = _rot;
        float travel = hitPoint.position.y - flyerTip.position.y;

        Debug.Log($"[Flyer] moving '{flyer.name}' by {travel:F2}. Tip '{flyerTip.name}' at {flyerTip.position.y:F2}, hit point '{hitPoint.name}' at {hitPoint.position.y:F2}");

        // camera speed as it passes the head, shared by both halves so it never stops
        Vector3 pass = (end - start) / (flightTime + settleTime);
        float limit = 2.5f * Mathf.Min(Vector3.Distance(start, head) / flightTime, Vector3.Distance(head, end) / settleTime);
        pass = Vector3.ClampMagnitude(pass, limit);

        for (float t = 0f; t < 1f; t += Time.deltaTime / flightTime)
        {
            flyer.position = _flyerHome + Vector3.up * (travel * (t + launchKick * t * (1f - t)));
            _pos = Curve(start, Vector3.zero, head, pass * flightTime, t);

            // lock onto the flyer, then ease into the head framing
            Quaternion look = Quaternion.LookRotation(flyerTip.position - _pos);
            _rot = Quaternion.Slerp(startRot, look, Mathf.SmoothStep(0f, 1f, t / 0.3f));
            _rot = Quaternion.Slerp(_rot, headView.rotation, Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.4f));
            float left = hitPoint.position.y - flyerTip.position.y;
            SetSpeed(Mathf.SmoothStep(slowScale, 1f, left / slowDistance));
            yield return null;
        }

        flyer.position = _flyerHome + Vector3.up * travel;
        this.head.HeadBurst(-headView.forward);   // out the front, toward the camera
        headAnimator.enabled = false;

        for (float t = 0f; t < 1f; t += Time.deltaTime / settleTime)
        {
            _pos = Curve(head, pass * settleTime, end, Vector3.zero, t);
            _rot = Quaternion.Slerp(headView.rotation, endView.rotation, Mathf.SmoothStep(0f, 1f, t));
            SetSpeed(Mathf.SmoothStep(slowScale, 1f, (t - slowRelease) / (1f - slowRelease)));
            yield return null;
        }
        SnapTo(endView);
        SetSpeed(1f);
    }

    // Smooth path between two points with a set speed at each end
    private static Vector3 Curve(Vector3 a, Vector3 aSpeed, Vector3 b, Vector3 bSpeed, float t)
    {
        float t2 = t * t, t3 = t2 * t;
        return (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * aSpeed
             + (-2f * t3 + 3f * t2) * b + (t3 - t2) * bSpeed;
    }
    private void SetSpeed(float speed)
    {
        if (Time.timeScale == 0f) return;   // paused, leave it alone
        Time.timeScale = speed;
        Time.fixedDeltaTime = _fixedStep * speed;   // keeps gibs smooth in slow-mo
    }

    // Puts everything back before a race. Call it while the screen is black
    private void ResetStage()
    {
        flyer.position = _flyerHome;
        headSwap.Restore();
        headAnimator.enabled = true;
    }
}