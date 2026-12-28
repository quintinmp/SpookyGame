using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

public class DialogueBox : MonoBehaviour
{
    public static DialogueBox Instance { get; private set; }

    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text label;
    [SerializeField] private GameObject continueGroup;   // Continue + image
    [SerializeField] private GameObject choiceGroup;     // Yes + image, No + image
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private float lettersPerSecond = 40f;
    [SerializeField] private StarterAssets.FirstPersonController controller;
    [SerializeField] private float turnDuration = 0.5f;

    private InputActionMap _map;
    private InputAction _continue, _yes, _no;
    private Coroutine _turn;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        Instance = this;
        HidePrompts();
        panel.SetActive(false);
    }

    // Lines play in order, then the question. No question = just talking.
    public void Show(Transform lookAt, string[] lines, string question = null, Action onYes = null, Action onNo = null)
    {
        if (!IsOpen) StartCoroutine(Run(lookAt, lines, question, onYes, onNo));
    }

    private IEnumerator Run(Transform lookAt, string[] lines, string question, Action onYes, Action onNo)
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

        controller.LookLocked = true;
        LookAt(lookAt);

        foreach (string line in lines)
        {
            yield return TypeOut(line);
            continueGroup.SetActive(true);
            while (!_continue.WasPressedThisFrame()) yield return null;
        }

        Action result = null;
        if (!string.IsNullOrEmpty(question))
        {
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

        float shown = 0f;
        while (shown < total && !_continue.WasPressedThisFrame())
        {
            shown += lettersPerSecond * Time.deltaTime;
            label.maxVisibleCharacters = Mathf.FloorToInt(shown);
            yield return null;
        }

        label.maxVisibleCharacters = int.MaxValue;
        yield return null;   // the skip press doesn't also continue
    }

    private void HidePrompts()
    {
        continueGroup.SetActive(false);
        choiceGroup.SetActive(false);
    }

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
}