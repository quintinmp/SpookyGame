using System.Collections;
using UnityEngine;

// Fades an enemy's emissive eyes out and darkens them when it dies.
// Only goes on enemies that have glowing eyes, next to EnemyHealth.
public class EnemyEyeGlow : MonoBehaviour
{
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField] private Renderer eyeRenderer;
    [Tooltip("Which material slot on that renderer is the eyes (0 = first)")]
    [SerializeField] private int materialIndex = 0;
    [Tooltip("Wait after death before the fade starts")]
    [SerializeField] private float fadeDelay = 0.5f;
    [SerializeField] private float fadeDuration = 1.5f;
    [Tooltip("Base Map color the eyes end up as once dead")]
    [SerializeField] private Color deadColor = new Color(0.02f, 0.02f, 0.02f, 1f);

    private EnemyHealth health;
    private Material eyeMaterial;
    private Color startEmission;
    private Color startBase;

    void Awake()
    {
        health = GetComponent<EnemyHealth>();

        // .materials gives this enemy its own copy, so the others keep their glow
        eyeMaterial = eyeRenderer.materials[materialIndex];
        startEmission = eyeMaterial.GetColor(EmissionColor);
        startBase = eyeMaterial.GetColor(BaseColor);
    }

    void OnEnable()
    {
        if (health != null) health.OnDied += FadeOut;
    }

    void OnDisable()
    {
        if (health != null) health.OnDied -= FadeOut;
    }

    public void FadeOut()
    {
        StopAllCoroutines();
        StartCoroutine(FadeRoutine());
    }

    // Instant versions, no fade
    public void SetOff()
    {
        StopAllCoroutines();
        SetGlow(0f);
    }

    public void SetOn()
    {
        StopAllCoroutines();
        SetGlow(1f);
    }

    // 1 = fully lit, 0 = dead
    void SetGlow(float amount)
    {
        eyeMaterial.SetColor(EmissionColor, startEmission * amount);
        eyeMaterial.SetColor(BaseColor, Color.Lerp(deadColor, startBase, amount));
    }

    IEnumerator FadeRoutine()
    {
        yield return new WaitForSeconds(fadeDelay);

        for (float t = 0f; t < fadeDuration; t += Time.deltaTime)
        {
            // Squared so bright HDR eyes dim visibly from the start
            // instead of looking fully lit until the last moment
            float brightness = 1f - t / fadeDuration;
            SetGlow(brightness * brightness);
            yield return null;
        }

        SetGlow(0f);
    }
}