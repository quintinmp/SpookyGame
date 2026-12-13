using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Mouse hover selects the button, so mouse and controller share one highlight
[RequireComponent(typeof(Selectable))]
public class SelectOnHover : MonoBehaviour, IPointerEnterHandler
{
	private Selectable selectable;

	void Awake() => selectable = GetComponent<Selectable>();

	public void OnPointerEnter(PointerEventData eventData)
	{
		if (selectable.IsInteractable() && EventSystem.current != null)
			EventSystem.current.SetSelectedGameObject(gameObject);
	}
}