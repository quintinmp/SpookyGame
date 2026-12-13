using UnityEngine;

public class SaveStation : MonoBehaviour, IInteractable
{
    [SerializeField] private string prompt = "Use Save Station";
    [Tooltip("Where the player loads in. Blue Z arrow = facing. Give it a unique Spawn ID.")]
    [SerializeField] private SpawnPoint loadSpawn;


    public string InteractPrompt =>
        SaveMenu.Instance != null && SaveMenu.Instance.IsOpen ? "" : prompt;

    public void Interact()
    {
        if (SaveMenu.Instance == null || SaveMenu.Instance.IsOpen) return;
        if (loadSpawn == null)
        {
            Debug.LogError($"{name}: Load Spawn not assigned", this);
            return;
        }

        // Save item check goes here later
        SaveMenu.Instance.Open(loadSpawn.SpawnID);
    }
}