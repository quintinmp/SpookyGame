using UnityEngine;

public class GalleryCounter : MonoBehaviour, IInteractable
{
    [SerializeField] private ShootingGallery gallery;
    [SerializeField] private string prompt = "Play";
    [SerializeField, TextArea] private string[] lines;
    [SerializeField, TextArea] private string question = "Want to play?";

    public string InteractPrompt => gallery.IsRunning || !gallery.CanPlay ? "" : $"{prompt} Stage {gallery.StageNumber}";
    public bool ShowButton => !gallery.IsRunning && gallery.CanPlay;
    [SerializeField] private Transform lookTarget;   // empty on the NPC's head

    public void Interact() => DialogueBox.Instance.Show(lookTarget, lines, question, gallery.TryStartRound);
}