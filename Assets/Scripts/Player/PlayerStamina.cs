using System.Collections;
using StarterAssets;
using UnityEngine;

// Limited sprint. Running out exhausts the player: slowed, no sprint, panting until recovered.
public class PlayerStamina : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private FirstPersonController controller;
    [SerializeField] private StarterAssetsInputs input;
    [SerializeField] private CharacterController characterController;

    [Header("Stamina")]
    [SerializeField] private float maxStamina = 5f;          // seconds of sprint from full
    [SerializeField] private float regenDelay = 1f;          // wait after sprinting before refilling
    [SerializeField] private float regenRate = 1f;           // stamina per second
    [SerializeField] private float exhaustedRegenRate = 0.5f;               // refill speed while exhausted
    [SerializeField, Range(0f, 1f)] private float sprintThreshold = 0.25f;  // fraction needed before sprint unlocks

    [Header("Panting")]
    [SerializeField] private AudioSource pantSource;         // looping, Play On Awake off
    [SerializeField, Range(0f, 1f)] private float pantVolume = 0.8f;
    [SerializeField] private float pantFadeOut = 1f;

    public bool IsExhausted { get; private set; }
    public float Stamina01 => stamina / maxStamina;

    private float stamina;
    private float regenTimer;
    private Coroutine fadeRoutine;

    private void Start()
    {
        stamina = maxStamina;
    }

    private void Update()
    {
        if (DevCheats.IsOn(DevCheat.InfiniteStamina))
        {
            stamina = maxStamina;
            if (IsExhausted) Recover();   // turning it on mid-pant ends the panting
            return;
        }

        if (IsExhausted)
        {
            stamina = Mathf.Min(maxStamina, stamina + exhaustedRegenRate * Time.deltaTime);
            if (stamina >= maxStamina * sprintThreshold) Recover();
            return;
        }

        if (IsSprinting())
        {
            stamina -= Time.deltaTime;
            regenTimer = regenDelay;
            if (stamina <= 0f) Exhaust();
        }
        else if (regenTimer > 0f)
        {
            regenTimer -= Time.deltaTime;
        }
        else
        {
            stamina = Mathf.Min(maxStamina, stamina + regenRate * Time.deltaTime);
        }
    }

    private bool IsSprinting()
    {
        if (!input.sprint) return false;
        Vector3 v = characterController.velocity;
        float horizontal = new Vector3(v.x, 0f, v.z).magnitude;
        return horizontal > controller.MoveSpeed + 0.1f;   // actually moving faster than walk
    }

    private void Exhaust()
    {
        stamina = 0f;
        IsExhausted = true;

        if (pantSource != null)
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            pantSource.volume = pantVolume;
            pantSource.Play();
        }
    }

    private void Recover()
    {
        IsExhausted = false;
        regenTimer = 0f;   // keep refilling at the normal rate from here

        if (pantSource != null)
        {
            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeOutPant());
        }
    }

    private IEnumerator FadeOutPant()
    {
        float start = pantSource.volume;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / pantFadeOut;
            pantSource.volume = Mathf.Lerp(start, 0f, t);
            yield return null;
        }
        pantSource.Stop();
        fadeRoutine = null;
    }

    // Takes the cost only if there's enough. Never causes exhaustion.
    public bool TrySpend(float amount)
    {
        if (DevCheats.IsOn(DevCheat.InfiniteStamina)) return true;
        if (IsExhausted || stamina < amount) return false;

        stamina -= amount;
        regenTimer = regenDelay;
        return true;
    }
}