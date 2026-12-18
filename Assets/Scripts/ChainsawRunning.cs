using UnityEngine;

public class ChainsawRunning : MonoBehaviour
{
    [SerializeField] private ParticleSystem exhaustSmoke;
    [SerializeField] private EnemyHealth health;

    [Header("Shake")]
    [SerializeField] private float shakePosition = 0.003f;   // meters
    [SerializeField] private float shakeRotation = 0.6f;     // degrees
    [SerializeField] private float shakeSpeed = 40f;         // how fast it buzzes

    private Vector3 _basePos;
    private Quaternion _baseRot;
    private bool _running = true;
    private float _seed;

    private void Start()
    {
        _basePos = transform.localPosition;
        _baseRot = transform.localRotation;
        _seed = Random.value * 100f;
    }

    private void OnEnable()
    {
        if (health != null) health.OnDied += Stop;
    }

    private void OnDisable()
    {
        if (health != null) health.OnDied -= Stop;
    }

    private void LateUpdate()
    {
        if (!_running) return;

        float t = Time.time * shakeSpeed + _seed;
        Vector3 posOffset = new Vector3(
            Mathf.PerlinNoise(t, 0f) - 0.5f,
            Mathf.PerlinNoise(0f, t) - 0.5f,
            Mathf.PerlinNoise(t, t) - 0.5f) * 2f * shakePosition;

        Vector3 rotOffset = new Vector3(
            Mathf.PerlinNoise(t + 10f, 0f) - 0.5f,
            Mathf.PerlinNoise(0f, t + 10f) - 0.5f,
            Mathf.PerlinNoise(t + 10f, t + 10f) - 0.5f) * 2f * shakeRotation;

        transform.localPosition = _basePos + posOffset;
        transform.localRotation = _baseRot * Quaternion.Euler(rotOffset);
    }

    private void Stop()
    {
        if (!_running) return;   // already stopped; a second death leaves it alone
        _running = false;

        // Only snap back while it's still held. Once dropped, local = world, which would teleport it.
        if (transform.parent != null)
        {
            transform.localPosition = _basePos;
            transform.localRotation = _baseRot;
        }

        if (exhaustSmoke != null)
            exhaustSmoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }
}