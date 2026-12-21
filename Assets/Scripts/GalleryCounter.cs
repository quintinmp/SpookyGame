using UnityEngine;

public class GalleryCounter : MonoBehaviour, IInteractable
{
    [SerializeField] private ShootingGallery gallery;
    [SerializeField] private string prompt = "Play";

    public string InteractPrompt => gallery.IsRunning || !gallery.CanPlay ? "" : $"{prompt} Stage {gallery.StageNumber}";
    public bool ShowButton => !gallery.IsRunning && gallery.CanPlay;
    public void Interact() => gallery.TryStartRound();
}