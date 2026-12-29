using UnityEngine;

public class GalleryCounter : MonoBehaviour, IInteractable
{
    [SerializeField] private ShootingGallery gallery;
    [SerializeField] private string prompt = "Play";
    [SerializeField, TextArea] private string question = "Want to play?";

    public string InteractPrompt => gallery.IsRunning || !gallery.CanPlay ? "" : $"{prompt} Stage {gallery.StageNumber}";
    public bool ShowButton => !gallery.IsRunning && gallery.CanPlay;

    public void Interact() => DialogueBox.Instance.Show(gallery.Host.Speaker, gallery.Intro, question, gallery.TryStartRound);
}