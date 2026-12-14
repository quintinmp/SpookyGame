using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class ThrowableNoise : MonoBehaviour
{
    [Header("Noise")]
    [SerializeField] private float noiseRadius = 12f;
    [SerializeField] private float minImpactSpeed = 2f;
    [SerializeField] private float loudImpactSpeed = 10f;   // speed for full radius
    [SerializeField] private float noiseCooldown = 0.3f;    // stops bounce spam

    [Header("Audio")]
    [SerializeField] private AudioClip[] impactClips;
    [SerializeField] private float impactVolume = 1f;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup outputGroup;

    [Header("Break")]
    [SerializeField] private bool breakOnImpact = true;
    [SerializeField] private GameObject breakEffectPrefab;  // optional shards/particles

    private float _lastNoiseTime = -Mathf.Infinity;

    private void OnCollisionEnter(Collision collision)
    {
        float speed = collision.relativeVelocity.magnitude;
        if (speed < minImpactSpeed) return;
        if (Time.time < _lastNoiseTime + noiseCooldown) return;
        _lastNoiseTime = Time.time;

        float loudness = Mathf.InverseLerp(minImpactSpeed, loudImpactSpeed, speed);
        Vector3 point = collision.GetContact(0).point;

        if (impactClips != null && impactClips.Length > 0)
        {
            AudioClip clip = impactClips[Random.Range(0, impactClips.Length)];
            AudioUtil.PlayClipAt(clip, point, impactVolume * Mathf.Lerp(0.5f, 1f, loudness), outputGroup);
        }

        NoiseSystem.Emit(point, noiseRadius * Mathf.Lerp(0.5f, 1f, loudness));

        if (breakOnImpact)
        {
            if (breakEffectPrefab != null)
                Instantiate(breakEffectPrefab, point, Quaternion.identity);
            Destroy(gameObject);
        }
    }
}