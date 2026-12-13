using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory Instance { get; private set; }

    [SerializeField] private bool hasGun;
    [SerializeField] private bool hasFlashlight;
    [SerializeField] private int pistolAmmo;
    [SerializeField] private GunShoot gunShoot;


    [Header("Keys")]
    [SerializeField] private List<string> startingKeys = new List<string>(); // for testing
    private readonly HashSet<string> keys = new HashSet<string>();

    public event System.Action KeysChanged;

    public bool HasGun => hasGun;
    public bool HasFlashlight => hasFlashlight;
    public int PistolAmmo => pistolAmmo;
    public int LoadedRounds => gunShoot != null ? gunShoot.RoundsInMag : 0;
    public IEnumerable<string> Keys => keys;

    void Awake()
    {
        Instance = this;
        foreach (string k in startingKeys) keys.Add(k);
    }
    public void AddPistolAmmo(int amount) => pistolAmmo += amount;

    // Removes up to 'requested' rounds, returns how many were actually taken
    public int TakePistolAmmo(int requested)
    {
        int taken = Mathf.Min(requested, pistolAmmo);
        pistolAmmo -= taken;
        return taken;
    }

    public void GiveGun(int loadedRounds = 0)
    {
        hasGun = true;
        if (gunShoot != null) gunShoot.LoadRounds(loadedRounds);
    }

    public void AddKey(string keyId)
    {
        keys.Add(keyId);
        Debug.Log($"Picked up key: {keyId}");
        KeysChanged?.Invoke();
    }

    public void RemoveKey(string keyId)
    {
        if (keys.Remove(keyId)) KeysChanged?.Invoke();
    }
    public void GiveFlashlight() => hasFlashlight = true;
    public bool HasKey(string keyId) => keys.Contains(keyId);

    public void RestoreState(bool gun, bool flashlight, int ammo, int rounds, IEnumerable<string> savedKeys)
    {
        hasGun = gun;
        hasFlashlight = flashlight;
        pistolAmmo = ammo;
        if (gunShoot != null) gunShoot.LoadRounds(rounds);

        keys.Clear();
        foreach (string k in savedKeys) keys.Add(k);
        KeysChanged?.Invoke();
    }
}