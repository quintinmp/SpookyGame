using UnityEngine;
using UnityEngine.UI;

// Default reticle normally, shotgun reticle while the shotgun is up. Both hidden in menus.
public class ReticleSwitch : MonoBehaviour
{
    [SerializeField] private WeaponEquip weaponEquip;
    [SerializeField] private GunShoot shotgun;
    [SerializeField] private Image defaultReticle;
    [SerializeField] private Image shotgunReticle;

    private void LateUpdate()
    {
        bool menu = MenuState.AnyOpen;
        bool shotgunOut = weaponEquip.IsEquipped && weaponEquip.Current == shotgun;

        defaultReticle.enabled = !menu && !shotgunOut;
        shotgunReticle.enabled = !menu && shotgunOut;
    }
}