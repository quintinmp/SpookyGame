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

    [Header("Opponent")]
    [SerializeField] private MashOpponent opponent;
    [SerializeField] private int skullsPerAttack = 2;
    [SerializeField] private float skullSpacing = 1.5f;
    [SerializeField] private float greaseTime = 4f;
    [SerializeField] private float greaseDrain = 0.04f;

    [Header("Power-ups")]
    [SerializeField] private MashPowerUps powerUps;
    [SerializeField] private float boostTime = 4f;
    [SerializeField] private float boostPull = 1.75f;   // pull multiplier while boosted


    [Header("Skulls")]
    [SerializeField] private bool testSkulls;   // random skulls until the opponent exists
    [SerializeField] private float minSkullGap = 4f;
    [SerializeField] private float maxSkullGap = 7f;
    [SerializeField] private float skullHold = 1.2f;
    [SerializeField] private float skullSlip = 0.06f;

    [Header("UI")]
    [SerializeField] private CanvasGroup ui;
    private bool _running;

    private InputActionMap _map;
    private bool _swapping;
    private float _leftHold, _rightHold, _swapHold;
    private float _height;   // 0 = bottom, 1 = top. Will drive the hammer later
    private float _time;
    private int _leftPresses, _rightPresses, _wrong;
    private float _skullTimer;
    private int _skullHits;
    private float _boost;
    private float _grease, _skullWait;
    private int _skullsQueued;
    private bool _skullLeft;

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

        _skullTimer = Random.Range(minSkullGap, maxSkullGap);
        powerUps.DropEnded += opponent.TryCatch;

        _running = false;
        ui.alpha = 0f;
    }

    private void OnDisable()
    {
        _map?.Disable();
        powerUps.DropEnded -= opponent.TryCatch;
        if (playerInput != null) playerInput.ActivateInput();
        PlayerHeight = OpponentHeight = 0f;
    }

    private void Update()
    {
        if (!_running) return;
        if (_leftPresses + _rightPresses > 0) _time += Time.deltaTime;   // clock starts on the first press

        if (_swapping) TickSwap();
        else
        {
            TickHold(left, right, ref _leftHold);
            TickHold(right, left, ref _rightHold);
            TickSkulls();
        }

        bool leftLanded = left.TickDrop(dropTime, graceTime);
        bool rightLanded = right.TickDrop(dropTime, graceTime);
        if (_swapping)
        {
            if (leftLanded && right.Lit) right.GoDark(graceTime);
            if (rightLanded && left.Lit) left.GoDark(graceTime);
        }

        int l = 0, r = 0, wrong = 0, skullHits = 0;
        left.ReadPresses(ref l, ref wrong, ref skullHits);
        right.ReadPresses(ref r, ref wrong, ref skullHits);
        _leftPresses += l;
        _rightPresses += r;
        _wrong += wrong;
        _skullHits += skullHits;

        _boost -= Time.deltaTime;
        _grease -= Time.deltaTime;

        PowerUp used = powerUps.Tick();
        if (used == PowerUp.Boost) _boost = boostTime;
        else if (used != PowerUp.None) opponent.Hit(used);

        if (_time > 0f)   // he starts when you do
        {
            PowerUp attack = opponent.Tick();
            if (attack == PowerUp.Skull) QueueSkulls(skullsPerAttack);
            else if (attack == PowerUp.Grease) _grease = greaseTime;
        }

        float pull = _boost > 0f ? pullPerPress * boostPull : pullPerPress;
        float drain = _grease > 0f ? drainPerSecond + greaseDrain : drainPerSecond;
        meter.color = _grease > 0f ? Color.green : _boost > 0f ? Color.yellow : Color.white;   // placeholder tells

        _height += (l + r) * pull - wrong * wrongPressSlip - skullHits * skullSlip - drain * Time.deltaTime;
        _height = Mathf.Clamp01(_height);
        meter.fillAmount = _height;

        if (_height >= 1f || opponent.Height >= 1f)
        {
            int total = _leftPresses + _rightPresses;
            string result = _height >= 1f ? "WIN" : "LOSE";
            Debug.Log($"[Mash] {result} in {_time:F1}s, you {_height:P0}, him {opponent.Height:P0}, {total / _time:F1} per second, {_wrong} wrong, {_skullHits} skull hits");
            bool playerWon = _height >= 1f;
            _running = false;
            ui.alpha = 0f;

            // the winner's hammer rests at the bottom after its slam, the loser's stays where it was
            PlayerHeight = playerWon ? 0f : _height;
            OpponentHeight = playerWon ? opponent.Height : 0f;
            RaceEnded?.Invoke(playerWon);
            return;
        }

        PlayerHeight = _height;
        OpponentHeight = opponent.Height;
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
        _skullHits = 0;
    }
    private void TickSkulls()
    {
        if (testSkulls)
        {
            _skullTimer -= Time.deltaTime;
            if (_skullTimer <= 0f)
            {
                QueueSkulls(1);
                _skullTimer = Random.Range(minSkullGap, maxSkullGap);
            }
        }

        _skullWait -= Time.deltaTime;
        if (_skullsQueued == 0 || _skullWait > 0f) return;

        bool sent = _skullLeft ? SendSkull(left, ref _leftHold) : SendSkull(right, ref _rightHold);
        if (!sent) return;   // column busy, try again next frame

        _skullsQueued--;
        _skullLeft = !_skullLeft;   // the next one hits the other hand
        _skullWait = skullSpacing;
    }

    private void QueueSkulls(int count)
    {
        if (_skullsQueued == 0) _skullLeft = Random.value < 0.5f;
        _skullsQueued += count;
    }

    public void Prepare(MashStage stage)
    {
        minHold = stage.minHold;
        maxHold = stage.maxHold;
        dropTime = stage.dropTime;
        opponent.SetDifficulty(stage.climbTime, stage.catchChance);
        _leftHold = NewHold();
        _rightHold = NewHold();
        powerUps.Begin(_map);
        opponent.Begin();
        _boost = _grease = _skullWait = 0f;
        _skullsQueued = 0;
        ResetRun();
        _running = false;
        ui.alpha = 1f;
    }

    private bool SendSkull(MashColumn column, ref float hold)
    {
        if (!column.Lit || column.Dropping || column.OnSkull) return false;
        column.StartDrop(true);
        hold = skullHold;   // how long it sits before the next button drops
        return true;
    }
    public static float PlayerHeight { get; private set; }
    public static float OpponentHeight { get; private set; }
    public static event System.Action<bool> RaceEnded;   // true = player won
    public void Go() => _running = true;


}