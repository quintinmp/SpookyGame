using System;
using System.Collections.Generic;
using UnityEngine;

public class GameStateManager : MonoBehaviour
{
    public static GameStateManager Instance { get; private set; }

    [Header("New Game")]
    [SerializeField] private bool elevatorPoweredAtStart = false;
    [SerializeField] private List<string> floorsUnlockedAtStart = new List<string>();

    [Header("Debug")]
    [SerializeField] private bool logChanges = true;

    public GameState State { get; private set; }
    public bool LogChanges => logChanges;

    public event Action<bool> ElevatorPowerChanged;
    public event Action<string, bool> FloorUnlockChanged;

    void Awake()
    {
        Instance = this;
        NewGame();
    }
    void Update()
    {
        // Count only real gameplay: not paused, not in the main menu, not mid-transition
        if (Time.timeScale <= 0f) return;
        BootstrapLoader loader = BootstrapLoader.Instance;
        if (loader != null && (loader.IsInMainMenu || loader.IsLoading)) return;

        State.playTime += Time.unscaledDeltaTime;
    }

    // Replaces all state with a loaded save
    public void LoadState(GameState state)
    {
        State = state;
        ElevatorPowerChanged?.Invoke(state.elevatorPowered);
    }

    public void NewGame()
    {
        State = new GameState { elevatorPowered = elevatorPoweredAtStart };
        State.unlockedFloors.AddRange(floorsUnlockedAtStart);
    }

    // ---- Elevator ----
    public bool ElevatorPowered => State.elevatorPowered;

    public void SetElevatorPowered(bool powered)
    {
        if (State.elevatorPowered == powered) return;
        State.elevatorPowered = powered;
        if (logChanges) Debug.Log($"[State] Elevator powered = {powered}");
        ElevatorPowerChanged?.Invoke(powered);
    }

    public bool IsFloorUnlocked(string scene) => State.unlockedFloors.Contains(scene);

    public void SetFloorUnlocked(string scene, bool unlocked)
    {
        if (IsFloorUnlocked(scene) == unlocked) return;
        if (unlocked) State.unlockedFloors.Add(scene);
        else State.unlockedFloors.Remove(scene);
        if (logChanges) Debug.Log($"[State] Floor '{scene}' unlocked = {unlocked}");
        FloorUnlockChanged?.Invoke(scene, unlocked);
    }

    // ---- World record (use through PersistentID, not directly) ----
    public bool GetBool(string key, bool fallback) =>
        State.flags.TryGetValue(key, out bool v) ? v : fallback;
    public void SetBool(string key, bool value) => State.flags[key] = value;

    public int GetInt(string key, int fallback) =>
        State.ints.TryGetValue(key, out int v) ? v : fallback;
    public void SetInt(string key, int value) => State.ints[key] = value;

    public bool TryGetPose(string key, out Pose pose) => State.poses.TryGetValue(key, out pose);
    public void SetPose(string key, Pose pose) => State.poses[key] = pose;
}