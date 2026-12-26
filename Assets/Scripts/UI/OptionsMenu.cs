using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Lives in Bootstrap. One options panel, opened by both the main menu and the pause menu.
// Put this on an object that stays active, not on the panel itself.
public class OptionsMenu : MonoBehaviour
{
    public static OptionsMenu Instance { get; private set; }

    [SerializeField] private GameObject panel;
    [SerializeField] private Button backButton;
    [SerializeField] private UISounds uiSounds;      // optional

    [Header("Graphics")]
    [SerializeField] private Button qualityButton;   // each press goes to the next level
    [SerializeField] private TMP_Text qualityLabel;

    [Header("Controls")]
    [SerializeField] private Button controlsButton;       // in the options list
    [SerializeField] private GameObject controlsPanel;
    [SerializeField] private Button controlsBackButton;   // the "go back" prompt

    private bool isOpen;
    private int closedFrame = -1;
    private Action onClosed;

    // Still counts as open on the frame it closes, so the same press doesn't also close the pause menu
    public bool IsOpen => isOpen || Time.frameCount == closedFrame;

    private void Awake()
    {
        Instance = this;
        panel.SetActive(false);
        backButton.onClick.AddListener(Close);
        qualityButton.onClick.AddListener(NextQuality);

        controlsPanel.SetActive(false);
        controlsButton.onClick.AddListener(OpenControls);
        controlsBackButton.onClick.AddListener(CloseControls);
    }

    private void Update()
    {
        if (!isOpen) return;

        bool pausePressed =
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        bool cancelPressed =
            EventSystem.current != null &&
            EventSystem.current.currentInputModule is InputSystemUIInputModule module &&
            module.cancel != null && module.cancel.action.WasPressedThisFrame();

        if (!pausePressed && !cancelPressed) return;
        if (uiSounds != null) uiSounds.PlayBack();
        if (controlsPanel.activeSelf) CloseControls();
        else Close();
    }

    // whenClosed: what the menu that opened this should do afterward
    public void Open(Action whenClosed)
    {
        onClosed = whenClosed;
        isOpen = true;
        ShowValues();
        panel.SetActive(true);
        Select(qualityButton);
    }

    private void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        closedFrame = Time.frameCount;
        panel.SetActive(false);

        Action callback = onClosed;
        onClosed = null;
        callback?.Invoke();
    }

    private void OpenControls()
    {
        panel.SetActive(false);
        controlsPanel.SetActive(true);
        Select(controlsBackButton);
    }

    private void CloseControls()
    {
        controlsPanel.SetActive(false);
        panel.SetActive(true);
        Select(controlsButton);
    }

    private static void Select(Button button)
    {
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(button.gameObject);
    }

    private void ShowValues()
    {
        qualityLabel.text = $"Quality: {GraphicsQuality.Current}";
    }

    private void NextQuality()
    {
        GraphicsQuality.SetAndSave((QualityTier)(((int)GraphicsQuality.Current + 1) % 3));
        ShowValues();
    }
}