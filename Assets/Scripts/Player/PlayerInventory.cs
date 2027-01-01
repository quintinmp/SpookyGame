using System.Collections.Generic;
using UnityEngine;

public enum AmmoType { Pistol, Shells }

public class PlayerInventory : MonoBehaviour
{
    public static PlayerInventory Instance { get; private set; }

    [SerializeField] private bool hasGun;
    [SerializeField] private bool hasFlashlight;
    [SerializeField] private int pistolAmmo;
    [SerializeField] private int shellAmmo;
    [SerializeField] private GunShoot gunShoot;
    [SerializeField] private GunShoot shotgunShoot;
    [SerializeField] private bool hasShotgun;
    [SerializeField] private int heals;
    [SerializeField] private int tokens;

    [Header("Keys")]
    [SerializeField] private List<string> startingKeys = new List<string>(); // for testing
    private readonly HashSet<string> keys = new HashSet<string>();

    public event System.Action KeysChanged;

    public bool HasGun => hasGun;
    public bool HasFlashlight => hasFlashlight;
    public int PistolAmmo => pistolAmmo;
    public int ShellAmmo => shellAmmo;
    public int LoadedRounds => gunShoot != null ? gunShoot.RoundsInMag : 0;
    public IEnumerable<string> Keys => keys;
    public bool HasShotgun => hasShotgun;
    public bool HasWeapon(int slot) => slot == 0 ? hasGun : slot == 1 && hasShotgun;
    public int LoadedShotgunRounds => shotgunShoot != null ? shotgunShoot.RoundsInMag : 0;
    public int Heals => heals;
    public int Tokens => tokens;

    void Awake()
    {
        Instance = this;
        foreach (string k in startingKeys) keys.Add(k);
    }
    public void AddPistolAmmo(int amount) => pistolAmmo += amount;

    // Removes up to 'requested' rounds, returns how many were actually taken
    public int GetAmmo(AmmoType type) => type == AmmoType.Shells ? shellAmmo : pistolAmmo;

    public void AddAmmo(AmmoType type, int amount)
    {
        if (type == AmmoType.Shells) shellAmmo += amount;
        else pistolAmmo += amount;
    }

    public int TakeAmmo(AmmoType type, int requested)
    {
        int taken = Mathf.Min(requested, GetAmmo(type));
        if (type == AmmoType.Shells) shellAmmo -= taken;
        else pistolAmmo -= taken;
        return taken;
    }

    public void GiveGun(int loadedRounds = 0)
    {
        hasGun = true;
        if (gunShoot != null) gunShoot.LoadRounds(loadedRounds);
    }

    public void GiveShotgun(int loadedRounds = 0)
    {
        hasShotgun = true;
        if (shotgunShoot != null) shotgunShoot.LoadRounds(loadedRounds);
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
    public void AddHeals(int amount) => heals += amount;
    public bool TryUseHeal()
    {
        if (heals <= 0) return false;
        heals--;
        return true;
    }
    public void RestoreState(bool gun, bool flashlight, int ammo, int rounds, IEnumerable<string> savedKeys,
                             bool shotgun = false, int shells = 0, int shotgunRounds = 0, int healCount = 0, int tokenCount = 0)
    {
        hasGun = gun;
        hasFlashlight = flashlight;
        pistolAmmo = ammo;
        heals = healCount;
        tokens = tokenCount;
        if (gunShoot != null) gunShoot.LoadRounds(rounds);

        hasShotgun = shotgun;
        shellAmmo = shells;
        if (shotgunShoot != null) shotgunShoot.LoadRounds(shotgunRounds);

        keys.Clear();
        foreach (string k in savedKeys) keys.Add(k);
        KeysChanged?.Invoke();
    }

    public void AddTokens(int amount)
    {
        tokens += amount;
        Debug.Log($"[Inventory] +{amount} tokens ({tokens} total)");
    }
    public bool TrySpendTokens(int amount)
    {
        if (tokens < amount) return false;
        tokens -= amount;
        Debug.Log($"[Inventory] -{amount} tokens ({tokens} left)");
        return true;
    }
}