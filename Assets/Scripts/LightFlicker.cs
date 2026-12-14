using System.Collections;
using UnityEngine;

public class LightFlicker : MonoBehaviour
{
    public float minIntensity = 0.5f;
    public float maxIntensity = 1.5f;
    public float minInterval = 0.05f;
    public float maxInterval = 0.2f;

    [Header("Sparks (optional)")]
    [SerializeField] private ParticleSystem sparks;
    [SerializeField] private AudioSource sparkSource;
    [SerializeField] private AudioClip[] sparkClips;
    [Tooltip("How close to max intensity counts as a peak (0.9 = top 10%)")]
    [Range(0f, 1f)][SerializeField] private float peakThreshold = 0.9f;
    [SerializeField] private float sparkCooldown = 0.5f;
    [SerializeField] private float pitchVariation = 0.1f;

    private Light flickerLight;
    private float lastSparkTime = -Mathf.Infinity;

    void Start()
    {
        flickerLight = GetComponent<Light>();
        StartCoroutine(Flicker());
    }

    IEnumerator Flicker()
    {
        while (true)
        {
            float t = Random.value;
            flickerLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, t);

            if (t >= peakThreshold) TrySpark();

            yield return new WaitForSeconds(Random.Range(minInterval, maxInterval));
        }
    }

    void TrySpark()
    {
        if (Time.time < lastSparkTime + sparkCooldown) return;
        lastSparkTime = Time.time;

        if (sparks != null) sparks.Play();

        if (sparkSource != null && sparkClips != null && sparkClips.Length > 0)
        {
            sparkSource.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            sparkSource.PlayOneShot(sparkClips[Random.Range(0, sparkClips.Length)]);
        }
    }
}