using System;
using System.Collections;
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

    [SerializeField] private UISounds uiSounds;

    [Header("Panels")]
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject loadPanel;

    [Header("Main")]
    [SerializeField] private Button continueButton;
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button loadGameButton;
    [SerializeField] private Button optionsButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private Button testSceneButton;
    [SerializeField] private string testSceneName = "TEST_SCENE";
    [SerializeField] private bool showTestScene = true;   // off to hide it in a release build

    [Header("Load")]
    [SerializeField] private SlotButton[] slots = new SlotButton[SaveSystem.SlotCount];   // slot 1, 2, 3 in order
    [SerializeField] private Button backButton;

    [Header("Reveal")]
    [SerializeField] private CanvasGroup menuGroup;       // on the Canvas: only controls input now
    [SerializeField] private CanvasGroup titleGroup;      // add a CanvasGroup to the title text
    [SerializeField] private float revealDelay = 0.75f;   // pause after the scene fade
    [SerializeField] private float titleFade = 1f;
    [SerializeField] private float titleToButtons = 0.4f;
    [SerializeField] private float buttonFade = 0.2f;
    [SerializeField] private float buttonStagger = 0.12f;

    [Header("Music")]
    [SerializeField] private AudioSource music;
    [SerializeField] private float musicFadeIn = 3f;
    [SerializeField] private float musicFadeOut = 1f;

    private int continueSlot;
    private bool busy;
    private CanvasGroup[] buttonGroups;
    private float musicVolume;
    private Coroutine musicFade;

    void Start()
    {
        continueButton.onClick.AddListener(Continue);
        newGameButton.onClick.AddListener(NewGame);
        loadGameButton.onClick.AddListener(OpenLoadPanel);
        optionsButton.onClick.AddListener(OpenOptions);
        quitButton.onClick.AddListener(Quit);
        backButton.onClick.AddListener(CloseLoadPanel);
        testSceneButton.onClick.AddListener(LoadTestScene);
        testSceneButton.gameObject.SetActive(showTestScene);

        for (int i = 0; i < slots.Length; i++)
        {
            int slot = i + 1;   // capture for the listener
            slots[i].button.onClick.AddListener(() => LoadSlot(slot));
        }

        continueSlot = SaveSystem.MostRecentSlot();
        continueButton.interactable = continueSlot != 0;
        loadGameButton.interactable = continueSlot != 0;   // any save exists

        menuGroup.interactable = false;
        menuGroup.blocksRaycasts = false;
        titleGroup.alpha = 0f;

        // One CanvasGroup per button, top to bottom (added automatically if missing)
        Button[] order = { continueButton, newGameButton, loadGameButton, optionsButton, testSceneButton, quitButton };
        buttonGroups = new CanvasGroup[order.Length];
        for (int i = 0; i < order.Length; i++)
        {
            CanvasGroup g = order[i].GetComponent<CanvasGroup>();
            if (g == null) g = order[i].gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            buttonGroups[i] = g;
        }

        if (music != null) { musicVolume = music.volume; music.volume = 0f; }
        StartCoroutine(Reveal(continueButton.interactable ? continueButton : newGameButton));
    }

    void Update()
    {
        // Controller/keyboard Cancel backs out of the load panel
        if (busy || !loadPanel.activeSelf) return;
        if (EventSystem.current != null &&
            EventSystem.current.currentInputModule is InputSystemUIInputModule module &&
            module.cancel != null && module.cancel.action.WasPressedThisFrame())
{
            if (uiSounds != null) uiSounds.PlayBack();
            CloseLoadPanel();
        }
    }

    IEnumerator Reveal(Button select)
    {
        loadPanel.SetActive(false);
        mainPanel.SetActive(true);


        while (BootstrapLoader.Instance != null && BootstrapLoader.Instance.IsLoading
    && !ScreenFade.Instance.IsFading) yield return null;
        FadeMusic(musicVolume, musicFadeIn);
        while (BootstrapLoader.Instance != null && BootstrapLoader.Instance.IsLoading)
            yield return null;
        yield return new WaitForSeconds(revealDelay);

        yield return FadeGroup(titleGroup, titleFade);
        yield return new WaitForSeconds(titleToButtons);

        // Each button starts its fade a moment after the one above it
        foreach (CanvasGroup g in buttonGroups)
        {
            StartCoroutine(FadeGroup(g, buttonFade));
            yield return new WaitForSeconds(buttonStagger);
        }
        yield return new WaitForSeconds(buttonFade);

        menuGroup.interactable = true;
        menuGroup.blocksRaycasts = true;
        ShowMain(select);
    }

    IEnumerator FadeGroup(CanvasGroup g, float duration)
    {
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            g.alpha = t / duration;
            yield return null;
        }
        g.alpha = 1f;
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
    void OpenOptions()
    {
        mainPanel.SetActive(false);
        OptionsMenu.Instance.Open(() => ShowMain(optionsButton));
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
        FadeMusic(0f, musicFadeOut);
    }

    static string FormatTime(float seconds)
    {
        TimeSpan t = TimeSpan.FromSeconds(seconds);
        return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
    }
    void LoadTestScene()
    {
        Lock();
        BootstrapLoader.Instance.LoadTestScene(testSceneName);
    }
    void FadeMusic(float to, float duration)
    {
        if (music == null) return;
        if (musicFade != null) StopCoroutine(musicFade);
        musicFade = StartCoroutine(MusicRoutine(to, duration));
    }

    IEnumerator MusicRoutine(float to, float duration)
    {
        if (!music.isPlaying) music.Play();
        float from = music.volume;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            music.volume = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        music.volume = to;
    }
}