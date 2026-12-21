using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Shows one icon per key held. Icons are added/removed as keys change.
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

	[SerializeField] private CanvasGroup group;
	[SerializeField] private RectTransform container;   // has a Horizontal Layout Group
	[SerializeField] private Image iconPrefab;

	[Header("Icons")]
	[SerializeField] private Sprite defaultSprite;       // for key IDs not listed below
	[SerializeField] private KeyIcon[] icons;

	[SerializeField] private float fadeSpeed = 8f;

	private readonly List<Image> spawned = new List<Image>();

	private void Start()
	{
		group.alpha = 0f;
		PlayerInventory.Instance.KeysChanged += Rebuild;
		Rebuild();
	}

	private void OnDestroy()
	{
		if (PlayerInventory.Instance != null)
			PlayerInventory.Instance.KeysChanged -= Rebuild;
	}

	private void Update()
	{
		bool show = spawned.Count > 0 && !MenuState.AnyOpen && !HUDState.Hidden;
		group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
	}

	private void Rebuild()
	{
		foreach (Image img in spawned) Destroy(img.gameObject);
		spawned.Clear();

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

	private KeyIcon Find(string keyId)
	{
		foreach (KeyIcon icon in icons)
			if (icon.keyId == keyId) return icon;
		return null;
	}
}