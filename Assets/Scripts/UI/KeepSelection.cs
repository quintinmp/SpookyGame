using UnityEngine;
using UnityEngine.EventSystems;

// Restores the last selected UI element when the selection gets cleared
// (clicking empty space or outside the window), so controller navigation keeps working
[RequireComponent(typeof(EventSystem))]
public class KeepSelection : MonoBehaviour
{
    private EventSystem eventSystem;
    private GameObject lastSelected;

    void Awake() => eventSystem = GetComponent<EventSystem>();

    void Update()
    {
        GameObject current = eventSystem.currentSelectedGameObject;

        if (current != null && current.activeInHierarchy)
        {
            lastSelected = current;
            return;
        }

        if (lastSelected != null && lastSelected.activeInHierarchy)
            eventSystem.SetSelectedGameObject(lastSelected);
    }
}