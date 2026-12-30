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

    private FirstPersonController _player;
    private Transform _camera;
    private Vector3 _cameraLocal;   // where the camera sits on the player normally
    private Vector3 _pos, _shake;
    private Quaternion _rot;
    private bool _active;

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

        SnapTo(startView);
        _active = true;
    }

    private void ReleaseCamera()
    {
        if (!_active) return;
        _active = false;
        StopAllCoroutines();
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
        float lead = hammer.HangTime * 0.5f;
        yield return new WaitForSeconds(hammer.HangTime - lead);
        yield return MoveTo(impactView, lead + hammer.DropTime);

        StartCoroutine(Shake());
        yield return new WaitForSeconds(holdAfterImpact);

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
}