using System.Collections;
using UnityEngine;

// Dev board button: fades out, moves the player to a SpawnPoint in this scene, fades back in.
// Must sit on the same object as the button's collider.
public class DevTeleportButton : MonoBehaviour, IInteractable
{
    [SerializeField] private string spawnID = "Default";
    [SerializeField] private string prompt = "Travel";
    [SerializeField] private float fadeDuration = 0.25f;
    [SerializeField] private AudioClip pressSound;

    private bool _busy;

    public string InteractPrompt => prompt;
    public bool ShowButton => !_busy;

    public void Interact()
    {
        if (_busy) return;

        SpawnPoint spawn = Find();
        if (spawn == null)
        {
            Debug.LogWarning($"[DevTeleport] No SpawnPoint '{spawnID}' in {gameObject.scene.name}", this);
            return;
        }

        if (pressSound != null) AudioSource.PlayClipAtPoint(pressSound, transform.position);
        StartCoroutine(Travel(spawn.transform));
    }

    // Only looks in this button's scene, so other loaded scenes' spawns don't clash
    private SpawnPoint Find()
    {
        foreach (SpawnPoint s in FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
            if (s.SpawnID == spawnID && s.gameObject.scene == gameObject.scene) return s;
        return null;
    }

    private IEnumerator Travel(Transform spawn)
    {
        _busy = true;
        BootstrapLoader.Instance.SetPlayerInputActive(false);
        yield return ScreenFade.Instance.FadeOut(fadeDuration);

        Transform player = BootstrapLoader.Instance.Player;
        CharacterController cc = player.GetComponent<CharacterController>();

        // A CharacterController snaps back to its old spot if moved while enabled
        cc.enabled = false;
        player.SetPositionAndRotation(spawn.position, Quaternion.Euler(0f, spawn.eulerAngles.y, 0f));
        cc.enabled = true;

        yield return ScreenFade.Instance.FadeIn(fadeDuration);
        BootstrapLoader.Instance.SetPlayerInputActive(true);
        _busy = false;
    }
}