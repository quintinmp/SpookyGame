using System;
using System.Collections.Generic;
using UnityEngine;

// Plain progress data. Step 4 writes this to disk.
[Serializable]
public class GameState
{
    public bool elevatorPowered;
    public List<string> unlockedFloors = new List<string>();

    // World record. Key = "<PersistentID>.<field>", e.g. "a91f...c2.door.locked"
    public Dictionary<string, bool> flags = new Dictionary<string, bool>();
    public Dictionary<string, int> ints = new Dictionary<string, int>();
    public Dictionary<string, Pose> poses = new Dictionary<string, Pose>();
    public float playTime;   // seconds of real time played
}