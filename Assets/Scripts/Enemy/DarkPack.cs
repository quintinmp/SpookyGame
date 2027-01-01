using UnityEngine;
using UnityEngine.AI;

// Goes on an empty object, with the DarkEnemy objects as its children.
// Checks if the player is in the dark, and keeps the whole group in the dark near them.
public class DarkPack : MonoBehaviour
{
    [Header("Light")]
    [Tooltip("Same 0 to 1 scale as the player's Light level. Brighter than this counts as light, for the player and for them")]
    [Range(0f, 1f)]
    [SerializeField] private float maxLight = 0.3f;
    [Tooltip("Seconds in the dark before they come after the player. Reaching light always stops them right away")]
    [SerializeField] private float reactDelay = 0.3f;

    [Header("Staying near the player")]
    [Tooltip("They never get placed closer than this")]
    [SerializeField] private float minDistance = 8f;
    [Tooltip("Farther than this and they get moved closer, out of view")]
    [SerializeField] private float maxDistance = 16f;

    private const float LightCheckEvery = 0.1f;
    private const float PlaceCheckEvery = 0.25f;
    private const float FarMargin = 2f;         // so one right at maxDistance doesn't keep getting moved
    private const float MaxBlockedTime = 1f;    // stuck behind light this long while hunting = gets moved
    private const int SpotTries = 12;

    private DarkEnemy[] enemies;
    private Transform player;
    private PlayerHealth playerHealth;
    private Camera cam;
    private NavMeshPath path;
    private float nextLightCheck;
    private float nextPlaceCheck;
    private float darkSince = -1f;      // -1 = in light
    private int nextEnemy;

    public Transform Player => player;
    public PlayerHealth PlayerHealth => playerHealth;
    public bool PlayerInDark { get; private set; }

    private void Awake()
    {
        enemies = GetComponentsInChildren<DarkEnemy>(true);
        path = new NavMeshPath();
    }

    private void Start()
    {
        player = BootstrapLoader.Instance.Player;
        if (player != null) playerHealth = player.GetComponent<PlayerHealth>();
    }

    private void OnDisable()
    {
        PlayerInDark = false;
        darkSince = -1f;
    }

    private void Update()
    {
        if (player == null) return;

        if (Time.time >= nextLightCheck)
        {
            nextLightCheck = Time.time + LightCheckEvery;
            CheckPlayer();
        }

        if (Time.time >= nextPlaceCheck && !DevCheats.IsOn(DevCheat.PauseAI))
        {
            nextPlaceCheck = Time.time + PlaceCheckEvery;
            CheckPlaces();
        }
    }

    private void CheckPlayer()
    {
        bool ignored = DevCheats.IsOn(DevCheat.Invisible) || (playerHealth != null && playerHealth.IsDead);

        if (ignored || IsLit(player.position))
        {
            darkSince = -1f;
            PlayerInDark = false;
            return;
        }

        if (darkSince < 0f) darkSince = Time.time;
        PlayerInDark = Time.time - darkSince >= reactDelay;
    }

    // Moves one enemy at most each time, taking turns
    private void CheckPlaces()
    {
        for (int i = 0; i < enemies.Length; i++)
        {
            int index = nextEnemy;
            nextEnemy = (nextEnemy + 1) % enemies.Length;

            DarkEnemy enemy = enemies[index];
            if (enemy == null || !enemy.isActiveAndEnabled || enemy.IsAttacking) continue;

            Vector3 position = enemy.transform.position;
            bool mustMove = !enemy.Agent.isOnNavMesh || IsLit(position);    // a light came on over it
            bool shouldMove = FlatDistance(position, player.position) > maxDistance + FarMargin
                || enemy.BlockedTime > MaxBlockedTime;

            if (!mustMove && (!shouldMove || IsOnScreen(position))) continue;

            if (FindSpotNearPlayer(enemy, index, out Vector3 spot)) enemy.PlaceAt(spot);
            return;
        }
    }

    // Takes a position on the floor and checks about a meter above it
    public bool IsLit(Vector3 floorPosition)
    {
        return PlayerLightLevel.Instance != null
            && PlayerLightLevel.Instance.RoomLightAt(floorPosition + Vector3.up, transform) > maxLight;
    }

    // A dark spot for it to walk to while the player is in light
    public bool FindWanderSpot(DarkEnemy enemy, float radius, out Vector3 spot)
    {
        for (int i = 0; i < SpotTries; i++)
        {
            Vector2 offset = Random.insideUnitCircle * radius;
            Vector3 point = enemy.transform.position + new Vector3(offset.x, 0f, offset.y);
            if (!Sample(enemy, point, out spot)) continue;

            float distance = FlatDistance(spot, player.position);
            if (distance < minDistance || distance > maxDistance || IsLit(spot)) continue;
            return true;
        }

        spot = enemy.transform.position;
        return false;
    }

    private bool FindSpotNearPlayer(DarkEnemy enemy, int index, out Vector3 spot)
    {
        spot = enemy.transform.position;
        if (!Sample(enemy, player.position, out Vector3 playerSpot)) return false;

        float slice = 360f / enemies.Length;
        for (int i = 0; i < SpotTries; i++)
        {
            // Each one tries its own side of the player first, so they come from all around
            float angle = i < SpotTries / 2
                ? slice * (index + Random.value)
                : Random.value * 360f;
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
            Vector3 point = player.position + direction * Random.Range(minDistance, maxDistance);

            if (!Sample(enemy, point, out Vector3 found)) continue;
            if (FlatDistance(found, player.position) < minDistance) continue;
            if (IsOnScreen(found) || IsLit(found)) continue;

            if (!NavMesh.CalculatePath(found, playerSpot, Filter(enemy), path)) continue;
            if (path.status != NavMeshPathStatus.PathComplete) continue;
            if (PlayerInDark && !PathIsDark(path)) continue;    // has to be able to reach the player

            spot = found;
            return true;
        }
        return false;
    }

    private bool PathIsDark(NavMeshPath route)
    {
        const float step = 2f;
        Vector3[] corners = route.corners;
        for (int i = 1; i < corners.Length; i++)
        {
            int points = Mathf.CeilToInt(Vector3.Distance(corners[i - 1], corners[i]) / step);
            for (int p = 1; p <= points; p++)
                if (IsLit(Vector3.Lerp(corners[i - 1], corners[i], (float)p / points))) return false;
        }
        return true;
    }

    private bool IsOnScreen(Vector3 position)
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return false;

        const float margin = 0.1f;
        Vector3 view = cam.WorldToViewportPoint(position + Vector3.up * 0.5f);
        return view.z > 0f
            && view.x > -margin && view.x < 1f + margin
            && view.y > -margin && view.y < 1f + margin;
    }

    private static bool Sample(DarkEnemy enemy, Vector3 point, out Vector3 spot)
    {
        bool found = NavMesh.SamplePosition(point, out NavMeshHit hit, 2f, Filter(enemy));
        spot = found ? hit.position : point;
        return found;
    }

    private static NavMeshQueryFilter Filter(DarkEnemy enemy)
    {
        return new NavMeshQueryFilter
        {
            agentTypeID = enemy.Agent.agentTypeID,
            areaMask = enemy.Agent.areaMask
        };
    }

    public static float FlatDistance(Vector3 a, Vector3 b)
    {
        a.y = b.y;
        return Vector3.Distance(a, b);
    }

    // Blue = closest they get placed, red = farthest they get before being moved
    private void OnDrawGizmosSelected()
    {
        if (player == null) return;
        Gizmos.color = Color.blue;
        Gizmos.DrawWireSphere(player.position, minDistance);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(player.position, maxDistance);
    }
}