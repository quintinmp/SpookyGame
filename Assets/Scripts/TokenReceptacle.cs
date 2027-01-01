using System.Collections;
using UnityEngine;
using UnityEngine.Events;

// Takes tokens, then fires onPaid. What happens next is wired per machine in the Inspector.
// One press pays the full price. Tokens go in one at a time.
public class TokenReceptacle : MonoBehaviour, IInteractable
{
    [SerializeField, Min(1)] private int price = 8;
    [Tooltip("Off = ignores the player until something calls SetOn(true).")]
    [SerializeField] private bool startsOn = true;
    [Tooltip("Popup text once paid. Empty = no popup.")]
    [SerializeField] private string paidMessage = "";

    [Header("Inserting")]
    [Tooltip("Seconds between each token.")]
    [SerializeField, Min(0f)] private float tokenInterval = 0.15f;
    [Tooltip("Pause after the last token, before onPaid.")]
    [SerializeField, Min(0f)] private float paidDelay = 0.4f;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip tokenSound;
    [SerializeField, Range(0f, 1f)] private float tokenVolume = 1f;
    [SerializeField] private AudioClip paidSound;
    [SerializeField, Range(0f, 1f)] private float paidVolume = 1f;

    [Space]
    public UnityEvent onPaid;

    private PersistentID pid;
    private bool isOn;
    private bool paid;
    private bool inserting;
    private int remaining;

    private bool CanAfford => PlayerInventory.Instance != null && PlayerInventory.Instance.Tokens >= price;

    public bool ShowButton => isOn && !paid && !inserting && CanAfford;

    public string InteractPrompt
    {
        get
        {
            if (!isOn || paid) return "";
            if (inserting) return remaining > 0 ? remaining.ToString() : "";
            string cost = price == 1 ? "1 Token" : $"{price} Tokens";
            return CanAfford ? $"Insert {cost}" : $"Needs {cost}";
        }
    }

    void Awake()
    {
        isOn = startsOn;

        if (TryGetComponent(out pid))
        {
            isOn = pid.GetBool("token.on", startsOn);
            paid = pid.GetBool("token.paid");
        }
    }

    // Cut off partway (scene unloaded, object disabled): nothing has been spent yet
    void OnDisable() => inserting = false;

    public void SetOn(bool on)
    {
        isOn = on;
        if (pid != null) pid.SetBool("token.on", on);
    }

    public void Interact()
    {
        if (!ShowButton) return;
        StartCoroutine(InsertTokens());
    }

    private IEnumerator InsertTokens()
    {
        inserting = true;
        remaining = price;

        while (remaining > 0)
        {
            remaining--;
            Play(tokenSound, tokenVolume);
            yield return new WaitForSeconds(tokenInterval);
        }

        yield return new WaitForSeconds(paidDelay);
        inserting = false;

        // Tokens, paid state and result all change together, so a save can't catch it halfway
        if (!PlayerInventory.Instance.TrySpendTokens(price)) yield break;

        paid = true;
        if (pid != null) pid.SetBool("token.paid", true);

        Play(paidSound, paidVolume);
        if (!string.IsNullOrEmpty(paidMessage) && PickupPopup.Instance != null)
            PickupPopup.Instance.Show(paidMessage);

        onPaid.Invoke();
    }

    private void Play(AudioClip clip, float volume)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip, volume);
    }
}