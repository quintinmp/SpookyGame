using UnityEngine;
using EasyDoorSystem;

public class DoorInteractable : MonoBehaviour, IInteractable
{
    public AudioClip lockedSound;
    [Range(0f, 1f)] public float lockedVolume = 1f;

    [Header("One-Way Lock")]
    [SerializeField] private bool startsLocked = false;
    [Tooltip("Empty in the doorway, blue Z arrow pointing into the side that can unlock. Leave empty for a normal lock.")]
    [SerializeField] private Transform unlockSide;
    public AudioClip unlockSound;
    [Range(0f, 1f)] public float unlockVolume = 1f;

    private EasyDoor door;
    private AudioSource audioSource;
    private bool locked;

    void Awake()
    {
        locked = startsLocked;
    }

    void Start()
    {
        door = GetComponent<EasyDoor>();
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.spatialBlend = 1f;
        audioSource.playOnAwake = false;
    }

    public bool IsLocked => locked;
    public void Lock() => locked = true;

    public string InteractPrompt
    {
        get
        {
            if (locked)
            {
                if (unlockSide == null) return "Locked";
                return PlayerOnUnlockSide() ? "Unlock" : "Locked from the other side";
            }
            return door.IsOpen ? "Close" : "Open";
        }
    }

    public void Interact()
    {
        if (locked)
        {
            if (unlockSide != null && PlayerOnUnlockSide())
            {
                locked = false;
                if (unlockSound != null) audioSource.PlayOneShot(unlockSound, unlockVolume);
                return;
            }

            if (lockedSound != null) audioSource.PlayOneShot(lockedSound, lockedVolume);
            return;
        }

        door.ToggleDoor();
    }

    private bool PlayerOnUnlockSide()
    {
        Transform player = BootstrapLoader.Instance != null ? BootstrapLoader.Instance.Player : null;
        if (player == null) return false;

        Vector3 toPlayer = player.position - unlockSide.position;
        return Vector3.Dot(toPlayer, unlockSide.forward) > 0f;
    }
}