using System;
using UnityEngine;

public enum GlyphDevice { KeyboardMouse, Xbox }

// Maps controls to button images per device.
// Control names are paths without the device, e.g. "buttonWest", "dpad/up", "e", "leftButton".
[CreateAssetMenu(menuName = "Bunker/Glyph Database")]
public class GlyphDatabase : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string control;
        public Sprite sprite;
    }

    [SerializeField] private Entry[] keyboardMouse;
    [SerializeField] private Entry[] xbox;

    public Sprite Get(GlyphDevice device, string control)
    {
        Entry[] list = device == GlyphDevice.Xbox ? xbox : keyboardMouse;
        foreach (Entry e in list)
            if (e.control == control) return e.sprite;
        return null;
    }
}