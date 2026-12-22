using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Lives inside the pause panel. Shows one icon per key held, rebuilt each time the panel opens.
public class KeyHUD : MonoBehaviour
{
    [Serializable]
    private class KeyIcon
    {
        public string keyId;
        public Sprite sprite;
        [Tooltip("Tint for the sprite. Fully transparent counts as white.")]
        public Color tint = Color.white;
    }

    [SerializeField] private RectTransform container;   // has a Horizontal Layout Group
    [SerializeField] private Image iconPrefab;

    [Header("Icons")]
    [SerializeField] private Sprite defaultSprite;       // for key IDs not listed below
    [SerializeField] private KeyIcon[] icons;

    private readonly List<Image> spawned = new List<Image>();

    private void OnEnable()
    {
        // Can run once at load, before PauseMenu hides the panel.
        if (PlayerInventory.Instance == null) return;

        foreach (string keyId in PlayerInventory.Instance.Keys)
        {
            Image img = Instantiate(iconPrefab, container);
            KeyIcon icon = Find(keyId);

            img.sprite = icon != null && icon.sprite != null ? icon.sprite : defaultSprite;
            img.color = icon == null || icon.tint.a <= 0f ? Color.white : icon.tint;
            img.gameObject.name = $"Key_{keyId}";
            spawned.Add(img);
        }
    }

    private void OnDisable()
    {
        foreach (Image img in spawned)
            if (img != null) Destroy(img.gameObject);
        spawned.Clear();
    }

    private KeyIcon Find(string keyId)
    {
        foreach (KeyIcon icon in icons)
            if (icon.keyId == keyId) return icon;
        return null;
    }
}