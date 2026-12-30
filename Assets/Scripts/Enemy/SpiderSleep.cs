using UnityEngine;

// Same idea as EnemySleep, for spiders.
// Alive: brain, movement and legs all stop while the player is far away. Dead: legs stop once they've finished curling.
[RequireComponent(typeof(SpiderBrain))]
public class SpiderSleep : MonoBehaviour
{
    [Tooltip("Falls asleep past this distance. Never goes below its sight range")]
    [SerializeField] private float sleepDistance = 30f;

    [Header("Shown for testing, don't edit")]
    [SerializeField] private string status;

    private const float CheckEvery = 0.5f;
    private const float WakeMargin = 3f;    // wakes this much closer than it falls asleep, so it can't flicker

    private SpiderBrain brain;
    private SpiderMovement movement;
    private SpiderLegs legs;
    private EnemyHealth health;
    private SkinnedMeshRenderer[] meshes;
    private Transform player;
    private float nextCheck;

    private void Start()
    {
        brain = GetComponent<SpiderBrain>();
        movement = GetComponent<SpiderMovement>();
        legs = GetComponent<SpiderLegs>();
        health = GetComponent<EnemyHealth>();
        meshes = GetComponentsInChildren<SkinnedMeshRenderer>(true);

        nextCheck = Time.time + Random.value * CheckEvery;   // so they don't all check on the same frame
    }

    private void Update()
    {
        if (Time.time < nextCheck) return;
        nextCheck = Time.time + CheckEvery;

        if (health != null && health.IsDead) CheckBody();
        else CheckDistance();
    }

    private void CheckDistance()
    {
        if (player == null && BootstrapLoader.Instance != null) player = BootstrapLoader.Instance.Player;
        if (player == null)
        {
            ShowStatus("Awake: can't find the player");
            return;
        }

        float sleepAt = Mathf.Max(sleepDistance, brain.SightRange + WakeMargin);
        float distance = Vector3.Distance(transform.position, player.position);
        bool onScreen = IsOnScreen();

        if (brain.IsAsleep)
        {
            if (distance < sleepAt - WakeMargin || onScreen) brain.SetAsleep(false);
        }
        else if (distance > sleepAt && brain.CanSleep && !onScreen)
        {
            brain.SetAsleep(true);
        }

#if UNITY_EDITOR
        string reason = brain.IsAsleep ? "Asleep"
            : distance <= sleepAt ? "Awake: player is close"
            : onScreen ? "Awake: on screen (Scene view and shadows count too)"
            : "Awake: busy";
        ShowStatus($"{reason}. Player {distance:F0} m, sleeps past {sleepAt:F0} m");
#endif
    }

    private bool IsOnScreen()
    {
        foreach (SkinnedMeshRenderer mesh in meshes)
            if (mesh != null && mesh.isVisible) return true;
        return false;
    }

    private void CheckBody()
    {
        if (!legs.enabled) return;
        if (movement.IsFalling || !legs.IsSettled)
        {
            ShowStatus("Dead: still falling or curling up");
            return;
        }

        legs.enabled = false;    // keeps the last pose
        ShowStatus("Dead: settled, legs off");
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR")]
    private void ShowStatus(string text) => status = text;
}