using UnityEngine;

// Gun icon + equip glyph image. Hidden without the gun, faded when holstered, full when equipped.
public class GunHUD : MonoBehaviour
{
    [SerializeField] private WeaponEquip weaponEquip;

    [Header("Icon")]
    [SerializeField] private CanvasGroup iconGroup;
    [SerializeField, Range(0f, 1f)] private float holsteredAlpha = 0.3f;

    [Header("Equip Glyph")]
    [SerializeField] private CanvasGroup glyphGroup;

    [SerializeField] private float fadeSpeed = 8f;

    private void Start()
    {
        iconGroup.alpha = 0f;
        glyphGroup.alpha = 0f;
    }

    private void Update()
    {
        bool holding = ThrowableHolder.Instance != null && ThrowableHolder.Instance.IsHolding;
        bool show = PlayerInventory.Instance.HasGun && !MenuState.AnyOpen && !holding && !HUDState.Hidden;

        float iconTarget = !show ? 0f : weaponEquip.IsEquipped ? 1f : holsteredAlpha;
        float glyphTarget = show ? 1f : 0f;

        float step = fadeSpeed * Time.unscaledDeltaTime;   // still fades while paused
        iconGroup.alpha = Mathf.MoveTowards(iconGroup.alpha, iconTarget, step);
        glyphGroup.alpha = Mathf.MoveTowards(glyphGroup.alpha, glyphTarget, step);
    }
}