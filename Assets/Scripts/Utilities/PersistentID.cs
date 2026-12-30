using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

[DisallowMultipleComponent]
public class PersistentID : MonoBehaviour
{
    [SerializeField] private string id;
    public string ID => id;

    public bool GetBool(string key, bool fallback = false)
    {
        GameStateManager gs = GameStateManager.Instance;
        return gs != null && HasID ? gs.GetBool(Key(key), fallback) : fallback;
    }

    public void SetBool(string key, bool value)
    {
        GameStateManager gs = GameStateManager.Instance;
        if (gs == null || !HasID) return;
        gs.SetBool(Key(key), value);
        if (gs.LogChanges) Debug.Log($"[State] {name}.{key} = {value}", this);
    }

    public int GetInt(string key, int fallback = 0)
    {
        GameStateManager gs = GameStateManager.Instance;
        return gs != null && HasID ? gs.GetInt(Key(key), fallback) : fallback;
    }

    public void SetInt(string key, int value)
    {
        GameStateManager gs = GameStateManager.Instance;
        if (gs == null || !HasID) return;
        gs.SetInt(Key(key), value);
        if (gs.LogChanges) Debug.Log($"[State] {name}.{key} = {value}", this);
    }

    public bool TryGetPose(string key, out Pose pose)
    {
        pose = default;
        GameStateManager gs = GameStateManager.Instance;
        return gs != null && HasID && gs.TryGetPose(Key(key), out pose);
    }

    public void SetPose(string key, Pose pose)
    {
        GameStateManager gs = GameStateManager.Instance;
        if (gs == null || !HasID) return;
        gs.SetPose(Key(key), pose);
    }

    bool HasID => !string.IsNullOrEmpty(id);
    string Key(string key) => id + "." + key;

#if UNITY_EDITOR
    void OnValidate()
    {
        if (Application.isPlaying) return;
        if (PrefabUtility.IsPartOfPrefabAsset(this)) return;
        if (PrefabStageUtility.GetPrefabStage(gameObject) != null) return;

        if (!HasID || IsDuplicate()) Regenerate();
    }

    bool IsDuplicate()
    {
        foreach (PersistentID other in FindObjectsByType<PersistentID>(
                     FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (other != this && other.id == id) return true;
        return false;
    }

    [ContextMenu("Regenerate ID")]
    void Regenerate()
    {
        id = System.Guid.NewGuid().ToString("N");
        EditorUtility.SetDirty(this);
        PrefabUtility.RecordPrefabInstancePropertyModifications(this);
    }
#endif
}