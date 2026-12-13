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

    [Header("Overwrite Confirm")]
    [SerializeField] private GameObject confirmPanel;
    [SerializeField] private TMP_Text confirmText;
    [SerializeField] private Button confirmYes;
    [SerializeField] private Button confirmNo;

    private bool isOpen;
    private string spawnID;
    private int pendingSlot;
    private float previousTimeScale = 1f;

    public bool IsOpen => isOpen;

    void Awake()
    {
        Instance = this;
        panel.SetActive(false);
        confirmPanel.SetActive(false);

        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i + 1;
            slots[i].button.onClick.AddListener(() => OnSlotPressed(slot));
        }
        backButton.onClick.AddListener(Close);
        confirmYes.onClick.AddListener(() => DoSave(pendingSlot));
        confirmNo.onClick.AddListener(CancelConfirm);
    }

    void Update()
    {
        if (!isOpen) return;

        if (EventSystem.current != null &&
            EventSystem.current.currentInputModule is InputSystemUIInputModule module &&
            module.cancel != null && module.cancel.action.WasPressedThisFrame())
        {
            if (confirmPanel.activeSelf) CancelConfirm();
            else Close();
        }
    }

    // ---------- Open / Close ----------

    public void Open(string loadSpawnID)
    {
        if (isOpen) return;
        isOpen = true;
        spawnID = loadSpawnID;

        BootstrapLoader.Instance.SetPlayerInputActive(false);
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        SetCursorFree(true);

        RefreshSlots();
        confirmPanel.SetActive(false);
        panel.SetActive(true);
        StartCoroutine(SelectNextFrame(slots[0].button));
    }

    void Close()
    {
        confirmPanel.SetActive(false);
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
        {
            slots[i].label.text = SaveSystem.DescribeSlot(i + 1);
            slots[i].button.interactable = true;
        }
    }

    void OnSlotPressed(int slot)
    {
        if (!SaveSystem.HasSave(slot))
        {
            DoSave(slot);
            return;
        }

        pendingSlot = slot;
        confirmText.text = $"Overwrite Slot {slot}?";
        SetSlotsInteractable(false);
        confirmPanel.SetActive(true);
        Select(confirmNo);
    }

    void CancelConfirm()
    {
        confirmPanel.SetActive(false);
        SetSlotsInteractable(true);
        Select(slots[pendingSlot - 1].button);
    }

    void DoSave(int slot)
    {
        SaveSystem.Save(slot, spawnID);
        Close();
    }

    void SetSlotsInteractable(bool on)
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
}