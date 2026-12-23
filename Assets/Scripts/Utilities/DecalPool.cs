using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Lives in Bootstrap. Reuses decals instead of spawning and destroying them.
// Once maxDecals are out, the oldest one gets reused.
public class DecalPool : MonoBehaviour
{
    public static DecalPool Instance { get; private set; }

    [SerializeField] private int maxDecals = 150;
    [Tooltip("Every bullet hole and blood splat prefab, so some are ready before they're needed")]
    [SerializeField] private GameObject[] decalPrefabs;
    [SerializeField] private int readyPerPrefab = 10;

    private readonly Queue<GameObject> _active = new Queue<GameObject>();   // oldest first
    private readonly Dictionary<GameObject, Stack<GameObject>> _free = new Dictionary<GameObject, Stack<GameObject>>();
    private readonly Dictionary<GameObject, GameObject> _prefabOf = new Dictionary<GameObject, GameObject>();

    // For the quality settings later
    public int MaxDecals
    {
        get => maxDecals;
        set
        {
            maxDecals = Mathf.Max(value, 1);
            while (_active.Count > maxDecals) ReleaseOldest();
        }
    }

    private void Awake()
    {
        Instance = this;
        FillReady();
    }

    private void OnEnable() => SceneManager.sceneUnloaded += HandleSceneUnloaded;
    private void OnDisable() => SceneManager.sceneUnloaded -= HandleSceneUnloaded;

    // ---- Use these instead of Instantiate ----

    public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        return Instance != null ? Instance.Take(prefab, position, rotation) : Instantiate(prefab, position, rotation);
    }

    // Another one of the same decal, at the same size
    public static GameObject SpawnCopy(DecalProjector source, Vector3 position, Quaternion rotation)
    {
        if (Instance == null || !Instance._prefabOf.TryGetValue(source.gameObject, out GameObject prefab))
            return Instantiate(source.gameObject, position, rotation);

        GameObject copy = Instance.Take(prefab, position, rotation);
        if (copy.TryGetComponent(out DecalProjector projector))
        {
            projector.size = source.size;
            projector.pivot = source.pivot;
        }
        return copy;
    }

    public void ClearAll()
    {
        while (_active.Count > 0) ReleaseOldest();
    }

    // ---- Internals ----

    private GameObject Take(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        while (_active.Count >= Mathf.Max(maxDecals, 1)) ReleaseOldest();

        Stack<GameObject> free = FreeFor(prefab);
        GameObject decal = null;
        while (decal == null && free.Count > 0) decal = free.Pop();
        if (decal == null) decal = Create(prefab);

        // Back to how the prefab looks, since the last use changed it
        decal.transform.localScale = prefab.transform.localScale;
        if (decal.TryGetComponent(out DecalProjector projector) && prefab.TryGetComponent(out DecalProjector original))
        {
            projector.size = original.size;
            projector.pivot = original.pivot;
            projector.renderingLayerMask = original.renderingLayerMask;
            projector.fadeFactor = original.fadeFactor;
        }

        decal.transform.SetPositionAndRotation(position, rotation);
        decal.SetActive(true);
        _active.Enqueue(decal);
        return decal;
    }

    private void ReleaseOldest()
    {
        GameObject decal = _active.Dequeue();

        // Gone along with whatever it was stuck to
        if (decal == null)
        {
            _prefabOf.Remove(decal);
            return;
        }

        decal.SetActive(false);
        decal.transform.SetParent(transform, true);
        FreeFor(_prefabOf[decal]).Push(decal);
    }

    private GameObject Create(GameObject prefab)
    {
        GameObject decal = Instantiate(prefab, transform);
        decal.SetActive(false);
        _prefabOf[decal] = prefab;
        return decal;
    }

    private Stack<GameObject> FreeFor(GameObject prefab)
    {
        if (!_free.TryGetValue(prefab, out Stack<GameObject> free))
            _free[prefab] = free = new Stack<GameObject>();
        return free;
    }

    // Decals stuck to the old scene went with it, so clear the rest and top the pool back up
    private void HandleSceneUnloaded(Scene scene)
    {
        ClearAll();
        FillReady();
    }

    private void FillReady()
    {
        if (decalPrefabs == null) return;
        foreach (GameObject prefab in decalPrefabs)
        {
            if (prefab == null) continue;
            Stack<GameObject> free = FreeFor(prefab);
            while (free.Count < readyPerPrefab) free.Push(Create(prefab));
        }
    }
}