using UnityEngine;
using UnityEngine.InputSystem;

// Uses a carried heal: instant, to full. Blocked at full health or with none.
public class PlayerHeal : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private PlayerHealth playerHealth;

    [Header("Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip healClip;
    [SerializeField] private float healVolume = 1f;

    private InputAction _useAction;

    private void Start()
    {
        _useAction = playerInput.actions["UseHeal"];
    }

    private void Update()
    {
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;
        if (!inputActive || !_useAction.WasPressedThisFrame()) return;
        if (playerHealth.IsDead || playerHealth.IsFull) return;
        if (!PlayerInventory.Instance.TryUseHeal()) return;

        playerHealth.HealFull();
        if (healClip != null && audioSource != null)
            audioSource.PlayOneShot(healClip, healVolume);
    }
}