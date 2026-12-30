using UnityEngine;

// Spawns DevSpawn.Count of one enemy into an area. Same object as the button's collider.
public class DevSpawnButton : MonoBehaviour, IInteractable
{
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private string prompt = "Spawn";
    [SerializeField] private AudioClip pressSound;
    [SerializeField] private string enemyName = "Enemy";
    [SerializeField] private string enemyPlural = "Enemies";

    public string InteractPrompt => prompt;

    public void Interact()
    {
        EnemyTestRoom room = DevSpawn.ActiveRoom;
        if (room == null) return;

        int count = DevSpawn.Count;
        room.Spawn(enemyPrefab, count);

        if (PickupPopup.Instance != null)
        {
            string name = count == 1 ? enemyName : enemyPlural;
            PickupPopup.Instance.Show($"Spawned {count} {name} in {room.RoomName} (Total: {DevSpawn.AliveCount()})");
        }

        if (pressSound != null) AudioSource.PlayClipAtPoint(pressSound, transform.position);
    }
}