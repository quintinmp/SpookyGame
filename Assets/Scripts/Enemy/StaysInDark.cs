using UnityEngine;
using UnityEngine.AI;

// Goes next to MonsterChase on an enemy that won't walk into lit areas.
// Only room lights count, not the player's flashlight or lights on enemies.
public class StaysInDark : MonoBehaviour
{
    [Tooltip("Same 0 to 1 scale as the player's Light level. Brighter than this and it won't go there")]
    [Range(0f, 1f)]
    [SerializeField] private float maxLight = 0.3f;
    [Tooltip("How far ahead on its path it checks, in meters")]
    [SerializeField] private float lookAhead = 1f;
    [Tooltip("Seconds between checks")]
    [SerializeField] private float checkInterval = 0.1f;

    [Header("Backing off")]
    [Tooltip("How far away it looks for a dark spot")]
    [SerializeField] private float searchRadius = 12f;
    [Tooltip("Seconds it stares from the edge of the light before giving up")]
    [SerializeField] private float giveUpTime = 8f;
    [Tooltip("Seconds it stays in its dark spot after backing off")]
    [SerializeField] private float hideTime = 4f;

    private const int SpotTries = 20;

    private float _nextCheck;
    private NavMeshPath _path;

    public float GiveUpTime => giveUpTime;
    public float HideTime => hideTime;

    public bool HereLit { get; private set; }     // where it's standing
    public bool AheadLit { get; private set; }    // the next bit of its path
    public bool PlayerLit { get; private set; }   // where the player is standing

    private void Awake() => _path = new NavMeshPath();

    public void Check(NavMeshAgent agent, Transform player)
    {
        if (Time.time < _nextCheck) return;
        _nextCheck = Time.time + checkInterval;

        HereLit = IsLit(transform.position);
        PlayerLit = player != null && IsLit(player.position);

        if (agent.pathPending) return;

        // Already standing in light means it's free to walk out of it
        AheadLit = false;
        if (!HereLit && agent.hasPath)
        {
            agent.SamplePathPosition(NavMesh.AllAreas, lookAhead, out NavMeshHit hit);
            AheadLit = IsLit(hit.position);
        }
    }

    // Call after picking a new destination, so the old path's result isn't used for it
    public void PathChanged() => AheadLit = false;

    // Takes a position on the floor and checks about a meter above it
    public bool IsLit(Vector3 floorPosition)
    {
        return PlayerLightLevel.Instance != null
            && PlayerLightLevel.Instance.RoomLightAt(floorPosition + Vector3.up, transform) > maxLight;
    }

    // Prefers spots the player can't see, then ones that are close to it and far from the player
    public bool FindDarkSpot(NavMeshAgent agent, Transform player, LayerMask sightMask, out Vector3 spot)
    {
        spot = transform.position;
        float bestScore = -Mathf.Infinity;

        for (int i = 0; i < SpotTries; i++)
        {
            Vector2 offset = Random.insideUnitCircle * searchRadius;
            Vector3 point = transform.position + new Vector3(offset.x, 0f, offset.y);

            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
            if (IsLit(hit.position)) continue;
            if (!agent.CalculatePath(hit.position, _path) || _path.status != NavMeshPathStatus.PathComplete) continue;

            float score = -PathLength(_path);
            if (player != null)
            {
                score += Vector3.Distance(player.position, hit.position);
                if (IsHidden(player, hit.position, sightMask)) score += searchRadius * 2f;
            }

            if (score > bestScore)
            {
                bestScore = score;
                spot = hit.position;
            }
        }

        return bestScore > -Mathf.Infinity;
    }

    private bool IsHidden(Transform player, Vector3 position, LayerMask sightMask)
    {
        return Physics.Linecast(player.position + Vector3.up * 1.5f, position + Vector3.up,
                out RaycastHit hit, sightMask, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(player)
            && !hit.transform.IsChildOf(transform);
    }

    private static float PathLength(NavMeshPath path)
    {
        Vector3[] corners = path.corners;
        float length = 0f;
        for (int i = 1; i < corners.Length; i++)
            length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }
}