using UnityEngine;

// Oil filter: goes straight onto the pistol, never into the inventory.
// Only usable with the pistol out and nothing already attached.
public class SuppressorPickup : MonoBehaviour, IInteractable
{
    [SerializeField] private string attachPrompt = "Attach";
    [SerializeField] private string needsPistolPrompt = "Needs pistol";
    [SerializeField] private string alreadyOnPrompt = "Already attached";
    [SerializeField] private string popupMessage = "Attached Oil Filter";
    [SerializeField] private AudioClip attachSound;
    [SerializeField, Range(0f, 1f)] private float attachVolume = 1f;

    private PersistentID pid;

    private static bool PistolOut => GunShoot.Suppressible != null
                                     && GunShoot.Suppressible.isActiveAndEnabled
                                     && GunShoot.Suppressible.IsEquipped;
    private static bool CanAttach => PistolOut && !GunShoot.Suppressible.IsSuppressed;

    public bool ShowButton => CanAttach;
    public string InteractPrompt => CanAttach ? attachPrompt : PistolOut ? alreadyOnPrompt : needsPistolPrompt;

    void Awake()
    {
        if (TryGetComponent(out pid) && pid.GetBool("pickup.taken"))
            Destroy(gameObject);
    }

    public void Interact()
    {
        if (!CanAttach) return;

        GunShoot.Suppressible.SetSuppressed(true);
        if (pid != null) pid.SetBool("pickup.taken", true);

        if (PickupPopup.Instance != null) PickupPopup.Instance.Show(popupMessage);
        if (attachSound != null) AudioSource.PlayClipAtPoint(attachSound, transform.position, attachVolume);

        Destroy(gameObject);
    }
}