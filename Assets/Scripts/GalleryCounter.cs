using UnityEngine;

public class GalleryCounter : MonoBehaviour, IInteractable
{
    [SerializeField] private ShootingGallery gallery;
    [SerializeField] private string prompt = "Play";

    public string InteractPrompt => gallery.IsRunning ? "" : prompt;
    public bool ShowButton => !gallery.IsRunning;
    public void Interact() => gallery.TryStartRound();
}