using UnityEngine;

public class ItemPickup : MonoBehaviour, IInteractable
{
    public enum ItemType { Gun, Flashlight, Ammo, Key }

    [SerializeField] private ItemType itemType;
    [SerializeField] private int amount = 15;
    [SerializeField] private string keyId = "";          // only used when Item Type is Key
    [Tooltip("Name in the pickup popup. Empty = default for the type.")]
    [SerializeField] private string displayName = "";
    [SerializeField] private string prompt = "Take";
    [SerializeField] private AudioClip pickupSound;

    private PersistentID pid;

    public string InteractPrompt => prompt;

    void Awake()
    {
        if (TryGetComponent(out pid) && pid.GetBool("pickup.taken"))
            Destroy(gameObject);
    }

    public void Interact()
    {
        switch (itemType)
        {
            case ItemType.Gun: PlayerInventory.Instance.GiveGun(amount); break;
            case ItemType.Flashlight: PlayerInventory.Instance.GiveFlashlight(); break;
            case ItemType.Ammo: PlayerInventory.Instance.AddPistolAmmo(amount); break;
            case ItemType.Key: PlayerInventory.Instance.AddKey(keyId); break;
        }

        if (PickupPopup.Instance != null)
            PickupPopup.Instance.Show(PopupMessage());

        if (pid != null) pid.SetBool("pickup.taken", true);

        if (pickupSound != null)
            AudioSource.PlayClipAtPoint(pickupSound, transform.position);

        Destroy(gameObject);
    }

    string PopupMessage()
    {
        if (itemType == ItemType.Ammo)
            return $"Picked up +{amount} Ammo";

        string name = !string.IsNullOrEmpty(displayName) ? displayName : itemType switch
        {
            ItemType.Gun => "Pistol",
            ItemType.Flashlight => "Flashlight",
            ItemType.Key => $"{keyId} Key",
            _ => itemType.ToString()
        };
        return $"Picked up {name}";
    }
}