using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class MainMenu : MonoBehaviour
{
    [Serializable]
    private struct SlotButton
    {
        public Button button;
        public TMP_Text label;
    }

    [Header("Panels")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject loadPanel;

    [Header("Main")]
    [SerializeField] private Button continueButton;
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button loadGameButton;
    [SerializeField] private Button quitButton;

    [Header("Load")]
    [SerializeField] private SlotButton[] slots = new SlotButton[SaveSystem.SlotCount];   // slot 1, 2, 3 in order
    [SerializeField] private Button backButton;

    private int continueSlot;
    private bool busy;

    void Start()
    {
        continueButton.onClick.AddListener(Continue);
        newGameButton.onClick.AddListener(NewGame);
        loadGameButton.onClick.AddListener(OpenLoadPanel);
        quitButton.onClick.AddListener(Quit);
        backButton.onClick.AddListener(CloseLoadPanel);

        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i + 1;   // capture for the listener
            slots[i].button.onClick.AddListener(() => LoadSlot(slot));
        }

        continueSlot = SaveSystem.MostRecentSlot();
        continueButton.interactable = continueSlot != 0;
        loadGameButton.interactable = continueSlot != 0;   // any save exists

        ShowMain(continueButton.interactable ? continueButton : newGameButton);
    }

    void Update()
    {
        // Controller/keyboard Cancel backs out of the load panel
        if (busy || !loadPanel.activeSelf) return;
        if (EventSystem.current != null &&
            EventSystem.current.currentInputModule is InputSystemUIInputModule module &&
            module.cancel != null && module.cancel.action.WasPressedThisFrame())
            CloseLoadPanel();
    }

    // ---------- Panels ----------

    void ShowMain(Button select)
    {
        loadPanel.SetActive(false);
        mainPanel.SetActive(true);
        Select(select);
    }

    void OpenLoadPanel()
    {
        Button first = null;

        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i + 1;
            SaveData d = SaveSystem.Read(slot);

            slots[i].button.interactable = d != null;
            slots[i].label.text = d == null
                ? $"Slot {slot}  -  Empty"
                : $"Slot {slot}  -  {d.sceneName}   {FormatTime(d.playTime)}   {d.savedAt}";

            if (d != null && first == null) first = slots[i].button;
        }

        mainPanel.SetActive(false);
        loadPanel.SetActive(true);
        Select(first != null ? first : backButton);
    }

    void CloseLoadPanel() => ShowMain(loadGameButton);

    void Select(Button button)
    {
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(button != null ? button.gameObject : null);
    }

    // ---------- Actions ----------

    void Continue()
    {
        Lock();
        BootstrapLoader.Instance.LoadGame(continueSlot);
    }

    void NewGame()
    {
        Lock();
        BootstrapLoader.Instance.StartNewGame();
    }

    void LoadSlot(int slot)
    {
        Lock();
        BootstrapLoader.Instance.LoadGame(slot);
    }

    void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Stops double-presses while the fade runs
    void Lock()
    {
        busy = true;
        foreach (Button b in GetComponentsInChildren<Button>(true)) b.interactable = false;
    }

    static string FormatTime(float seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
    }
}