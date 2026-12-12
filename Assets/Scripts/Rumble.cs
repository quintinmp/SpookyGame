using UnityEngine;
using UnityEngine.InputSystem;

[System.Serializable]
public struct RumblePulse
{
    [Range(0f, 1f)] public float low;    // heavy motor
    [Range(0f, 1f)] public float high;   // sharp motor
    public float duration;

    public RumblePulse(float low, float high, float duration)
    {
        this.low = low;
        this.high = high;
        this.duration = duration;
    }
}

public class Rumble : MonoBehaviour
{
    public static Rumble Instance { get; private set; }

    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private bool rumbleEnabled = true;           // options menu later
    [SerializeField, Range(0f, 1f)] private float intensity = 1f;

    private float _low;
    private float _high;
    private float _endTime;

    private void Awake()
    {
        Instance = this;
    }

    public void Play(RumblePulse pulse)
    {
        if (!rumbleEnabled || pulse.duration <= 0f) return;

        // Overlapping pulses: keep the strongest, run until the latest ends
        if (Time.unscaledTime >= _endTime) { _low = 0f; _high = 0f; }
        _low = Mathf.Max(_low, pulse.low * intensity);
        _high = Mathf.Max(_high, pulse.high * intensity);
        _endTime = Mathf.Max(_endTime, Time.unscaledTime + pulse.duration);

        SetMotors(_low, _high);
    }

    private void Update()
    {
        if (_endTime > 0f && Time.unscaledTime >= _endTime)
        {
            _endTime = 0f;
            _low = 0f;
            _high = 0f;
            SetMotors(0f, 0f);
        }
    }

    private void SetMotors(float low, float high)
    {
        foreach (InputDevice device in playerInput.devices)
        {
            if (device is Gamepad pad)
            {
                pad.SetMotorSpeeds(low, high);
                return;
            }
        }
    }

    // Never leave the motors running
    private void OnDisable() => SetMotors(0f, 0f);
    private void OnApplicationFocus(bool focus) { if (!focus) SetMotors(0f, 0f); }
}