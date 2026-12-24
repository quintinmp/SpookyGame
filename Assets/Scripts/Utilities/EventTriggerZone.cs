using UnityEngine;

// Tells a ScriptedEvent the player stepped in. Several zones can point at the same event.
[RequireComponent(typeof(Collider))]
public class EventTriggerZone : MonoBehaviour
{
    [SerializeField] private ScriptedEvent scriptedEvent;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (scriptedEvent == null) return;

        Transform player = BootstrapLoader.Instance != null ? BootstrapLoader.Instance.Player : null;
        if (player == null) return;
        if (other.transform != player && !other.transform.IsChildOf(player)) return;

        scriptedEvent.TryFire();
    }
}