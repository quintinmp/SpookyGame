using System.Collections;
using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class BootstrapLoader : MonoBehaviour
{
    public static BootstrapLoader Instance { get; private set; }

    [Header("Main Menu")]
    [SerializeField] private bool showMainMenu = true;      // off = boot straight into a new game
    [SerializeField] private string mainMenuScene = "MainMenu";

    [Header("Player")]
    [SerializeField] private Transform player;
    [SerializeField] private CharacterController playerController;
    [SerializeField] private FirstPersonController firstPersonController;
    [SerializeField] private PlayerFootsteps playerFootsteps;
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private PlayerInventory playerInventory;

    [Header("World")]
    [SerializeField] private Elevator elevator;

    [Header("New Game")]
    [SerializeField] private string newGameScene;
    [SerializeField] private string newGameSpawnID = "Default";

    [Header("Test Scene")]
    [SerializeField] private string testSpawnID = "Default";   // SpawnID of the dev station spawn

    [Header("Transitions")]
    [SerializeField] private float fadeOutDuration = 1f;
    [SerializeField] private float fadeInDuration = 1.5f;
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float groundSnapDistance = 2f;

    [Header("Loading")]
    [SerializeField] private ShaderVariantCollection shaderList;
    private static bool s_shadersReady;   // once per launch

    private string currentRoom = "";
    private bool isLoading;
    private static bool s_inGame;
    private static bool s_forceMenu;
    private bool inputAllowed;        // what the game wants, whatever else touches PlayerInput
    private bool inputLeakLogged;

    public string CurrentRoom => currentRoom;
    public bool IsLoading => isLoading;
    public Transform Player => player;
    public bool IsInMainMenu => currentRoom == mainMenuScene;
    void Awake() => Instance = this;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        s_inGame = false;
        s_forceMenu = false;
        s_shadersReady = false;
    }

    void Start()
    {
        ScreenFade.Instance.SetAlpha(1f);
        SetPlayerInputActive(false);
        SetPlayerFrozen(true);

        SaveData load = SaveSystem.TakePendingLoad();
        if (load != null)
        {
            SaveSystem.Apply(load);
            string spawn = string.IsNullOrEmpty(load.spawnID) ? null : load.spawnID;
            s_inGame = true;
            StartCoroutine(Transition(load.sceneName, spawn, fadeOut: false, fadeIn: true));
            return;
        }

        if (s_forceMenu)
        {
            s_forceMenu = false;
            StartCoroutine(ShowMainMenu());
            return;
        }

        string devScene = GetDevScene();
        if (!string.IsNullOrEmpty(devScene))
        {
            s_inGame = true;
            StartCoroutine(DevStart(devScene));
        }
        else if (showMainMenu && !s_inGame && !string.IsNullOrEmpty(mainMenuScene))
        {
            StartCoroutine(ShowMainMenu());
        }
        else
        {
            if (string.IsNullOrEmpty(newGameScene))
            {
                Debug.LogError("BootstrapLoader: New Game Scene is not set.");
                return;
            }
            s_inGame = true;
            StartCoroutine(Transition(newGameScene, newGameSpawnID, fadeOut: false, fadeIn: true));
        }
    }

    void Update()
    {
        if (playerInput == null || (inputAllowed && !IsInMainMenu)) return;

        InputActionMap map = playerInput.currentActionMap;
        if (!playerInput.inputIsActive && (map == null || !map.enabled)) return;

        playerInput.DeactivateInput();
        if (inputLeakLogged) return;
        inputLeakLogged = true;
        Debug.LogWarning("Player input was on while it should be off. Turned it off again.");
    }

    string GetDevScene()
    {
#if UNITY_EDITOR
        if (!DevSettings.Enabled) return "";
        return UnityEditor.EditorPrefs.GetString("PlayFromBootstrap_OpenScene", "");
#else
        return "";
#endif
    }

    IEnumerator DevStart(string scene)
    {
#if UNITY_EDITOR
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.SetElevatorPowered(DevSettings.ElevatorPowered);

        string spawn = DevSettings.GetSpawn(scene);   // empty = SceneIntro default
        yield return Transition(scene, string.IsNullOrEmpty(spawn) ? null : spawn, fadeOut: false, fadeIn: false);

        if (DevSettings.GiveFlashlight) playerInventory.GiveFlashlight();
        if (DevSettings.GiveGun) playerInventory.GiveGun(DevSettings.LoadedRounds);
        playerInventory.AddPistolAmmo(DevSettings.ReserveAmmo);
        if (DevSettings.GiveShotgun) playerInventory.GiveShotgun(DevSettings.LoadedShells);
        playerInventory.AddAmmo(AmmoType.Shells, DevSettings.ReserveShells);
        playerInventory.AddHeals(DevSettings.Heals);
#else
        yield break;
#endif
    }

    // Plain transition: fade out, load, place at spawn, fade in.
    // spawnID null = use the scene's SceneIntro default.
    public void GoToScene(string scene, string spawnID = null)
    {
        if (isLoading)
        {
            Debug.LogWarning($"GoToScene('{scene}') ignored: already loading.");
            return;
        }
        StartCoroutine(Transition(scene, spawnID, fadeOut: true, fadeIn: true));
    }

    // Elevator ride: swap the scene only. Player isn't moved, frozen or faded.
    public Coroutine SwapScene(string scene)
    {
        if (isLoading)
        {
            Debug.LogWarning($"SwapScene('{scene}') ignored: already loading.");
            return null;
        }
        return StartCoroutine(RideSwap(scene));
    }

    IEnumerator RideSwap(string scene)
    {
        isLoading = true;
        yield return SwapSceneRoutine(scene);
        while (SpiderSurfaceMap.AnyBuilding) yield return null;
        isLoading = false;
    }

    IEnumerator Transition(string scene, string spawnID, bool fadeOut, bool fadeIn)
    {
        isLoading = true;
        SetPlayerInputActive(false);

        if (fadeOut) yield return ScreenFade.Instance.FadeOut(fadeOutDuration);
        else ScreenFade.Instance.SetAlpha(1f);

        SetPlayerFrozen(true);
        ScreenFade.Instance.ShowLoading(true);
        yield return SwapSceneRoutine(scene);

        SceneIntro intro = FindIntro(scene);
        elevator.SetPresent(intro != null && intro.HasElevator, scene);
        PlacePlayer(scene, spawnID ?? (intro != null ? intro.SpawnID : "Default"));
        SetPlayerFrozen(false);

        yield return PrepareScene();
        ScreenFade.Instance.ShowLoading(false);
        if (fadeIn) yield return ScreenFade.Instance.FadeIn(fadeInDuration);
        else ScreenFade.Instance.SetAlpha(0f);

        SetPlayerInputActive(true);
        isLoading = false;
    }

    IEnumerator SwapSceneRoutine(string scene)
    {
        string previous = currentRoom;

        if (!SceneManager.GetSceneByName(scene).isLoaded)
        {
            AsyncOperation op = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Additive);
            while (!op.isDone) yield return null;
        }

        SceneManager.SetActiveScene(SceneManager.GetSceneByName(scene));
        currentRoom = scene;

        if (!string.IsNullOrEmpty(previous) && previous != scene)
            yield return SceneManager.UnloadSceneAsync(previous);
    }

    SceneIntro FindIntro(string sceneName)
    {
        foreach (SceneIntro intro in FindObjectsByType<SceneIntro>(FindObjectsSortMode.None))
            if (intro.gameObject.scene.name == sceneName) return intro;
        return null;
    }

    void PlacePlayer(string sceneName, string id)
    {
        foreach (SpawnPoint spawn in FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
        {
            if (spawn.gameObject.scene.name != sceneName) continue;
            if (spawn.SpawnID != id) continue;

            playerController.enabled = false;   // off before the raycast so it can't hit the player
            player.position = SnapToGround(spawn.transform.position);
            player.rotation = spawn.transform.rotation;
            playerController.enabled = true;

            playerFootsteps.ResetGrounding();
            return;
        }

        Debug.LogWarning($"SpawnPoint '{id}' not found in scene '{sceneName}'");
    }

    // Puts the capsule's feet on whatever is below the spawn point, so spawns can be placed by eye.
    Vector3 SnapToGround(Vector3 pos)
    {
        Vector3 origin = pos + Vector3.up * 0.5f;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundSnapDistance + 0.5f,
                             groundMask, QueryTriggerInteraction.Ignore))
            return pos;

        float feetOffset = (playerController.center.y - playerController.height * 0.5f) * player.lossyScale.y;
        pos.y = hit.point.y - feetOffset + playerController.skinWidth;
        return pos;
    }

    void SetPlayerFrozen(bool frozen)
    {
        firstPersonController.enabled = !frozen;
        playerFootsteps.enabled = !frozen;
    }

    public void SetPlayerInputActive(bool active)
    {
        inputAllowed = active;
        if (playerInput == null)
        {
            Debug.LogError("BootstrapLoader: Player Input is not set, so menus can't block the player.");
            return;
        }
        if (active) playerInput.ActivateInput();
        else playerInput.DeactivateInput();
    }

    public void ReloadAll()
    {
        SceneManager.LoadScene(gameObject.scene.name, LoadSceneMode.Single);
    }
    IEnumerator ShowMainMenu()
    {
        isLoading = true;
        ScreenFade.Instance.ShowLoading(true);
        yield return SwapSceneRoutine(mainMenuScene);
        yield return PrepareScene();
        ScreenFade.Instance.ShowLoading(false);
        SetCursorFree(true);
        yield return ScreenFade.Instance.FadeIn(fadeInDuration);
        isLoading = false;
    }

    public void StartNewGame()
    {
        if (isLoading) return;
        s_inGame = true;
        SetCursorFree(false);
        StartCoroutine(Transition(newGameScene, newGameSpawnID, fadeOut: true, fadeIn: true));
    }
    // Main menu "Test Scene": same as a new game, but into the test scene. Uses no save slot.
    public void LoadTestScene(string scene)
    {
        if (isLoading) return;
        s_inGame = true;
        SetCursorFree(false);
        StartCoroutine(Transition(scene, testSpawnID, fadeOut: true, fadeIn: true));
    }

    public void LoadGame(int slot)
    {
        if (isLoading) return;
        StartCoroutine(LoadGameRoutine(slot));
    }

    IEnumerator LoadGameRoutine(int slot)
    {
        isLoading = true;
        yield return ScreenFade.Instance.FadeOut(fadeOutDuration);
        SetCursorFree(false);
        SaveSystem.Load(slot);   // reloads Bootstrap into the save
    }

    void SetCursorFree(bool free)
    {
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;
    }

    public void QuitToMainMenu()
    {
        if (isLoading) return;
        StartCoroutine(QuitToMainMenuRoutine());
    }

    IEnumerator QuitToMainMenuRoutine()
    {
        isLoading = true;
        SetPlayerInputActive(false);
        yield return ScreenFade.Instance.FadeOut(fadeOutDuration);

        s_inGame = false;
        s_forceMenu = true;
        SaveSystem.ResetSession();
        ReloadAll();
    }
    // Everything that should finish while the screen is still black
    IEnumerator PrepareScene()
    {
        if (!s_shadersReady && shaderList != null)
        {
            yield return null;   // lets the Loading text show first
            float started = Time.realtimeSinceStartup;
            shaderList.WarmUp();
            s_shadersReady = true;
            Debug.Log($"Shaders ready: {shaderList.variantCount} in {(Time.realtimeSinceStartup - started) * 1000f:F0} ms");
        }
        while (SpiderSurfaceMap.AnyBuilding) yield return null;
        for (int i = 0; i < 5; i++) yield return null;   // the first heavy frames
    }
}