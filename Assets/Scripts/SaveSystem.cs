using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class SaveSystem
{
    public const int SlotCount = 3;

    public static int ActiveSlot { get; private set; } = 1;
    public static bool SessionHasSave { get; private set; }   // saved to or loaded this session
    private static int pendingLoadSlot;
    public static void ResetSession() => SessionHasSave = false;// 0 = none

    // Lets things like corpses update their data right before a save is written
    public static event Action BeforeSave;

    // Statics survive play mode when domain reload is off, so reset them on every play
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        ActiveSlot = 1;
        SessionHasSave = false;
        pendingLoadSlot = 0;
        BeforeSave = null;
    }

    static string PathFor(int slot) =>
        Path.Combine(Application.persistentDataPath, $"save_slot{slot}.json");

    public static bool HasSave(int slot) => File.Exists(PathFor(slot));

    // ---------- Save ----------

    public static void Save(int slot, string spawnID)
    {
        BeforeSave?.Invoke();

        SaveData data = Capture(spawnID);
        string json = JsonUtility.ToJson(data, true);

        if (!WriteSafely(PathFor(slot), json)) return;

        ActiveSlot = slot;
        SessionHasSave = true;
        Debug.Log($"[Save] Slot {slot} saved: {data.sceneName} / {data.spawnID} at {data.savedAt}");
    }

    static bool WriteSafely(string path, string json)
    {
        // Write to a temp file first so a crash mid-write can't destroy the existing save
        string tmp = path + ".tmp";
        try
        {
            File.WriteAllText(tmp, json);
            if (File.Exists(path))
            {
                try { File.Replace(tmp, path, null); }
                catch { File.Delete(path); File.Move(tmp, path); }
            }
            else File.Move(tmp, path);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[Save] Failed to write {path}: {e.Message}");
            return false;
        }
    }

    static SaveData Capture(string spawnID)
    {
        GameState s = GameStateManager.Instance.State;

        var d = new SaveData
        {
            sceneName = BootstrapLoader.Instance.CurrentRoom,
            spawnID = spawnID ?? "",
            playTime = s.playTime,
            savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            elevatorPowered = s.elevatorPowered,
            unlockedFloors = new List<string>(s.unlockedFloors),
        };

        foreach (var kv in s.flags) d.flags.Add(new BoolEntry { key = kv.Key, value = kv.Value });
        foreach (var kv in s.ints) d.ints.Add(new IntEntry { key = kv.Key, value = kv.Value });
        foreach (var kv in s.poses)
            d.poses.Add(new PoseEntry { key = kv.Key, position = kv.Value.position, rotation = kv.Value.rotation });

        PlayerInventory inv = PlayerInventory.Instance;
        d.hasGun = inv.HasGun;
        d.hasFlashlight = inv.HasFlashlight;
        d.pistolAmmo = inv.PistolAmmo;
        d.roundsInMag = inv.LoadedRounds;
        d.hasShotgun = inv.HasShotgun;
        d.shellAmmo = inv.ShellAmmo;
        d.shotgunRounds = inv.LoadedShotgunRounds;
        d.keys = new List<string>(inv.Keys);
        d.heals = inv.Heals;
        d.tokens = inv.Tokens;
        GunShoot pistol = GunShoot.Suppressible;
        d.suppressorShots = pistol != null ? pistol.SuppressorShotsLeft : 0;

        d.health = GetPlayerHealth().CurrentHealth;
        return d;
    }
    // ---------- In Game Save ----------
    public static string DescribeSlot(int slot)
    {
        SaveData d = Read(slot);
        return d == null
            ? $"Slot {slot}  -  Empty"
            : $"Slot {slot}  -  {d.sceneName}   {FormatTime(d.playTime)}   {d.savedAt}";
    }

    public static string FormatTime(float seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
    }

    // ---------- Load ----------

    public static SaveData Read(int slot)
    {
        if (!HasSave(slot)) return null;
        try { return JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFor(slot))); }
        catch (Exception e)
        {
            Debug.LogError($"[Save] Failed to read slot {slot}: {e.Message}");
            return null;
        }
    }

    // Reloads the whole game into this slot's save
    public static void Load(int slot)
    {
        if (!HasSave(slot)) { Debug.LogWarning($"[Save] Slot {slot} is empty"); return; }
        pendingLoadSlot = slot;
        ActiveSlot = slot;
        SessionHasSave = true;
        BootstrapLoader.Instance.ReloadAll();
    }

    // Death: back to the last save if this session has one, otherwise restart how this run started
    public static void RestartAfterDeath()
    {
        if (SessionHasSave && HasSave(ActiveSlot)) pendingLoadSlot = ActiveSlot;
        BootstrapLoader.Instance.ReloadAll();
    }

    // Called by BootstrapLoader on boot. Returns null if nothing is waiting to load.
    public static SaveData TakePendingLoad()
    {
        if (pendingLoadSlot == 0) return null;
        SaveData data = Read(pendingLoadSlot);
        pendingLoadSlot = 0;
        return data;
    }

    public static void Apply(SaveData d)
    {
        var s = new GameState
        {
            elevatorPowered = d.elevatorPowered,
            playTime = d.playTime,
            unlockedFloors = new List<string>(d.unlockedFloors),
        };
        foreach (var e in d.flags) s.flags[e.key] = e.value;
        foreach (var e in d.ints) s.ints[e.key] = e.value;
        foreach (var e in d.poses) s.poses[e.key] = new Pose(e.position, e.rotation);
        GameStateManager.Instance.LoadState(s);

        PlayerInventory.Instance.RestoreState(d.hasGun, d.hasFlashlight, d.pistolAmmo, d.roundsInMag, d.keys,
                                              d.hasShotgun, d.shellAmmo, d.shotgunRounds, d.heals, d.tokens);
        if (GunShoot.Suppressible != null)
            GunShoot.Suppressible.RestoreSuppressor(d.suppressorShots);
        else if (d.suppressorShots > 0)
            Debug.LogWarning("[Save] Pistol wasn't ready, suppressor not restored");
        GetPlayerHealth().SetHealth(d.health);
    }

    // Slot with the newest save file, or 0 if there are no saves
    public static int MostRecentSlot()
    {
        int best = 0;
        DateTime bestTime = DateTime.MinValue;

        for (int slot = 1; slot <= SlotCount; slot++)
        {
            if (!HasSave(slot)) continue;
            DateTime written = File.GetLastWriteTime(PathFor(slot));
            if (written > bestTime)
            {
                bestTime = written;
                best = slot;
            }
        }
        return best;
    }

    // ---------- Delete ----------

    public static void Delete(int slot)
    {
        if (!HasSave(slot)) return;
        File.Delete(PathFor(slot));
        if (slot == ActiveSlot) SessionHasSave = false;
        Debug.Log($"[Save] Slot {slot} deleted");
    }

    static PlayerHealth GetPlayerHealth() =>
        BootstrapLoader.Instance.Player.GetComponent<PlayerHealth>();
}