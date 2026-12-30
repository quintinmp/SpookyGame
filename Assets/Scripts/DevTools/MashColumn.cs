using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

// One column of the mash game: the button to mash, and the next one dropping in
public class MashColumn : MonoBehaviour
{
    [Serializable]
    private class MashButton
    {
        public string action;
        public Color color = Color.white;
        public Sprite sprite;   // optional, empty = use the GlyphDatabase image
    }

    [Serializable]
    private class Block
    {
        public Image fill;     // column-sized background
        public Image button;   // button image, child of fill
    }

    [SerializeField] private Block current;
    [SerializeField] private Block incoming;
    [SerializeField] private MashButton[] buttons;

    [Header("Skull")]
    [SerializeField] private Color skullColor = Color.black;
    [SerializeField] private Sprite skullSprite;



    public bool Lit => _active != None;
    public bool Dropping => _next != None;
    public bool OnSkull => _active == Skull;

    private InputAction[] _actions;
    private int _active = -1, _next = -1, _previous = -1;   // indexes into buttons, -1 = none
    private float _drop, _grace;
    private const int None = -1, Skull = -2;

    private void OnEnable() => InputDeviceWatcher.Instance.Changed += Refresh;

    private void OnDisable()
    {
        if (InputDeviceWatcher.Instance != null) InputDeviceWatcher.Instance.Changed -= Refresh;
    }

    public void Begin(InputActionMap map, bool lit)
    {
        _actions = new InputAction[buttons.Length];
        for (int i = 0; i < buttons.Length; i++)
            _actions[i] = map.FindAction(buttons[i].action, true);

        _active = lit ? Random.Range(0, buttons.Length) : -1;
        _next = -1;
        _previous = -1;
        _grace = 0f;
        Refresh();
    }

    public void StartDrop(bool skull = false)
    {
        if (Dropping) return;

        if (skull) _next = Skull;
        else if (_active >= 0) _next = (_active + Random.Range(1, buttons.Length)) % buttons.Length;   // never the same twice
        else _next = Random.Range(0, buttons.Length);

        _drop = 0f;
        PlaceIncoming(0f);
        Refresh();
    }

    // True on the frame the new button lands
    public bool TickDrop(float dropTime, float graceTime)
    {
        _grace -= Time.deltaTime;
        if (!Dropping) return false;

        _drop += Time.deltaTime / dropTime;
        float t = Mathf.Clamp01(_drop);
        PlaceIncoming(t);
        if (t < 1f) return false;

        _previous = _active;
        _active = _next;
        _next = -1;
        _grace = graceTime;
        Refresh();
        return true;
    }

    public void GoDark(float graceTime)
    {
        _previous = _active;
        _active = -1;
        _grace = graceTime;
        Refresh();
    }

    public void ReadPresses(ref int correct, ref int wrong, ref int skullHits)
    {
        for (int i = 0; i < _actions.Length; i++)
        {
            if (!_actions[i].WasPressedThisFrame()) continue;

            if (i == _active) correct++;
            else if (i == _previous && _grace > 0f) { }   // leftover mashing after a switch
            else if (OnSkull) skullHits++;                // hands off until the next button lands
            else if (i == _next) { }                      // early on the incoming button: no penalty
            else wrong++;
        }
    }

    private void PlaceIncoming(float t)
    {
        float height = ((RectTransform)transform).rect.height;
        incoming.fill.rectTransform.anchoredPosition = new Vector2(0f, height * (1f - t * t));   // starts slow, slams
    }

    private void Refresh()
    {
        Paint(current, _active);
        Paint(incoming, _next);
    }

    private void Paint(Block block, int index)
    {
        block.fill.gameObject.SetActive(index != None);
        if (index == None) return;

        if (index == Skull)
        {
            block.fill.color = skullColor;
            block.button.sprite = skullSprite;
        }
        else
        {
            MashButton b = buttons[index];
            block.fill.color = b.color;
            block.button.sprite = b.sprite != null ? b.sprite : InputDeviceWatcher.Instance.GetSprite("Mash/" + b.action);
        }
        block.button.enabled = block.button.sprite != null;
    }
}