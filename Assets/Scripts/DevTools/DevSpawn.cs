using System.Collections.Generic;
using UnityEngine;

// Shared dev spawn state: how many per press, and everything the dev tools spawned.
// Static, never saved, reset each play. Board buttons and a future menu both use this.
public static class DevSpawn
{
    public static int Count { get; private set; } = 1;
    public static readonly List<GameObject> Spawned = new List<GameObject>();
    public static event System.Action Changed;

    public static void SetCount(int count)
    {
        Count = Mathf.Max(1, count);
        Changed?.Invoke();
    }

    public static void Track(GameObject enemy)
    {
        Spawned.RemoveAll(e => e == null);
        Spawned.Add(enemy);
    }

    public static EnemyTestRoom ActiveRoom { get; private set; }

    // Switching rooms clears whatever the dev tools spawned
    public static void SetRoom(EnemyTestRoom room)
    {
        if (room == ActiveRoom) return;
        ClearSpawned();
        ActiveRoom = room;
        Changed?.Invoke();
    }

    public static void ClearSpawned()
    {
        foreach (GameObject e in Spawned)
            if (e != null) Object.Destroy(e);
        Spawned.Clear();
        if (GibPool.Instance != null) GibPool.Instance.ClearAll();
        if (DecalPool.Instance != null) DecalPool.Instance.ClearAll();
        Leftover.ClearAll();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAll()
    {
        Count = 1;
        Spawned.Clear();
        Changed = null;
        ActiveRoom = null;
    }

    public static int AliveCount()
    {
        int alive = 0;
        foreach (GameObject e in Spawned)
        {
            if (e == null) continue;
            EnemyHealth h = e.GetComponent<EnemyHealth>();
            if (h == null || !h.IsDead) alive++;
        }
        return alive;
    }
}
