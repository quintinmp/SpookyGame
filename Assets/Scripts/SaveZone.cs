using UnityEngine;

// Temporary: saves to the active slot on entry. Becomes a prompt + save item later.
// The zone itself is the load spot: its position (snapped to floor) and blue Z arrow facing.
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(SpawnPoint))]
public class SaveZone : MonoBehaviour
{
    private SpawnPoint spawn;

    void Awake() => spawn = GetComponent<SpawnPoint>();

    void OnTriggerEnter(Collider other)
    {
        BootstrapLoader loader = BootstrapLoader.Instance;
        if (loader == null || loader.IsLoading) return;   // also skips arriving here from a load

        Transform player = loader.Player;
        if (other.transform != player && !other.transform.IsChildOf(player)) return;

        PlayerHealth health = player.GetComponent<PlayerHealth>();
        if (health != null && health.IsDead) return;

        SaveSystem.Save(SaveSystem.ActiveSlot, spawn.SpawnID);
    }
}