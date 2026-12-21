using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ButtonScale : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    [SerializeField] private Transform target;       // the TMP text; leave empty to scale the whole button
    [SerializeField] private float activeScale = 1.1f;
    [SerializeField] private float speed = 12f;

    private Selectable selectable;
    private Vector3 baseScale;
    private bool hovered, selected;

    void Awake()
    {
        if (target == null) target = transform;
        baseScale = target.localScale;
        selectable = GetComponent<Selectable>();
    }

    void OnDisable()
    {
        hovered = selected = false;
        target.localScale = baseScale;   // panels switching off don't leave a button stuck big
    }

    void Update()
    {
        bool active = (hovered || selected) && (selectable == null || selectable.interactable);
        Vector3 goal = active ? baseScale * activeScale : baseScale;
        target.localScale = Vector3.Lerp(target.localScale, goal, speed * Time.unscaledDeltaTime);
    }

    public void OnPointerEnter(PointerEventData e) => hovered = true;
    public void OnPointerExit(PointerEventData e) => hovered = false;
    public void OnSelect(BaseEventData e) => selected = true;
    public void OnDeselect(BaseEventData e) => selected = false;
}