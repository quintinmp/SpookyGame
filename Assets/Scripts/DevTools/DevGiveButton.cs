using UnityEngine;

// Gives one or more items when pressed. Single item or a combo loadout.
// Same object as the button's collider.
public class DevGiveButton : MonoBehaviour, IInteractable
{
    [System.Serializable]
    private struct Entry
    {
        public ItemPickup.ItemType type;
        [Tooltip("Pistol/Shotgun: rounds loaded in the gun. Ammo/Heal/Token: how many")]
        public int amount;
        public string keyId;   // Key only
    }

    [SerializeField] private Entry[] items;
    [SerializeField] private string prompt = "Take";
    [Tooltip("Shown in the pickup popup. Empty = no popup")]
    [SerializeField] private string message = "";
    [SerializeField] private AudioClip pressSound;

    public string InteractPrompt => prompt;

    public void Interact()
    {
        foreach (Entry e in items)
            ItemPickup.Give(e.type, e.amount, e.keyId);

        if (!string.IsNullOrEmpty(message) && PickupPopup.Instance != null)
            PickupPopup.Instance.Show(message);

        if (pressSound != null) AudioSource.PlayClipAtPoint(pressSound, transform.position);
    }
}