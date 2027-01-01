using UnityEngine;

public class MashCounter : MonoBehaviour, IInteractable
{
    [SerializeField] private MashSequence game;
    [SerializeField] private string prompt = "Play";

    public string InteractPrompt => game.IsRunning || !game.CanPlay ? "" : $"{prompt} Stage {game.StageNumber}";
    public bool ShowButton => !game.IsRunning && game.CanPlay;

    public void Interact() => game.TryStart();
}