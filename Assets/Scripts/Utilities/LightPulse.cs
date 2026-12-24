using UnityEngine;

[RequireComponent(typeof(Light))]
public class LightPulse : MonoBehaviour
{
    [SerializeField] private float minIntensity = 0.5f;
    [SerializeField] private float maxIntensity = 1.5f;

    [Tooltip("Seconds for one full cycle (min -> max -> min)")]
    [Min(0.01f)][SerializeField] private float cycleTime = 1f;

    [Tooltip("On = fades up and down. Off = snaps between min and max.")]
    [SerializeField] private bool smooth = true;

    private Light pulseLight;
    private float phase; // 0 to 1 through the current cycle

    void Awake()
    {
        pulseLight = GetComponent<Light>();
    }

    void OnEnable()
    {
        phase = 0f;
    }

    void Update()
    {
        phase = Mathf.Repeat(phase + Time.deltaTime / cycleTime, 1f);

        float t = smooth
            ? 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f)
            : (phase < 0.5f ? 0f : 1f);

        pulseLight.intensity = Mathf.Lerp(minIntensity, maxIntensity, t);
    }
}