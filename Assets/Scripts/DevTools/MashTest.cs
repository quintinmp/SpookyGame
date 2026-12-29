using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Prototype: mash the lit buttons to fill a meter that constantly drains
public class MashTest : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Image meter;

    [Header("Columns")]
    [SerializeField] private MashColumn left;
    [SerializeField] private MashColumn right;
    [SerializeField] private bool useLeft;
    [SerializeField] private bool useRight = true;
    [SerializeField] private bool swapHands;      // needs both on: only one hand lit at a time
    [SerializeField, Range(0f, 1f)] private float swapChance = 0.5f;
    [SerializeField] private bool overlapDrops;   // both hands: can both columns change at once?

    [Header("Mashing")]
    [SerializeField] private float pullPerPress = 0.01f;
    [SerializeField] private float drainPerSecond = 0.025f;
    [SerializeField] private float wrongPressSlip = 0.02f;

    [Header("Switching")]
    [SerializeField] private float minHold = 1.5f;
    [SerializeField] private float maxHold = 3.5f;
    [SerializeField] private float dropTime = 0.8f;
    [SerializeField] private float graceTime = 0.3f;

    private InputActionMap _map;
    private bool _swapping;
    private float _leftHold, _rightHold, _swapHold;
    private float _height;   // 0 = bottom, 1 = top. Will drive the hammer later
    private float _time;
    private int _leftPresses, _rightPresses, _wrong;

    private void OnEnable()
    {
        _map = playerInput.actions.FindActionMap("Mash", true);
        playerInput.DeactivateInput();   // gameplay off, same as dialogue
        _map.Enable();

        _swapping = swapHands && useLeft && useRight;
        right.Begin(_map, useRight);
        left.Begin(_map, useLeft && !_swapping);

        _leftHold = NewHold();
        _rightHold = NewHold();
        _swapHold = NewHold();
        ResetRun();
    }

    private void OnDisable()
    {
        _map?.Disable();
        if (playerInput != null) playerInput.ActivateInput();
    }

    private void Update()
    {
        if (_leftPresses + _rightPresses > 0) _time += Time.deltaTime;   // clock starts on the first press

        if (_swapping) TickSwap();
        else
        {
            TickHold(left, right, ref _leftHold);
            TickHold(right, left, ref _rightHold);
        }

        bool leftLanded = left.TickDrop(dropTime, graceTime);
        bool rightLanded = right.TickDrop(dropTime, graceTime);
        if (_swapping)
        {
            if (leftLanded && right.Lit) right.GoDark(graceTime);
            if (rightLanded && left.Lit) left.GoDark(graceTime);
        }

        int l = 0, r = 0, wrong = 0;
        left.ReadPresses(ref l, ref wrong);
        right.ReadPresses(ref r, ref wrong);
        _leftPresses += l;
        _rightPresses += r;
        _wrong += wrong;

        _height += (l + r) * pullPerPress - wrong * wrongPressSlip - drainPerSecond * Time.deltaTime;
        _height = Mathf.Clamp01(_height);
        meter.fillAmount = _height;

        if (_height >= 1f)
        {
            int total = _leftPresses + _rightPresses;
            Debug.Log($"[Mash] Full in {_time:F1}s, {total / _time:F1} per second (left {_leftPresses}, right {_rightPresses}), {_wrong} wrong");
            ResetRun();
        }
    }

    // Each lit column changes on its own timer
    private void TickHold(MashColumn column, MashColumn other, ref float hold)
    {
        if (!column.Lit || column.Dropping) return;
        hold -= Time.deltaTime;
        if (hold > 0f) return;
        if (!overlapDrops && other.Dropping) return;   // wait for the other one to land

        column.StartDrop();
        hold = NewHold();
    }

    // One shared timer: the next button lands in the same hand or the other one
    private void TickSwap()
    {
        if (left.Dropping || right.Dropping) return;
        _swapHold -= Time.deltaTime;
        if (_swapHold > 0f) return;

        MashColumn lit = left.Lit ? left : right;
        MashColumn dark = left.Lit ? right : left;
        (Random.value < swapChance ? dark : lit).StartDrop();
        _swapHold = NewHold();
    }

    private float NewHold() => Random.Range(minHold, maxHold);

    private void ResetRun()
    {
        _height = 0f;
        _time = 0f;
        _leftPresses = 0;
        _rightPresses = 0;
        _wrong = 0;
        meter.fillAmount = 0f;
    }
}