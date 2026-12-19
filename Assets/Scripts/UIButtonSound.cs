using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Selectable))]
public class UIButtonSound : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    [SerializeField] private bool isBack;   // tick on Back buttons

    private UISounds sounds;
    private Selectable selectable;

    void Awake()
    {
        sounds = GetComponentInParent<UISounds>(true);
        selectable = GetComponent<Selectable>();
        if (selectable is Button button)
            button.onClick.AddListener(PlayClick);
    }

    void PlayClick()
    {
        if (sounds == null) return;
        if (isBack) sounds.PlayBack();
        else sounds.PlayClick();
    }

    public void OnPointerEnter(PointerEventData e)
    {
        if (sounds != null && selectable.interactable) sounds.PlayMove();
    }

    public void OnSelect(BaseEventData e)
    {
        // Only controller/keyboard moves count. Selection set by code (the menu opening)
        // or by a mouse click stays silent.
        if (sounds != null && e is AxisEventData && selectable.interactable) sounds.PlayMove();
    }
}