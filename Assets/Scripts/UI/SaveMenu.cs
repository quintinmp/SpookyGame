using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class SaveMenu : MonoBehaviour
{
    public static SaveMenu Instance { get; private set; }

    [Serializable]
    private struct SlotButton
    {
        public Button button;
        public TMP_Text label;
    }

    [Header("Slots")]
    [SerializeField] private GameObject panel;
    [SerializeField] private SlotButton[] slots = new SlotButton[SaveSystem.SlotCount];   // slot 1, 2, 3 in order
    [SerializeField] private Button backButton;

    [Header("Audio")]
    [SerializeField] private AudioSource sfxSource;
    [SerializeField] private AudioClip openClip;
    [SerializeField] private AudioClip closeClip;
    [SerializeField, Range(0f, 1f)] private float openVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float closeVolume = 1f;

    private bool isOpen;
    private string spawnID;
    private float previousTimeScale = 1f;

    public bool IsOpen => isOpen;

    void Awake()
    {
        Instance = this;
        panel.SetActive(false);

        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i + 1;
            slots[i].button.onClick.AddListener(() => OnSlotPressed(slot));
        }
        backButton.onClick.AddListener(Close);
    }

    void Update()
    {
        if (!isOpen) return;

        if (EventSystem.current != null &&
            EventSystem.current.currentInputModule is InputSystemUIInputModule module &&
            module.cancel != null && module.cancel.action.WasPressedThisFrame())
        {
            if (ConfirmDialog.Instance.IsOpen) ConfirmDialog.Instance.Cancel();
            else Close();
        }
    }

    // ---------- Open / Close ----------

    public void Open(string loadSpawnID)
    {
        if (isOpen) return;

        PlaySfx(openClip, openVolume);

        isOpen = true;
        spawnID = loadSpawnID;

        BootstrapLoader.Instance.SetPlayerInputActive(false);
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        SetCursorFree(true);

        RefreshSlots();
        SetButtonsInteractable(true);
        panel.SetActive(true);
        StartCoroutine(SelectNextFrame(slots[0].button));
    }

    void Close()
    {
        PlaySfx(closeClip, closeVolume);

        panel.SetActive(false);
        isOpen = false;

        Time.timeScale = previousTimeScale;
        SetCursorFree(false);
        BootstrapLoader.Instance.SetPlayerInputActive(true);
    }

    // ---------- Slots ----------

    void RefreshSlots()
    {
        for (int i = 0; i < slots.Length; i++)
            slots[i].label.text = SaveSystem.DescribeSlot(i + 1);
    }

    void OnSlotPressed(int slot)
    {
        if (!SaveSystem.HasSave(slot))
        {
            DoSave(slot);
            return;
        }

        SetButtonsInteractable(false);
        ConfirmDialog.Instance.Show(
            $"Overwrite Slot {slot}?",
            yes: () => DoSave(slot),
            no: () =>
            {
                SetButtonsInteractable(true);
                Select(slots[slot - 1].button);
            });
    }

    void DoSave(int slot)
    {
        SaveSystem.Save(slot, spawnID);
        Close();
    }

    void SetButtonsInteractable(bool on)
    {
        foreach (SlotButton s in slots) s.button.interactable = on;
        backButton.interactable = on;
    }

    // ---------- Helpers ----------

    // Wait a frame so the interact press that opened the menu can't also "submit" a slot
    IEnumerator SelectNextFrame(Button button)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        yield return null;
        Select(button);
    }

    void Select(Button button)
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(button != null ? button.gameObject : null);
    }

    void SetCursorFree(bool free)
    {
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }

    private void PlaySfx(AudioClip clip, float volume)
    {
        if (sfxSource != null && clip != null)
            sfxSource.PlayOneShot(clip, volume);
    }
}