using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class FlashlightToggle : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Light flashlight;
    [SerializeField] private FlashlightEquip flashlightEquip;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clickSound;

    [Header("Flicker")]
    [SerializeField] private float flickerDuration = 2f;
    [SerializeField] private Vector2 flickerInterval = new Vector2(0.05f, 0.15f);

    [SerializeField] private PlayerInput playerInput;

    private InputAction _toggleAction;
    private bool _isOn = false;
    private bool _wasOn;
    public Light Beam => flashlight;

    public bool Locked { get; private set; }

    public bool IsOn => _isOn;

    public static FlashlightToggle Instance { get; private set; }

    private void Start()
    {
        flashlight.enabled = false;
        flashlightEquip.Unequip();
        _toggleAction = playerInput.actions["ToggleFlashlight"];
    }

    void Awake()
    {
        Instance = this;
    }

    private void Update()
    {
        if (Locked) return;
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;

        if (inputActive && PlayerInventory.Instance.HasFlashlight && _toggleAction.WasPressedThisFrame())
            Toggle();
    }

    private void Toggle() => SetOn(!_isOn);

    private void SetOn(bool on)
    {
        if (on == _isOn) return;
        _isOn = on;
        flashlight.enabled = _isOn;

        if (_isOn) flashlightEquip.Equip();
        else flashlightEquip.Unequip();

        if (clickSound != null)
            audioSource.PlayOneShot(clickSound);
    }

    public void StartFlicker()
    {
        if (!flashlight.enabled) return;
        StartCoroutine(Flicker());
    }

    private IEnumerator Flicker()
    {
        float elapsed = 0f;
        bool originalState = flashlight.enabled;

        while (elapsed < flickerDuration)
        {
            flashlight.enabled = !flashlight.enabled;
            float wait = Random.Range(flickerInterval.x, flickerInterval.y);
            elapsed += wait;
            yield return new WaitForSeconds(wait);
        }

        flashlight.enabled = originalState;
    }
    // Puts the flashlight away and locks toggling. Remembers if it was on.
    public void ForceOff()
    {
        _wasOn = _isOn;
        Locked = true;
        StopAllCoroutines();   // a running flicker would turn it back on when it ends
        SetOn(false);
    }

    public void ReleaseForceOff()
    {
        Locked = false;
        if (_wasOn) SetOn(true);
    }
}