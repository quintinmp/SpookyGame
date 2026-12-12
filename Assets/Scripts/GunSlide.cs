using System.Collections;
using UnityEngine;

public class GunSlide : MonoBehaviour
{
    [SerializeField] private float slideDistance = -0.2f;
    [SerializeField] private float jamDistance = -0.05f;   // partway back when jammed
    [SerializeField] private float slideDuration = 0.05f;
    [SerializeField] private float returnDuration = 0.1f;

    private Vector3 _restPosition;
    private Coroutine _current;
    private bool _locked;

    public bool IsLocked => _locked;

    private void Start()
    {
        _restPosition = transform.localPosition;
    }

    public void Pull(bool lockBack = false)
    {
        _locked = lockBack;
        Run(Slide(lockBack));
    }

    public void Release()
    {
        if (!_locked) return;
        _locked = false;
        Run(MoveTo(_restPosition, returnDuration));
    }

    public void Jam()
    {
        _locked = true;
        Run(MoveTo(Offset(jamDistance), returnDuration));
    }

    private void Run(IEnumerator routine)
    {
        if (_current != null) StopCoroutine(_current);
        _current = StartCoroutine(routine);
    }

    private Vector3 Offset(float distance) =>
        new Vector3(_restPosition.x + distance, _restPosition.y, _restPosition.z);

    private IEnumerator Slide(bool lockBack)
    {
        yield return MoveTo(Offset(slideDistance), slideDuration);
        if (lockBack) yield break;
        yield return MoveTo(_restPosition, returnDuration);
    }

    private IEnumerator MoveTo(Vector3 target, float duration)
    {
        Vector3 from = transform.localPosition;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            transform.localPosition = Vector3.Lerp(from, target, t);
            yield return null;
        }
        transform.localPosition = target;
    }
}