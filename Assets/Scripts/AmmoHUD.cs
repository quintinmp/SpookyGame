using TMPro;
using UnityEngine;

public class AmmoHUD : MonoBehaviour
{
    [SerializeField] private GunShoot gunShoot;
    [SerializeField] private WeaponEquip weaponEquip;
    [SerializeField] private TextMeshProUGUI magText;
    [SerializeField] private TextMeshProUGUI reserveText;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private float fadeSpeed = 8f;
    [SerializeField] private Color jammedColor = new Color(0.8f, 0.1f, 0.1f);

    private int _lastMag = -1;
    private int _lastReserve = -1;
    private Color _normalColor;
    private bool _lastJammed;

    private void Start()
    {
        canvasGroup.alpha = 0f;
        _normalColor = magText.color;
    }

    private void Update()
    {
        float target = weaponEquip.IsEquipped ? 1f : 0f;
        canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, target, fadeSpeed * Time.deltaTime);

        int mag = gunShoot.RoundsInMag;
        int reserve = PlayerInventory.Instance.PistolAmmo;

        if (mag != _lastMag) { magText.text = mag.ToString(); _lastMag = mag; }
        if (reserve != _lastReserve) { reserveText.text = reserve.ToString(); _lastReserve = reserve; }

        bool jammed = gunShoot.IsJammed;
        if (jammed != _lastJammed)
        {
            magText.color = jammed ? jammedColor : _normalColor;
            _lastJammed = jammed;
        }
    }
}