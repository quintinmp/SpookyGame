using UnityEngine;

public class ItemPickup : MonoBehaviour, IInteractable
{
    public enum ItemType { Pistol, Flashlight, Ammo, Key, Shotgun, ShellAmmo, Heal, Token }

    [SerializeField] private ItemType itemType;
    [SerializeField] private int amount = 15;
    [SerializeField] private string keyId = "";          // only used when Item Type is Key
    [Tooltip("Name in the pickup popup. Empty = default for the type.")]
    [SerializeField] private string displayName = "";
    [SerializeField] private string prompt = "Take";
    [SerializeField] private AudioClip pickupSound;
    [SerializeField, Range(0f, 1f)] private float pickupVolume = 1f;

    private PersistentID pid;

    public string InteractPrompt => prompt;
    public ItemType Type => itemType;
    public int Amount => amount;

    void Awake()
    {
        if (TryGetComponent(out pid) && pid.GetBool("pickup.taken"))
            Destroy(gameObject);
    }

    public void Interact() => Collect(false);

    // quiet = no popup or sound (the caller shows one combined message, e.g. the token bin)
    public void Collect(bool quiet)
    {
        Give(itemType, amount, keyId);

        if (pid != null) pid.SetBool("pickup.taken", true);

        if (!quiet)
        {
            if (PickupPopup.Instance != null)
                PickupPopup.Instance.Show(PopupMessage());

            if (pickupSound != null)
                AudioSource.PlayClipAtPoint(pickupSound, transform.position, pickupVolume);
        }

        Destroy(gameObject);
    }

    // Gives an item straight to the player. Used by pickups and dev buttons.
    public static void Give(ItemType type, int amount, string keyId = "")
    {
        switch (type)
        {
            case ItemType.Pistol: PlayerInventory.Instance.GiveGun(amount); break;
            case ItemType.Shotgun: PlayerInventory.Instance.GiveShotgun(amount); break;
            case ItemType.Flashlight: PlayerInventory.Instance.GiveFlashlight(); break;
            case ItemType.Ammo: PlayerInventory.Instance.AddPistolAmmo(amount); break;
            case ItemType.Key: PlayerInventory.Instance.AddKey(keyId); break;
            case ItemType.ShellAmmo: PlayerInventory.Instance.AddAmmo(AmmoType.Shells, amount); break;
            case ItemType.Heal: PlayerInventory.Instance.AddHeals(amount); break;
            case ItemType.Token: PlayerInventory.Instance.AddTokens(amount); break;
        }
    }

    string PopupMessage()
    {
        if (itemType == ItemType.Ammo)
            return $"Picked up +{amount} Rounds";

        if (itemType == ItemType.ShellAmmo)
            return $"Picked up +{amount} Shells";

        if (itemType == ItemType.Heal)
            return amount > 1 ? $"Picked up {amount} Heals" : "Picked up a Heal";

        if (itemType == ItemType.Token)
            return amount > 1 ? $"Picked up {amount} Tokens" : "Picked up a Token";

        string name = !string.IsNullOrEmpty(displayName) ? displayName : itemType switch
        {
            ItemType.Pistol => "Pistol",
            ItemType.Shotgun => "Shotgun",
            ItemType.Flashlight => "Flashlight",
            ItemType.Key => $"{keyId} Key",
            _ => itemType.ToString()
        };
        return $"Picked up {name}";
    }
}