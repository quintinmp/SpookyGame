using UnityEngine;

public class DevClearButton : MonoBehaviour, IInteractable
{
    public string InteractPrompt => "Clear";
    public void Interact() => DevSpawn.ClearSpawned();
}