using System.Collections;
using UnityEngine;

// Controls an enemy's emissive eyes, plus an optional light on its head.
// Fades them out when it dies, and can change their color while it's fully aware of the player.
// Only goes on enemies that have glowing eyes, next to EnemyHealth.
public class EnemyEyeGlow : MonoBehaviour
{
    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    [SerializeField] private Renderer eyeRenderer;
    [Tooltip("Which material slot on that renderer is the eyes (0 = first)")]
    [SerializeField] private int materialIndex = 0;
    [Tooltip("Optional. Turns on, off and fades together with the eyes")]
    [SerializeField] private Light headLight;

    [Header("Fully aware")]
    [Tooltip("Change color while it's fully aware of the player")]
    [SerializeField] private bool changeWhenAware = false;
    [SerializeField] private Color awareColor = Color.red;
    [Tooltip("Seconds to change color, both ways. 0 = instant")]
    [SerializeField] private float colorChangeTime = 0.3f;

    [Header("Death")]
    [Tooltip("Wait after death before the fade starts")]
    [SerializeField] private float fadeDelay = 0.5f;
    [SerializeField] private float fadeDuration = 1.5f;
    [Tooltip("Base Map color the eyes end up as once dead")]
    [SerializeField] private Color deadColor = new Color(0.02f, 0.02f, 0.02f, 1f);

    private EnemyHealth health;
    private MonsterChase chase;
    private Material eyeMaterial;
    private Color startEmission;
    private Color startBase;
    private Color startLightColor;
    private float startLightIntensity;
    private float glow = 1f;    // 1 = fully lit, 0 = off
    private float aware;        // 0 = normal color, 1 = aware color
    private bool isAware;       // set by SetAware, for enemies without MonsterChase

    void Awake()
    {
        health = GetComponent<EnemyHealth>();
        chase = GetComponent<MonsterChase>();

        // .materials gives this enemy its own copy, so the others keep their glow
        eyeMaterial = eyeRenderer.materials[materialIndex];
        startEmission = eyeMaterial.GetColor(EmissionColor);
        startBase = eyeMaterial.GetColor(BaseColor);

        if (headLight != null)
        {
            startLightColor = headLight.color;
            startLightIntensity = headLight.intensity;
        }
    }

    void OnEnable()
    {
        if (health != null) health.OnDied += FadeOut;
    }

    void OnDisable()
    {
        if (health != null) health.OnDied -= FadeOut;
    }

    void Update()
    {
        // MonsterChase turns itself off at death, so the eyes die in the color they had
        if (!changeWhenAware || (chase != null && !chase.enabled)) return;

        bool awareNow = chase != null ? chase.Awareness >= 1f : isAware;
        float target = awareNow ? 1f : 0f;
        if (aware == target) return;

        aware = colorChangeTime > 0f
            ? Mathf.MoveTowards(aware, target, Time.deltaTime / colorChangeTime)
            : target;
        Apply();
    }

    // For enemies that don't use MonsterChase
    public void SetAware(bool value) => isAware = value;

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

    // 1 = fully lit, 0 = off
    void SetGlow(float amount)
    {
        glow = amount;
        Apply();
    }

    void Apply()
    {
        // The aware color keeps the same brightness as the normal glow
        Color awareEmission = awareColor * startEmission.maxColorComponent;
        eyeMaterial.SetColor(EmissionColor, Color.Lerp(startEmission, awareEmission, aware) * glow);

        Color litBase = Color.Lerp(startBase, awareColor, aware);
        eyeMaterial.SetColor(BaseColor, Color.Lerp(deadColor, litBase, glow));

        if (headLight != null)
        {
            headLight.color = Color.Lerp(startLightColor, awareColor, aware);
            headLight.intensity = startLightIntensity * glow;
            headLight.enabled = glow > 0f;
        }
    }

    IEnumerator FadeRoutine()
    {
        yield return new WaitForSeconds(fadeDelay);

        // Starts from the current glow, so eyes that are already off don't flash on
        float start = glow;
        for (float t = 0f; t < fadeDuration; t += Time.deltaTime)
        {
            // Squared so bright HDR eyes dim visibly from the start
            // instead of looking fully lit until the last moment
            float brightness = 1f - t / fadeDuration;
            SetGlow(start * brightness * brightness);
            yield return null;
        }

        SetGlow(0f);
    }
}