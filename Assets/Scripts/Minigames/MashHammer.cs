using System.Collections;
using UnityEngine;

// Moves the hammer up and down with its side's height, and slams it when that side wins
public class MashHammer : MonoBehaviour
{
    [SerializeField] private bool isPlayer;
    [SerializeField] private float travel = 5f;        // meters from bottom to top
    [SerializeField] private float followSpeed = 10f;  // lower = heavier

    [Header("Slam")]
    [SerializeField] private float hangTime = 0.15f;   // reaches the top and holds for a moment
    [SerializeField] private float dropTime = 0.25f;
    [SerializeField] private float bounceHeight = 0.05f; // fraction of travel
    [SerializeField] private float bounceTime = 0.25f;
    [SerializeField] private float riseTime = 0.1f;   // last bit up to the top

    private Vector3 _bottom;
    private float _shown;   // 0 = bottom, 1 = top
    private bool _slamming;
    public float HangTime => riseTime + hangTime;
    public float DropTime => dropTime;

    private void Awake() => _bottom = transform.position;
    private void OnEnable() => MashTest.RaceEnded += OnRaceEnded;

    private void OnDisable()
    {
        MashTest.RaceEnded -= OnRaceEnded;
        _slamming = false;
    }

    private void Update()
    {
        if (_slamming) return;
        float target = isPlayer ? MashTest.PlayerHeight : MashTest.OpponentHeight;
        _shown = Mathf.Lerp(_shown, target, 1f - Mathf.Exp(-followSpeed * Time.deltaTime));
    }

    private void LateUpdate() => transform.position = _bottom + Vector3.up * (travel * _shown);

    private void OnRaceEnded(bool playerWon)
    {
        if (playerWon != isPlayer) return;   // the loser just sinks back down
        StopAllCoroutines();
        StartCoroutine(Slam());
    }

    private IEnumerator Slam()
    {
        _slamming = true;

        float from = _shown;
        for (float t = 0f; t < 1f; t += Time.deltaTime / riseTime)
        {
            _shown = Mathf.Lerp(from, 1f, t);
            yield return null;
        }
        _shown = 1f;
        yield return new WaitForSeconds(hangTime);   // the pause

        for (float t = 0f; t < 1f; t += Time.deltaTime / dropTime)
        {
            _shown = 1f - t * t;   // speeds up as it falls
            yield return null;
        }

        for (float t = 0f; t < 1f; t += Time.deltaTime / bounceTime)
        {
            _shown = bounceHeight * 4f * t * (1f - t);
            yield return null;
        }

        _shown = 0f;
        _slamming = false;
    }

    // Line up to the top position when selected
    private void OnDrawGizmosSelected()
    {
        Vector3 bottom = Application.isPlaying ? _bottom : transform.position;
        Vector3 top = bottom + Vector3.up * travel;
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(bottom, top);
        Gizmos.DrawWireSphere(top, 0.2f);
    }
}