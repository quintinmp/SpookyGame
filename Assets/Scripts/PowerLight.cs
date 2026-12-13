using System.Collections;
using UnityEngine;

public class PowerLight : MonoBehaviour
{
    [SerializeField] private Renderer bulbRenderer;
    [SerializeField] private Light bulbLight;
    [ColorUsage(false, true)]
    [SerializeField] private Color poweredEmission = Color.green * 4f;
    [SerializeField] private Color poweredLightColor = Color.green;

    [Header("Flicker")]
    [SerializeField] private bool flickerOnSwitch = true;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip powerOnClip;
    [SerializeField] private AudioSource humSource;   // optional looping hum, Play On Awake off

    private Material bulbMat;
    private Color startEmission;
    private Color startLightColor;
    private bool powered;
    private PersistentID pid;

    void Awake()
    {
        bulbMat = bulbRenderer.material;               // instance, not shared
        startEmission = bulbMat.GetColor("_EmissionColor");
        startLightColor = bulbLight.color;

        if (TryGetComponent(out pid) && pid.GetBool("light.powered"))
        {
            powered = true;
            Set(poweredEmission, poweredLightColor, true);
            if (humSource != null) humSource.Play();
        }
    }

    public void PowerOn()
    {
        if (powered) return;
        powered = true;
        if (pid != null) pid.SetBool("light.powered", true);

        if (audioSource != null && powerOnClip != null) audioSource.PlayOneShot(powerOnClip);
        StartCoroutine(SwitchRoutine());
    }

    IEnumerator SwitchRoutine()
    {
        if (flickerOnSwitch)
        {
            Set(Color.black, startLightColor, false);
            yield return new WaitForSeconds(0.12f);
            Set(startEmission, startLightColor, true);
            yield return new WaitForSeconds(0.06f);
            Set(Color.black, startLightColor, false);
            yield return new WaitForSeconds(0.2f);
        }

        Set(poweredEmission, poweredLightColor, true);
        if (humSource != null) humSource.Play();
    }

    void Set(Color emission, Color lightColor, bool lightOn)
    {
        bulbMat.SetColor("_EmissionColor", emission);
        bulbLight.color = lightColor;
        bulbLight.enabled = lightOn;
    }
}