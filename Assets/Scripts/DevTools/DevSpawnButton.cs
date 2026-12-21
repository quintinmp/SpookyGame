using UnityEngine;

// Spawns DevSpawn.Count of one enemy into an area. Same object as the button's collider.
public class DevSpawnButton : MonoBehaviour, IInteractable
{
    [SerializeField] private GameObject enemyPrefab;
    [SerializeField] private EnemySpawnArea area;
    [SerializeField] private string prompt = "Spawn";
    [SerializeField] private AudioClip pressSound;

    public string InteractPrompt => prompt;

    public void Interact()
    {
        area.Spawn(enemyPrefab, DevSpawn.Count);
        if (pressSound != null) AudioSource.PlayClipAtPoint(pressSound, transform.position);
    }
}