using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public enum QualityTier { Low, Medium, High }

// Lives in Bootstrap. Notices when the quality level changes (menu, dev board, or the Quality page)
// and tells everything that has its own Low / Medium / High values.
public class GraphicsQuality : MonoBehaviour
{
    [System.Serializable]
    private struct Counts
    {
        public int decals;
        public int gibs;
    }

    [Header("Most that can exist at once")]
    [SerializeField] private Counts low = new Counts { decals = 75, gibs = 20 };
    [SerializeField] private Counts medium = new Counts { decals = 150, gibs = 40 };
    [SerializeField] private Counts high = new Counts { decals = 300, gibs = 80 };

    public static event System.Action Changed;

    // Goes by the level's name on the Quality page: Low, Medium or High
    public static QualityTier Current
    {
        get
        {
            string level = QualitySettings.names[QualitySettings.GetQualityLevel()];
            if (System.Enum.TryParse(level, out QualityTier tier)) return tier;
            Debug.LogWarning($"Quality level '{level}' isn't named Low, Medium or High");
            return QualityTier.High;
        }
    }

    public static void Set(QualityTier tier)
    {
        int index = System.Array.IndexOf(QualitySettings.names, tier.ToString());
        if (index >= 0) QualitySettings.SetQualityLevel(index, true);
    }

    private const string SaveKey = "Quality";

    // For the options menu: remembered between launches, separate from the save slots
    public static void SetAndSave(QualityTier tier)
    {
        Set(tier);
        PlayerPrefs.SetString(SaveKey, tier.ToString());
        PlayerPrefs.Save();
    }

    private void Awake()
    {
#if !UNITY_EDITOR
        // The editor keeps using whichever level is picked on the Quality page
        if (System.Enum.TryParse(PlayerPrefs.GetString(SaveKey, ""), out QualityTier saved)) Set(saved);
#endif
    }

    private int lastLevel = -1;

    // Also runs once at the start, since lastLevel begins at -1
    private void Update()
    {
        int level = QualitySettings.GetQualityLevel();
        if (level == lastLevel) return;
        lastLevel = level;
        RefreshDecals();

        QualityTier tier = Current;
        Counts counts = tier == QualityTier.Low ? low : tier == QualityTier.Medium ? medium : high;
        if (DecalPool.Instance != null) DecalPool.Instance.MaxDecals = counts.decals;
        if (GibPool.Instance != null) GibPool.Instance.MaxGibs = counts.gibs;

        Changed?.Invoke();
    }

    // ---- Unity bug workaround ----
    // Switching renderers makes URP rebuild its internal decal list, but each decal keeps its old place in it.
    // Two decals can end up sharing a place, which shows up as decals changing size or jumping around.
    // So: take every decal out, wipe its old place, then put it back once the new list exists.

    private static readonly PropertyInfo EntityProperty = typeof(DecalProjector)
        .GetProperty("decalEntity", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    private readonly List<DecalProjector> waiting = new List<DecalProjector>();
    private Coroutine refresh;

    private void RefreshDecals()
    {
        if (EntityProperty == null)
        {
            Debug.LogError("GraphicsQuality: URP changed how decals work inside, so the decal fix needs updating");
            return;
        }

        object blank = System.Activator.CreateInstance(EntityProperty.PropertyType);
        foreach (DecalProjector decal in FindObjectsByType<DecalProjector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (decal.enabled)
            {
                decal.enabled = false;
                waiting.Add(decal);
            }
            EntityProperty.SetValue(decal, blank);
        }

        if (refresh != null) StopCoroutine(refresh);
        refresh = StartCoroutine(PutDecalsBack());
    }

    private IEnumerator PutDecalsBack()
    {
        // The new list gets made the next time something is drawn
        yield return null;
        yield return null;

        foreach (DecalProjector decal in waiting)
            if (decal != null) decal.enabled = true;
        waiting.Clear();
        refresh = null;
    }
}