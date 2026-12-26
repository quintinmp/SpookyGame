using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button quitButton;

    private bool isOpen;
    private bool quitting;
    private float previousTimeScale = 1f;

    public bool IsOpen => isOpen;
    public static PauseMenu Instance { get; private set; }
    void Awake()
    {
        Instance = this;
        panel.SetActive(false);
        resumeButton.onClick.AddListener(Close);
        optionsButton.onClick.AddListener(OpenOptions);
        quitButton.onClick.AddListener(AskQuit);
    }

    void Update()
    {
        if (quitting || (OptionsMenu.Instance != null && OptionsMenu.Instance.IsOpen)) return;

        bool pausePressed =
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        if (isOpen)
        {
            bool cancelPressed =
                EventSystem.current != null &&
                EventSystem.current.currentInputModule is InputSystemUIInputModule module &&
                module.cancel != null && module.cancel.action.WasPressedThisFrame();

            if (pausePressed || cancelPressed)
            {
                if (ConfirmDialog.Instance.IsOpen) ConfirmDialog.Instance.Cancel();
                else Close();
            }
        }
        else if (pausePressed && CanOpen())
        {
            Open();
        }
    }

    bool CanOpen()
    {
        BootstrapLoader loader = BootstrapLoader.Instance;
        if (loader == null || loader.IsLoading || loader.IsInMainMenu) return false;
        if (SaveMenu.Instance != null && SaveMenu.Instance.IsOpen) return false;

        PlayerHealth health = loader.Player.GetComponent<PlayerHealth>();
        return health == null || !health.IsDead;
    }

    // ---------- Open / Close ----------

    void Open()
    {
        isOpen = true;
        BootstrapLoader.Instance.SetPlayerInputActive(false);
        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        SetCursorFree(true);

        SetButtonsInteractable(true);
        panel.SetActive(true);
        Select(resumeButton);
    }

    void Close()
    {
        panel.SetActive(false);
        isOpen = false;

        Time.timeScale = previousTimeScale;
        AudioListener.pause = false;
        SetCursorFree(false);
        BootstrapLoader.Instance.SetPlayerInputActive(true);
    }

    void OpenOptions()
    {
        panel.SetActive(false);
        OptionsMenu.Instance.Open(() =>
        {
            panel.SetActive(true);
            Select(optionsButton);
        });
    }

    // ---------- Quit ----------

    void AskQuit()
    {
        SetButtonsInteractable(false);
        ConfirmDialog.Instance.Show(
            "Quit to menu? Unsaved progress will be lost.",
            yes: QuitToMenu,
            no: () =>
            {
                SetButtonsInteractable(true);
                Select(quitButton);
            });
    }

    void QuitToMenu()
    {
        quitting = true;
        Time.timeScale = previousTimeScale;
        AudioListener.pause = false;
        BootstrapLoader.Instance.QuitToMainMenu();
    }

    // ---------- Helpers ----------

    void SetButtonsInteractable(bool on)
    {
        resumeButton.interactable = on;
        optionsButton.interactable = on;
        quitButton.interactable = on;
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