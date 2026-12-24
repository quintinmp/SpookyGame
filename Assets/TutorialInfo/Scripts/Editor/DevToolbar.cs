using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Toolbars;
using UnityEngine;
using UnityEngine.SceneManagement;

// Main toolbar element (Unity 6.3+): "Dev: On/Off" dropdown holding all dev start settings.
// Goes in an Editor folder.
[InitializeOnLoad]
public static class DevToolbar
{
    public const string ElementPath = "Dev/Dev Mode";

    static DevToolbar()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MainToolbarElement(ElementPath, defaultDockPosition = MainToolbarDockPosition.Middle)]
    public static MainToolbarElement Create()
    {
        var content = new MainToolbarContent(DevSettings.Enabled ? "Dev: On" : "Dev: Off", "Dev start settings");
        return new MainToolbarDropdown(content, rect => PopupWindow.Show(rect, new DevToolbarPopup()));
    }

    // Right before Play: if the picked spawn no longer exists in the open scene, drop back to the scene default.
    static void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change != PlayModeStateChange.ExitingEditMode) return;

        Scene active = EditorSceneManager.GetActiveScene();
        string picked = DevSettings.GetSpawn(active.name);
        if (string.IsNullOrEmpty(picked)) return;

        if (!SpawnIDs(active).Contains(picked))
        {
            Debug.LogWarning($"[DevToolbar] Spawn '{picked}' not found in '{active.name}', using scene default.");
            DevSettings.SetSpawn(active.name, "");
        }
    }

    public static List<string> SpawnIDs(Scene scene)
    {
        var ids = new List<string>();
        foreach (SpawnPoint spawn in Object.FindObjectsByType<SpawnPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (spawn.gameObject.scene == scene && !ids.Contains(spawn.SpawnID))
                ids.Add(spawn.SpawnID);
        ids.Sort();
        return ids;
    }

    public static string SceneDefault(Scene scene)
    {
        foreach (SceneIntro intro in Object.FindObjectsByType<SceneIntro>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (intro.gameObject.scene == scene) return intro.SpawnID;
        return "Default";
    }
}

class DevToolbarPopup : PopupWindowContent
{
    Scene scene;
    List<string> ids;
    string defaultID;

    public override Vector2 GetWindowSize() => new Vector2(260, 250);

    public override void OnOpen()
    {
        scene = EditorSceneManager.GetActiveScene();
        ids = DevToolbar.SpawnIDs(scene);
        defaultID = DevToolbar.SceneDefault(scene);
    }

    public override void OnGUI(Rect rect)
    {
        EditorGUIUtility.labelWidth = 120;

        EditorGUI.BeginChangeCheck();
        bool on = EditorGUILayout.ToggleLeft("Dev Mode", DevSettings.Enabled, EditorStyles.boldLabel);
        if (EditorGUI.EndChangeCheck())
        {
            DevSettings.Enabled = on;
            MainToolbar.Refresh(DevToolbar.ElementPath);
        }

        EditorGUILayout.Space(4);

        using (new EditorGUI.DisabledScope(!on))
        {
            DevSettings.GiveFlashlight = EditorGUILayout.Toggle("Flashlight", DevSettings.GiveFlashlight);
            DevSettings.GiveGun = EditorGUILayout.Toggle("Pistol", DevSettings.GiveGun);
            using (new EditorGUI.DisabledScope(!DevSettings.GiveGun))
                DevSettings.LoadedRounds = Mathf.Max(0, EditorGUILayout.IntField("Loaded Rounds", DevSettings.LoadedRounds));
            DevSettings.ReserveAmmo = Mathf.Max(0, EditorGUILayout.IntField("Pistol Reserve", DevSettings.ReserveAmmo));

            EditorGUILayout.Space(4);

            DevSettings.GiveShotgun = EditorGUILayout.Toggle("Shotgun", DevSettings.GiveShotgun);
            using (new EditorGUI.DisabledScope(!DevSettings.GiveShotgun))
                DevSettings.LoadedShells = Mathf.Max(0, EditorGUILayout.IntField("Loaded Shells", DevSettings.LoadedShells));
            DevSettings.ReserveShells = Mathf.Max(0, EditorGUILayout.IntField("Shell Reserve", DevSettings.ReserveShells));

            EditorGUILayout.Space(4);

            DevSettings.Heals = Mathf.Max(0, EditorGUILayout.IntField("Heals", DevSettings.Heals));
            DevSettings.ElevatorPowered = EditorGUILayout.Toggle("Elevator Powered", DevSettings.ElevatorPowered);

            SpawnField();
        }
    }

    void SpawnField()
    {
        if (ids.Count == 0)
        {
            EditorGUILayout.LabelField("Spawn", "No SpawnPoints in scene");
            return;
        }

        string picked = DevSettings.GetSpawn(scene.name);
        if (string.IsNullOrEmpty(picked) || !ids.Contains(picked)) picked = defaultID;

        int index = ids.IndexOf(picked);
        int newIndex = EditorGUILayout.Popup("Spawn", index, ids.ToArray());
        if (newIndex != index && newIndex >= 0)
            DevSettings.SetSpawn(scene.name, ids[newIndex]);
    }
}