using System;
using System.Collections.Generic;
using UnityEngine;

// What goes in a save file. JsonUtility can't do dictionaries, so the world record is stored as lists.
[Serializable]
public class SaveData
{
    public int version = 1;

    [Header("Slot info")]
    public string sceneName;
    public string spawnID;        // empty = scene's default spawn
    public float playTime;        // seconds
    public string savedAt;        // local date/time

    [Header("Game state")]
    public bool elevatorPowered;
    public List<string> unlockedFloors = new List<string>();
    public List<BoolEntry> flags = new List<BoolEntry>();
    public List<IntEntry> ints = new List<IntEntry>();
    public List<PoseEntry> poses = new List<PoseEntry>();

    [Header("Player")]
    public bool hasGun;
    public bool hasShotgun;
    public int shellAmmo;
    public int shotgunRounds;
    public bool hasFlashlight;
    public int pistolAmmo;
    public int roundsInMag;
    public List<string> keys = new List<string>();
    public int health;
    public int heals;
    public int tokens;
    public int suppressorShots;   // 0 = none attached
}

[Serializable] public struct BoolEntry { public string key; public bool value; }
[Serializable] public struct IntEntry { public string key; public int value; }
[Serializable] public struct PoseEntry { public string key; public Vector3 position; public Quaternion rotation; }