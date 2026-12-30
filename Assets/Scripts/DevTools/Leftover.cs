using System.Collections.Generic;
using UnityEngine;

// Marks a spawned mess object (decal, gib, flying part, dropped item) so dev Clear can remove it.
// Put it on the root of each leftover prefab.
public class Leftover : MonoBehaviour
{
    private static readonly HashSet<Leftover> _all = new HashSet<Leftover>();

    public static int Count => _all.Count;

    private void OnEnable() => _all.Add(this);
    private void OnDisable() => _all.Remove(this);

    public static void ClearAll()
    {
        foreach (Leftover l in new List<Leftover>(_all))
            if (l != null) Destroy(l.gameObject);
        _all.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAll() => _all.Clear();
}