using UnityEngine;

public class DoorButton : MonoBehaviour, IInteractable
{
    [SerializeField] private Elevator elevator;
    [SerializeField] private SlidingDoor door;

    public string InteractPrompt
    {
        get
        {
            if (!elevator.IsPowered) return "Needs Power";
            if (elevator.IsBusy) return "";            // mid-ride
            return door.IsOpen ? "Close" : "Open";
        }
    }

    public bool ShowButton => elevator.IsPowered && !elevator.IsBusy;

    public void Interact()
    {
        if (!elevator.IsPowered || elevator.IsBusy) return;

        if (door.IsOpen) door.Close();
        else door.Open();
    }
}