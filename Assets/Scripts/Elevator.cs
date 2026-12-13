using System.Collections;
using UnityEngine;

public class Elevator : MonoBehaviour
{
    [SerializeField] private SlidingDoor door;
    [SerializeField] private GameObject elevatorBody;   // model, doors, buttons, colliders

    [Header("Audio")]
    [SerializeField] private AudioSource elevatorSource;
    [SerializeField] private AudioClip elevatorHum;
    [SerializeField] private AudioClip arrivalSound;
    [SerializeField] private float arrivalSoundVolume = .5f;
    [SerializeField] private AudioSource musicSource;   // looping 3D music, Play On Awake OFF

    [Header("Timing")]
    [SerializeField] private float rideTime = 2.5f;
    [SerializeField] private float arrivalPause = 1.5f;

    [Header("Active Button FX")]
    [SerializeField] private ElevatorButton[] buttons;

    private bool _busy;
    private bool _present;
    private string _currentFloor;

    public bool IsBusy => _busy;
    public bool IsPresent => _present;

    public bool IsPowered =>
        GameStateManager.Instance == null || GameStateManager.Instance.ElevatorPowered;

    public bool IsFloorUnlocked(string scene) =>
        GameStateManager.Instance == null || GameStateManager.Instance.IsFloorUnlocked(scene);

    // Dormant until a scene says it has the elevator
    void Awake() => SetPresent(false, null);

    void Start()
    {
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.ElevatorPowerChanged += OnPowerChanged;
        UpdateMusic();
    }

    void OnDestroy()
    {
        if (GameStateManager.Instance != null)
            GameStateManager.Instance.ElevatorPowerChanged -= OnPowerChanged;
    }

    // Called by BootstrapLoader after a plain scene load (not during rides)
    public void SetPresent(bool present, string scene)
    {
        _present = present;
        elevatorBody.SetActive(present);

        if (present)
        {
            _currentFloor = scene;
            RefreshButtons(scene);
        }
        else
        {
            StopAllCoroutines();
            _busy = false;
            if (elevatorSource != null) elevatorSource.Stop();
        }

        UpdateMusic();
    }

    void OnPowerChanged(bool powered) => UpdateMusic();

    void UpdateMusic()
    {
        if (musicSource == null) return;
        bool shouldPlay = _present && IsPowered;
        if (shouldPlay && !musicSource.isPlaying) musicSource.Play();
        else if (!shouldPlay && musicSource.isPlaying) musicSource.Stop();
    }

    // Called by a floor button
    public void GoToFloor(string scene)
    {
        if (_busy || !_present) return;
        if (scene == _currentFloor) return;
        if (!IsFloorUnlocked(scene)) return;
        StartCoroutine(Ride(scene));
    }

    private IEnumerator Ride(string scene)
    {
        _busy = true;
        if (door.IsOpen) door.Close();
        StartHum();

        yield return new WaitForSeconds(rideTime);

        // Swap floor behind closed doors; wait for it so doors never open onto nothing
        Coroutine load = BootstrapLoader.Instance.SwapScene(scene);
        if (load == null)
        {
            Debug.LogWarning($"Elevator: couldn't load '{scene}', staying on '{_currentFloor}'");
            yield return Arrive();
            _busy = false;
            yield break;
        }
        yield return load;

        yield return Arrive();
        _currentFloor = scene;
        RefreshButtons(scene);
        _busy = false;
    }

    private IEnumerator Arrive()
    {
        elevatorSource.Stop();
        if (arrivalSound != null) elevatorSource.PlayOneShot(arrivalSound, arrivalSoundVolume);
        yield return new WaitForSeconds(arrivalPause);
        door.Open();
    }

    private void StartHum()
    {
        if (elevatorHum == null) return;
        elevatorSource.clip = elevatorHum;
        elevatorSource.loop = true;
        elevatorSource.Play();
    }

    private void RefreshButtons(string currentScene)
    {
        foreach (var b in buttons)
            b.SetLit(b.TargetScene == currentScene);
    }
}