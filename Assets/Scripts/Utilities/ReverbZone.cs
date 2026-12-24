using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

// Switches the mixer to a snapshot while the player is inside.
// Zones share a list, so overlapping or touching zones work in any order.
[RequireComponent(typeof(Collider))]
public class ReverbZone : MonoBehaviour
{
    [SerializeField] private AudioMixerSnapshot insideSnapshot;
    [SerializeField] private AudioMixerSnapshot outsideSnapshot;
    [SerializeField] private float transitionTime = 0.5f;

    // Zones the player is currently in, most recent last
    private static readonly List<ReverbZone> active = new List<ReverbZone>();

    private int insideCount;   // player colliders inside this zone

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ClearOnPlay() => active.Clear();

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;

        insideCount++;
        if (insideCount == 1)
        {
            active.Remove(this);
            active.Add(this);
            Apply(outsideSnapshot);
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other) || insideCount == 0) return;

        insideCount--;
        if (insideCount == 0)
        {
            active.Remove(this);
            Apply(outsideSnapshot);
        }
    }

    void OnDisable()
    {
        // Scene unloading or zone turned off while the player is inside
        if (insideCount == 0) return;
        insideCount = 0;
        active.Remove(this);
        Apply(outsideSnapshot);
    }

    void Apply(AudioMixerSnapshot fallback)
    {
        AudioMixerSnapshot target = active.Count > 0 ? active[active.Count - 1].insideSnapshot : fallback;
        if (target != null) target.TransitionTo(transitionTime);
    }

    bool IsPlayer(Collider other)
    {
        Transform player = BootstrapLoader.Instance != null ? BootstrapLoader.Instance.Player : null;
        return player != null && (other.transform == player || other.transform.IsChildOf(player));
    }
}