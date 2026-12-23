using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Lives in Bootstrap. One pool of gibs shared by every enemy.
// Once maxGibs are out, the oldest one gets reused. All of them clear when a scene unloads.
public class GibPool : MonoBehaviour
{
    public static GibPool Instance { get; private set; }

    [SerializeField] private int maxGibs = 40;
    [Tooltip("Every gib prefab any enemy uses, so some are ready before they're needed")]
    [SerializeField] private GameObject[] gibPrefabs;
    [SerializeField] private int readyPerPrefab = 5;

    private readonly Queue<GameObject> _active = new Queue<GameObject>();   // oldest first
    private readonly Dictionary<GameObject, Stack<GameObject>> _free = new Dictionary<GameObject, Stack<GameObject>>();
    private readonly Dictionary<GameObject, GameObject> _prefabOf = new Dictionary<GameObject, GameObject>();

    // For the quality settings later
    public int MaxGibs
    {
        get => maxGibs;
        set
        {
            maxGibs = Mathf.Max(value, 1);
            while (_active.Count > maxGibs) ReleaseOldest();
        }
    }

    private void Awake()
    {
        Instance = this;
        FillReady();
    }

    private void OnEnable() => SceneManager.sceneUnloaded += HandleSceneUnloaded;
    private void OnDisable() => SceneManager.sceneUnloaded -= HandleSceneUnloaded;

    // Use this instead of Instantiate. Set the velocity after
    public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        if (Instance != null) return Instance.Take(prefab, position, rotation, scale);

        GameObject gib = Instantiate(prefab, position, rotation);
        gib.transform.localScale = scale;
        return gib;
    }

    public void ClearAll()
    {
        while (_active.Count > 0) ReleaseOldest();
    }

    // ---- Internals ----

    private GameObject Take(GameObject prefab, Vector3 position, Quaternion rotation, Vector3 scale)
    {
        while (_active.Count >= Mathf.Max(maxGibs, 1)) ReleaseOldest();

        Stack<GameObject> free = FreeFor(prefab);
        GameObject gib = null;
        while (gib == null && free.Count > 0) gib = free.Pop();
        if (gib == null) gib = Create(prefab);

        // Placed while it's still off, so the physics starts fresh from here
        gib.transform.localScale = scale;
        gib.transform.SetPositionAndRotation(position, rotation);
        gib.SetActive(true);
        _active.Enqueue(gib);
        return gib;
    }

    private void ReleaseOldest()
    {
        GameObject gib = _active.Dequeue();
        if (gib == null)
        {
            _prefabOf.Remove(gib);
            return;
        }

        DropStuckDecals(gib);
        gib.SetActive(false);
        FreeFor(_prefabOf[gib]).Push(gib);
    }

    // Blood or bullet holes that landed on this gib shouldn't come back with it
    private static void DropStuckDecals(GameObject gib)
    {
        foreach (DecalProjector decal in gib.GetComponentsInChildren<DecalProjector>(true))
        {
            if (DecalPool.Instance == null)
            {
                Destroy(decal.gameObject);
                continue;
            }
            decal.gameObject.SetActive(false);
            decal.transform.SetParent(DecalPool.Instance.transform, true);   // reused when its turn comes up
        }
    }

    private GameObject Create(GameObject prefab)
    {
        GameObject gib = Instantiate(prefab, transform);
        gib.SetActive(false);
        _prefabOf[gib] = prefab;
        return gib;
    }

    private Stack<GameObject> FreeFor(GameObject prefab)
    {
        if (!_free.TryGetValue(prefab, out Stack<GameObject> free))
            _free[prefab] = free = new Stack<GameObject>();
        return free;
    }

    private void HandleSceneUnloaded(Scene scene)
    {
        ClearAll();
        FillReady();
    }

    private void FillReady()
    {
        if (gibPrefabs == null) return;
        foreach (GameObject prefab in gibPrefabs)
        {
            if (prefab == null) continue;
            Stack<GameObject> free = FreeFor(prefab);
            while (free.Count < readyPerPrefab) free.Push(Create(prefab));
        }
    }
}