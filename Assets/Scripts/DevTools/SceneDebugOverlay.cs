using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class SceneDebugOverlay : MonoBehaviour
{
    [SerializeField] private string[] excludeScenes = { "Bootstrap", "MainMenu" };
    [SerializeField] private PlayerInput playerInput;

    private bool isOpen = false;
    private Vector2 scrollPos;
    private readonly string[] slotInfo = new string[SaveSystem.SlotCount];

    void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.backquoteKey.wasPressedThisFrame)
            SetOpen(!isOpen);

        // Dev slow-mo
        if (Keyboard.current.tKey.wasPressedThisFrame)
            Time.timeScale = Time.timeScale == 1f ? 0.1f : 1f;
    }

    void OnGUI()
    {
        if (!isOpen) return;

        BootstrapLoader loader = BootstrapLoader.Instance;
        bool busy = loader == null || loader.IsLoading;

        GUILayout.BeginArea(new Rect(20, 20, 320, 700), GUI.skin.box);

        // ---- Scenes ----
        GUILayout.Label("[ SCENES ]");
        string current = loader != null ? loader.CurrentRoom : "—";
        GUILayout.Label($"Current: {current}");
        if (busy) GUILayout.Label("Loading...");

        scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.Height(250));
        foreach (string sceneName in GetRoomScenes())
        {
            bool isCurrent = sceneName == current;
            GUI.enabled = !isCurrent && !busy;
            if (GUILayout.Button(isCurrent ? $"► {sceneName}" : sceneName, GUILayout.Height(28)))
            {
                loader.GoToScene(sceneName);
                SetOpen(false);
            }
            GUI.enabled = true;
        }
        GUILayout.EndScrollView();

        // ---- Saves ----
        GUILayout.Space(10);
        GUILayout.Label($"[ SAVES ]  active slot: {SaveSystem.ActiveSlot}" +
                        (SaveSystem.SessionHasSave ? "" : "  (no save this session)"));

        for (int slot = 1; slot <= SaveSystem.SlotCount; slot++)
        {
            GUILayout.Label($"Slot {slot}: {slotInfo[slot - 1]}");
            GUILayout.BeginHorizontal();

            GUI.enabled = !busy;
            if (GUILayout.Button("Save")) { SaveSystem.Save(slot, null); RefreshSlots(); }

            GUI.enabled = !busy && SaveSystem.HasSave(slot);
            if (GUILayout.Button("Load")) { SetOpen(false); SaveSystem.Load(slot); }
            if (GUILayout.Button("Delete")) { SaveSystem.Delete(slot); RefreshSlots(); }

            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(10);
        if (GUILayout.Button("Close [ ` ]")) SetOpen(false);
        GUILayout.EndArea();
    }

    void RefreshSlots()
    {
        for (int slot = 1; slot <= SaveSystem.SlotCount; slot++)
        {
            SaveData d = SaveSystem.Read(slot);
            slotInfo[slot - 1] = d == null
                ? "empty"
                : $"{d.sceneName}  {FormatTime(d.playTime)}  {d.savedAt}";
        }
    }

    static string FormatTime(float seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
    }

    string[] GetRoomScenes()
    {
        int count = SceneManager.sceneCountInBuildSettings;
        var result = new System.Collections.Generic.List<string>();
        for (int i = 0; i < count; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            if (System.Array.IndexOf(excludeScenes, name) >= 0) continue;
            result.Add(name);
        }
        return result.ToArray();
    }

    void SetOpen(bool open)
    {
        isOpen = open;
        if (open) RefreshSlots();
        Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = open;
        if (playerInput != null) playerInput.enabled = !open;
    }
}