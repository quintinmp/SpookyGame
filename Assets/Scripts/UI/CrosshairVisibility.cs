using UnityEngine;
using UnityEngine.UI;

// Hides the crosshair while any menu is open
[RequireComponent(typeof(Graphic))]
public class CrosshairVisibility : MonoBehaviour
{
    private Graphic graphic;

    void Awake() => graphic = GetComponent<Graphic>();
    void LateUpdate() => graphic.enabled = !MenuState.AnyOpen && !MashSequence.Playing;

}