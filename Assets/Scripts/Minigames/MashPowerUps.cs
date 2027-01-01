using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public enum PowerUp { None, Skull, Grease, Boost }

// Power-ups fall toward a ring. Trigger on the ring = catch it, trigger while holding one = use it
public class MashPowerUps : MonoBehaviour
{
    [SerializeField] private string actionName = "Power";

    [Header("UI")]
    [SerializeField] private RectTransform top;    // where they start
    [SerializeField] private RectTransform ring;   // where to catch them
    [SerializeField] private Image falling;
    [SerializeField] private GameObject heldGroup; // held icon + trigger image
    [SerializeField] private Image heldIcon;

    [Header("Icons")]
    [SerializeField] private Sprite skull;
    [SerializeField] private Sprite grease;
    [SerializeField] private Sprite boost;

    [Header("Timing")]
    [SerializeField] private float gap = 5f;            // seconds between drops
    [SerializeField] private float fallTime = 1.2f;     // top to ring
    [SerializeField] private float catchWindow = 0.15f; // seconds early or late that still counts

    private readonly List<PowerUp> _bag = new();
    private InputAction _action;
    private PowerUp _falling, _held;
    private float _wait, _fall;
    public event System.Action<PowerUp> DropEnded;   // reached the ring, or the player grabbed at it

    public void Begin(InputActionMap map)
    {
        _action = map.FindAction(actionName, true);
        _bag.Clear();
        Hold(PowerUp.None);
        EndDrop();
    }

    // Returns the power-up used this frame, or None
    public PowerUp Tick()
    {
        TickDrop();
        if (!_action.WasPressedThisFrame()) return PowerUp.None;

        if (_held != PowerUp.None)
        {
            PowerUp used = _held;
            Hold(PowerUp.None);
            return used;
        }

        if (_falling != PowerUp.None)
        {
            if (Mathf.Abs(_fall - fallTime) <= catchWindow) Hold(_falling);
            EndDrop();   // caught or mistimed, it's gone either way
        }
        return PowerUp.None;
    }

    private void TickDrop()
    {
        if (_falling == PowerUp.None)
        {
            _wait -= Time.deltaTime;
            if (_wait > 0f) return;

            _falling = Draw();
            _fall = 0f;
            falling.sprite = Icon(_falling);
            falling.gameObject.SetActive(true);
        }

        _fall += Time.deltaTime;
        falling.transform.position = Vector3.LerpUnclamped(top.position, ring.position, _fall / fallTime);
        if (_fall > fallTime + catchWindow) EndDrop();   // missed
    }

    private void EndDrop()
    {
        if (_falling != PowerUp.None) DropEnded?.Invoke(_falling);
        _falling = PowerUp.None;
        _wait = gap;
        falling.gameObject.SetActive(false);
    }

    private void Hold(PowerUp p)
    {
        _held = p;
        heldGroup.SetActive(p != PowerUp.None);
        if (p != PowerUp.None) heldIcon.sprite = Icon(p);
    }

    // All three come up once before any repeats
    private PowerUp Draw()
    {
        if (_bag.Count == 0) _bag.AddRange(new[] { PowerUp.Skull, PowerUp.Grease, PowerUp.Boost });
        int i = Random.Range(0, _bag.Count);
        PowerUp p = _bag[i];
        _bag.RemoveAt(i);
        return p;
    }

    public Sprite Icon(PowerUp p) => p == PowerUp.Skull ? skull : p == PowerUp.Grease ? grease : boost;
}