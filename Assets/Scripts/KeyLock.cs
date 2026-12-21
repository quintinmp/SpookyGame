using UnityEngine;
using UnityEngine.Events;

public class KeyLock : MonoBehaviour, IInteractable
{
    [Header("Key")]
    [SerializeField] private string requiredKeyId = "Red";
    [SerializeField] private string keyDisplayName = "Red Key";
    [SerializeField] private bool consumeKey = true;

    [Header("Prompts")]
    [SerializeField] private string lockedPrompt = "Needs {0}";   // {0} = keyDisplayName
    [SerializeField] private string unlockPrompt = "Use {0}";

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip lockedClip;
    [SerializeField] private AudioClip unlockClip;

    [Header("Events")]
    public UnityEvent onUnlocked;

    private bool unlocked;
    private PersistentID pid;
    public bool IsUnlocked => unlocked;
    public bool ShowButton => HasKey();

    void Awake()
    {
        if (TryGetComponent(out pid))
            unlocked = pid.GetBool("lock.unlocked");
    }

    public string InteractPrompt
    {
        get
        {
            if (unlocked) return "";
            return string.Format(HasKey() ? unlockPrompt : lockedPrompt, keyDisplayName);
        }
    }

    public void Interact()
    {
        if (unlocked) return;

        if (!HasKey())
        {
            if (audioSource != null && lockedClip != null) audioSource.PlayOneShot(lockedClip);
            return;
        }

        unlocked = true;
        if (pid != null) pid.SetBool("lock.unlocked", true);
        if (consumeKey) PlayerInventory.Instance.RemoveKey(requiredKeyId);
        if (audioSource != null && unlockClip != null) audioSource.PlayOneShot(unlockClip);

        onUnlocked.Invoke();
    }

    private bool HasKey() =>
        PlayerInventory.Instance != null && PlayerInventory.Instance.HasKey(requiredKeyId);
}