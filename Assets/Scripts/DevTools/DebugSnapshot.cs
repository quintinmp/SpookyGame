using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class DebugSnapshot : MonoBehaviour
{
    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.f9Key.wasPressedThisFrame) return;

        Debug.Log("===== SNAPSHOT =====");
        for (int i = 0; i < SceneManager.sceneCount; i++)
            Debug.Log($"Scene loaded: {SceneManager.GetSceneAt(i).name}");

        foreach (Camera c in FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Debug.Log($"Camera '{c.name}' scene={c.gameObject.scene.name} goActive={c.gameObject.activeInHierarchy} enabled={c.enabled} display={c.targetDisplay}");

        foreach (Canvas cv in FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Debug.Log($"Canvas '{cv.name}' scene={cv.gameObject.scene.name} active={cv.gameObject.activeInHierarchy} mode={cv.renderMode} sort={cv.sortingOrder}");
    }
}