public interface IInteractable
{
    string InteractPrompt { get; }
    void Interact();

    // False when pressing does nothing right now: prompt shows without the button image
    bool ShowButton => true;
}