using UnityEngine;

public class MashCounter : MonoBehaviour, IInteractable
{
    [SerializeField] private MashSequence game;
    [SerializeField] private string prompt = "Play";

    public string InteractPrompt => game.IsRunning ? "" : prompt;
    public bool ShowButton => !game.IsRunning;

    public void Interact() => game.TryStart();
}