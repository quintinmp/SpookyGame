#if UNITY_EDITOR
using UnityEditor;

// Dev start settings, stored in EditorPrefs.
// Edited from the Dev toolbar dropdown (DevToolbar), read by BootstrapLoader.
// Lives in a runtime folder (NOT an Editor folder) so BootstrapLoader can see it.
public static class DevSettings
{
    const string P = "DevStart_";

    public static bool Enabled
    {
        get => EditorPrefs.GetBool(P + "Enabled", true);
        set => SetBool(P + "Enabled", value);
    }

    public static bool GiveFlashlight
    {
        get => EditorPrefs.GetBool(P + "GiveFlashlight", true);
        set => SetBool(P + "GiveFlashlight", value);
    }

    public static bool GiveGun
    {
        get => EditorPrefs.GetBool(P + "GiveGun", true);
        set => SetBool(P + "GiveGun", value);
    }

    public static int LoadedRounds
    {
        get => EditorPrefs.GetInt(P + "LoadedRounds", 8);
        set => SetInt(P + "LoadedRounds", value);
    }

    public static int ReserveAmmo
    {
        get => EditorPrefs.GetInt(P + "ReserveAmmo", 30);
        set => SetInt(P + "ReserveAmmo", value);
    }

    public static bool ElevatorPowered
    {
        get => EditorPrefs.GetBool(P + "ElevatorPowered", true);
        set => SetBool(P + "ElevatorPowered", value);
    }

    public static bool GiveShotgun
    {
        get => EditorPrefs.GetBool(P + "GiveShotgun", true);
        set => SetBool(P + "GiveShotgun", value);
    }

    public static int LoadedShells
    {
        get => EditorPrefs.GetInt(P + "LoadedShells", 6);
        set => SetInt(P + "LoadedShells", value);
    }

    public static int ReserveShells
    {
        get => EditorPrefs.GetInt(P + "ReserveShells", 12);
        set => SetInt(P + "ReserveShells", value);
    }

    public static int Heals
    {
        get => EditorPrefs.GetInt(P + "Heals", 2);
        set => SetInt(P + "Heals", value);
    }

    // Picked spawn, remembered per scene. Empty = scene's SceneIntro default.
    public static string GetSpawn(string scene) => EditorPrefs.GetString(P + "Spawn_" + scene, "");

    public static void SetSpawn(string scene, string spawnID)
    {
        string key = P + "Spawn_" + scene;
        if (string.IsNullOrEmpty(spawnID)) EditorPrefs.DeleteKey(key);
        else EditorPrefs.SetString(key, spawnID);
    }

    // Only write when the value changes (the popup's OnGUI runs every repaint).
    static void SetBool(string key, bool value)
    {
        if (EditorPrefs.GetBool(key, !value) != value) EditorPrefs.SetBool(key, value);
    }

    static void SetInt(string key, int value)
    {
        if (!EditorPrefs.HasKey(key) || EditorPrefs.GetInt(key) != value) EditorPrefs.SetInt(key, value);
    }
}
#endif