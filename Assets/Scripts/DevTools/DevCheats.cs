using System.Collections.Generic;
using UnityEngine;

// Add new cheats to the END of this list (buttons save their choice by position).
public enum DevCheat { Invincible, InfiniteAmmo, NoReload, AutoFire, InfiniteStamina, Invisible, EnemiesInvincible, PauseAI }

// Holds which dev cheats are on. State is static, so it survives scene loads and deaths,
// and it is never saved. Put one on an object in Bootstrap for the on-screen label.
public class DevCheats : MonoBehaviour
{
    private static readonly HashSet<DevCheat> _on = new HashSet<DevCheat>();
    private static string _label = "";

    public static event System.Action Changed;

    public static bool IsOn(DevCheat cheat) => _on.Contains(cheat);

    public static void Toggle(DevCheat cheat) => Set(cheat, !IsOn(cheat));

    public static void Set(DevCheat cheat, bool on)
    {
        bool changed = on ? _on.Add(cheat) : _on.Remove(cheat);
        if (!changed) return;

        _label = _on.Count > 0 ? "CHEATS ON: " + string.Join(", ", _on) : "";
        Debug.Log($"Dev cheat {cheat}: {(on ? "ON" : "OFF")}");
        Changed?.Invoke();
    }

    // Everything starts off on each play, even with domain reload disabled
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAll()
    {
        _on.Clear();
        _label = "";
        Changed = null;
    }

    private void OnGUI()
    {
        if (_label.Length == 0) return;

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = Mathf.Max(12, Screen.height / 50),
            wordWrap = false
        };
        style.normal.textColor = Color.yellow;
        GUI.Label(new Rect(10f, 10f, Screen.width - 20f, style.fontSize * 2f), _label, style);
    }
}