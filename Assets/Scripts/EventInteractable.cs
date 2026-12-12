using System.Collections;
using UnityEngine;
using UnityEngine.Events;

public class EventInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private string prompt = "Power On";
    [SerializeField] private bool startsEnabled = false;
    [SerializeField] private bool singleUse = true;

    [Header("Events")]
    public UnityEvent onInteract;            // fires immediately
    [SerializeField] private float delay = 0.6f;
    public UnityEvent onInteractDelayed;     // fires after the delay

    private bool interactionEnabled;
    private bool used;

    void Awake() => interactionEnabled = startsEnabled;

    public string InteractPrompt => CanUse ? prompt : "";

    private bool CanUse => interactionEnabled && !(singleUse && used);

    public void EnableInteraction() => interactionEnabled = true;

    public void Interact()
    {
        if (!CanUse) return;
        used = true;

        onInteract.Invoke();
        StartCoroutine(DelayedRoutine());
    }

    IEnumerator DelayedRoutine()
    {
        yield return new WaitForSeconds(delay);
        onInteractDelayed.Invoke();
    }
}