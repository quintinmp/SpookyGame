using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class DialogueLine
{
    public DialogueSpeaker speaker;   // empty = the main speaker
    [TextArea] public string text;
}

public class DialogueBox : MonoBehaviour
{
    public static DialogueBox Instance { get; private set; }

    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text label;
    [SerializeField] private GameObject continueGroup;   // Continue + image
    [SerializeField] private GameObject choiceGroup;     // Yes + image, No + image
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private float lettersPerSecond = 40f;

    [Header("Camera")]
    [SerializeField] private StarterAssets.FirstPersonController controller;
    [SerializeField] private float turnDuration = 0.5f;

    [Header("Voice")]
    [SerializeField] private AudioSource voiceSource;   // looping babble clip
    [SerializeField] private float voiceVolume = 0.8f;
    [SerializeField] private float voiceFade = 0.05f;   // very short, just stops clicks

    private InputActionMap _map;
    private InputAction _continue, _yes, _no;
    private Coroutine _turn;
    private bool _typing;
    private AudioClip _defaultVoice;
    private DialogueSpeaker _speaker;
    private readonly List<DialogueSpeaker> _cast = new List<DialogueSpeaker>();   // everyone in this conversation

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        Instance = this;
        if (voiceSource != null) _defaultVoice = voiceSource.clip;
        HidePrompts();
        panel.SetActive(false);
    }

    // Lines play in order, then the main speaker asks the question. No question = just talking.
    public void Show(DialogueSpeaker main, DialogueLine[] lines, string question = null, Action onYes = null, Action onNo = null)
    {
        if (!IsOpen) StartCoroutine(Run(main, lines, question, onYes, onNo));
    }

    private IEnumerator Run(DialogueSpeaker main, DialogueLine[] lines, string question, Action onYes, Action onNo)
    {
        IsOpen = true;

        if (_map == null)
        {
            _map = playerInput.actions.FindActionMap("Dialogue", true);
            _continue = _map.FindAction("Continue", true);
            _yes = _map.FindAction("Yes", true);
            _no = _map.FindAction("No", true);
        }

        playerInput.DeactivateInput();   // gameplay off
        _map.Enable();
        panel.SetActive(true);
        HUDState.Hidden = true;
        controller.LookLocked = true;

        AddToCast(main);
        foreach (DialogueLine line in lines) AddToCast(line.speaker);
        foreach (DialogueSpeaker s in main.Audience) AddToCast(s);

        foreach (DialogueLine line in lines)
        {
            SetSpeaker(line.speaker != null ? line.speaker : main);
            yield return TypeOut(line.text);
            continueGroup.SetActive(true);
            while (!_continue.WasPressedThisFrame()) yield return null;
        }

        Action result = null;
        if (!string.IsNullOrEmpty(question))
        {
            SetSpeaker(main);
            yield return TypeOut(question);
            choiceGroup.SetActive(true);
            while (!_yes.WasPressedThisFrame() && !_no.WasPressedThisFrame()) yield return null;
            result = _yes.WasPressedThisFrame() ? onYes : onNo;
        }

        HidePrompts();
        panel.SetActive(false);
        _map.Disable();
        yield return null;   // the closing press doesn't reach gameplay

        if (_turn != null) { StopCoroutine(_turn); _turn = null; }
        controller.LookLocked = false;
        HUDState.Hidden = false;
        foreach (DialogueSpeaker s in _cast)
        {
            s.LookAt(null);
            if (s.Npc != null) s.Npc.EndDialogue();
        }
        _cast.Clear();
        _speaker = null;

        playerInput.ActivateInput();
        IsOpen = false;
        result?.Invoke();
    }

    // Types the line, Continue finishes it early
    private IEnumerator TypeOut(string text)
    {
        HidePrompts();
        label.text = text;
        label.maxVisibleCharacters = 0;
        label.ForceMeshUpdate();
        int total = label.textInfo.characterCount;
        yield return null;   // the last press doesn't skip this line

        SetTyping(true);
        float shown = 0f;
        while (shown < total && !_continue.WasPressedThisFrame())
        {
            shown += lettersPerSecond * Time.deltaTime;
            label.maxVisibleCharacters = Mathf.FloorToInt(shown);
            yield return null;
        }
        SetTyping(false);

        label.maxVisibleCharacters = int.MaxValue;
        yield return null;   // the skip press doesn't also continue
    }

    private void HidePrompts()
    {
        continueGroup.SetActive(false);
        choiceGroup.SetActive(false);
    }

    // ---------- Speakers ----------

    private void AddToCast(DialogueSpeaker speaker)
    {
        if (speaker == null || !speaker.isActiveAndEnabled || _cast.Contains(speaker)) return;
        _cast.Add(speaker);
        if (speaker.Npc != null) speaker.Npc.BeginDialogue();
    }

    private void SetSpeaker(DialogueSpeaker speaker)
    {
        if (speaker == null || speaker == _speaker) return;
        _speaker = speaker;
        LookAt(speaker.LookTarget);
        StartVoice(speaker);

        // the talker looks at the player, everyone else looks at the talker
        foreach (DialogueSpeaker s in _cast)
            s.LookAt(s == speaker ? null : speaker.LookTarget);
    }

    private void SetTyping(bool on)
    {
        _typing = on;
        if (_speaker != null && _speaker.Npc != null) _speaker.Npc.Talking = on;
    }

    // ---------- Camera ----------

    private void LookAt(Transform target)
    {
        if (target == null) return;
        if (_turn != null) StopCoroutine(_turn);
        _turn = StartCoroutine(TurnToward(target.position));
    }

    private IEnumerator TurnToward(Vector3 point)
    {
        Vector3 dir = point - controller.CinemachineCameraTarget.transform.position;
        float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float targetPitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;   // positive = down

        float startYaw = controller.transform.eulerAngles.y;
        float startPitch = controller.Pitch;

        float elapsed = 0f;
        while (elapsed < turnDuration)
        {
            elapsed += Time.deltaTime;
            float k = Mathf.SmoothStep(0f, 1f, elapsed / turnDuration);
            controller.SetLook(Mathf.LerpAngle(startYaw, targetYaw, k), Mathf.Lerp(startPitch, targetPitch, k));
            yield return null;
        }
        _turn = null;
    }

    // ---------- Voice ----------

    private void StartVoice(DialogueSpeaker speaker)
    {
        if (voiceSource == null) return;
        voiceSource.Stop();
        voiceSource.clip = speaker.Voice != null ? speaker.Voice : _defaultVoice;
        if (voiceSource.clip == null) return;

        voiceSource.pitch = speaker.VoicePitch;
        voiceSource.volume = 0f;
        voiceSource.Play();
        voiceSource.time = UnityEngine.Random.Range(0f, voiceSource.clip.length * 0.99f);
    }

    private void Update()
    {
        if (voiceSource == null || !voiceSource.isPlaying) return;

        float target = _typing ? voiceVolume : 0f;
        voiceSource.volume = Mathf.MoveTowards(voiceSource.volume, target, voiceVolume * Time.deltaTime / voiceFade);

        if (!IsOpen && voiceSource.volume <= 0f) voiceSource.Stop();
    }
}