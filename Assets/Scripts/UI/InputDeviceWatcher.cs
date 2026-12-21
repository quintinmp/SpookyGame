using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Tracks the last device used and looks up the button image for any action on it
public class InputDeviceWatcher : MonoBehaviour
{
    public static InputDeviceWatcher Instance { get; private set; }

    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private GlyphDatabase database;
    [SerializeField] private bool logMissing = true;

    public GlyphDevice Current { get; private set; } = GlyphDevice.KeyboardMouse;
    public event Action Changed;

    private Gamepad lastGamepad;

    void Awake() => Instance = this;

    void OnEnable() => InputSystem.onActionChange += OnActionChange;
    void OnDisable() => InputSystem.onActionChange -= OnActionChange;

    void OnActionChange(object obj, InputActionChange change)
    {
        if (change != InputActionChange.ActionPerformed) return;
        if (obj is not InputAction action || action.activeControl == null) return;

        InputDevice device = action.activeControl.device;
        GlyphDevice next = Current;

        if (device is Gamepad pad)
        {
            lastGamepad = pad;
            next = GlyphDevice.Xbox;   // any gamepad uses Xbox images for now
        }
        else if (device is Keyboard || device is Mouse)
        {
            next = GlyphDevice.KeyboardMouse;
        }

        if (next != Current)
        {
            Current = next;
            Changed?.Invoke();
        }
    }

    // Button image for this action on the current device, or null
    public Sprite GetSprite(string actionName)
    {
        InputAction action = playerInput.actions.FindAction(actionName);
        if (action == null)
        {
            if (logMissing) Debug.LogWarning($"[Glyph] No action named '{actionName}'");
            return null;
        }

        foreach (InputBinding binding in action.bindings)
        {
            if (binding.isComposite) continue;

            foreach (InputDevice device in CurrentDevices())
            {
                InputControl control = InputControlPath.TryFindControl(device, binding.effectivePath);
                if (control == null) continue;

                string name = control.path.Substring(device.path.Length + 1);   // "/XInput.../buttonWest" -> "buttonWest"
                Sprite sprite = database.Get(Current, name);
                if (sprite != null) return sprite;

                if (logMissing) Debug.LogWarning($"[Glyph] No {Current} image for control '{name}' (action '{actionName}')");
            }
        }
        return null;
    }

    IEnumerable<InputDevice> CurrentDevices()
    {
        if (Current == GlyphDevice.Xbox)
        {
            Gamepad pad = lastGamepad ?? Gamepad.current;
            if (pad != null) yield return pad;
        }
        else
        {
            if (Keyboard.current != null) yield return Keyboard.current;
            if (Mouse.current != null) yield return Mouse.current;
        }
    }
}