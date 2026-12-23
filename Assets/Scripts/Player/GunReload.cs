using System.Collections;
using UnityEngine;

public class GunReload : MonoBehaviour
{
    [Header("Parts")]
    [SerializeField] private Transform magazine;
    [SerializeField] private Transform magOutPoint;

    [Header("Pose")]
    [SerializeField] private float raiseHeight = 0.08f;
    [SerializeField] private float tiltAngle = 30f;   // clockwise on screen
    [SerializeField] private float sideOffset = 0.03f;   // positive = right

    [Header("Timing")]
    [SerializeField] private float raiseDuration = 0.2f;
    [SerializeField] private float magOutDuration = 0.15f;
    [SerializeField] private float magInDuration = 0.15f;
    [SerializeField] private float lowerDuration = 0.2f;

    [Header("Jam")]
    [SerializeField] private Transform topRound;
    [SerializeField] private Transform jamRoundPoint;

    private Vector3 _restPos;
    private Vector3 _magRestPos;
    private Vector3 _roundRestPos;
    private Quaternion _roundRestRot;

    private void Start()
    {
        _restPos = transform.localPosition;
        _magRestPos = magazine.localPosition;
        _roundRestPos = topRound.localPosition;
        _roundRestRot = topRound.localRotation;
    }

    public IEnumerator PlayOut()
    {
        yield return Pose(0f, 1f, raiseDuration);
        yield return MoveMag(_magRestPos, magOutPoint.localPosition, magOutDuration);
    }

    public IEnumerator PlayIn()
    {
        yield return MoveMag(magOutPoint.localPosition, _magRestPos, magInDuration);
        yield return Pose(1f, 0f, lowerDuration);
    }

    private IEnumerator Pose(float from, float to, float duration)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            ApplyPose(Mathf.SmoothStep(from, to, t));
            yield return null;
        }
        ApplyPose(to);
    }

    public IEnumerator Raise() => Pose(0f, 1f, raiseDuration);
    public IEnumerator Lower() => Pose(1f, 0f, lowerDuration);

    private void ApplyPose(float k)
    {
        transform.localPosition = _restPos + (Vector3.up * raiseHeight + Vector3.right * sideOffset) * k;
        transform.localRotation = Quaternion.Euler(0f, 0f, -tiltAngle * k);
    }

    private IEnumerator MoveMag(Vector3 from, Vector3 to, float duration)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            magazine.localPosition = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        magazine.localPosition = to;
    }
    public void SetJamVisual(bool jammed)
    {
        topRound.localPosition = jammed ? jamRoundPoint.localPosition : _roundRestPos;
        topRound.localRotation = jammed ? jamRoundPoint.localRotation : _roundRestRot;
    }
}