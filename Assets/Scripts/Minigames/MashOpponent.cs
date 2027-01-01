using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

// The NPC's side of the race: climbs on his own, catches and uses power-ups
public class MashOpponent : MonoBehaviour
{
    [SerializeField] private Image meter;
    [SerializeField] private Image heldIcon;
    [SerializeField] private MashPowerUps powerUps;   // for the icons

    [Header("Climbing")]
    [SerializeField] private float climbTime = 50f;   // seconds to the top if nothing happens
    [SerializeField] private float minPace = 0.5f;    // speed varies between these
    [SerializeField] private float maxPace = 1.5f;

    [Header("Power-ups")]
    [SerializeField, Range(0f, 1f)] private float catchChance = 0.6f;
    [SerializeField] private float minKeep = 1f;      // how long he holds one before the windup
    [SerializeField] private float maxKeep = 4f;
    [SerializeField] private float windupTime = 1f;
    [SerializeField] private float boostTime = 4f;
    [SerializeField] private float boostPull = 1.75f;

    [Header("Getting hit")]
    [SerializeField] private float skullTime = 2.5f;
    [SerializeField] private float skullDrop = 0.08f;
    [SerializeField] private float greaseTime = 4f;
    [SerializeField] private float greaseDrain = 0.04f;

    public float Height { get; private set; }

    private PowerUp _held;
    private float _pace, _paceTimer, _useTimer, _boost, _stun, _grease;

    public void Begin()
    {
        Height = 0f;
        _paceTimer = _boost = _stun = _grease = 0f;
        Hold(PowerUp.None);
        meter.fillAmount = 0f;
    }

    // Called when a falling power-up reaches the ring
    public void TryCatch(PowerUp p)
    {
        if (_held != PowerUp.None || _stun > 0f || Random.value > catchChance) return;
        Hold(p);
        _useTimer = Random.Range(minKeep, maxKeep) + windupTime;
    }

    public void Hit(PowerUp p)
    {
        if (p == PowerUp.Skull) { _stun = skullTime; Height -= skullDrop; }
        else if (p == PowerUp.Grease) _grease = greaseTime;
    }

    // Returns an attack used this frame, or None
    public PowerUp Tick()
    {
        float dt = Time.deltaTime;
        _boost -= dt;
        _stun -= dt;
        _grease -= dt;

        _paceTimer -= dt;
        if (_paceTimer <= 0f)
        {
            _pace = Random.Range(minPace, maxPace);
            _paceTimer = Random.Range(1f, 2.5f);
        }

        float climb = _stun > 0f ? 0f : _pace / climbTime;
        if (_boost > 0f) climb *= boostPull;
        if (_grease > 0f) climb -= greaseDrain;
        Height = Mathf.Clamp01(Height + climb * dt);

        meter.fillAmount = Height;
        meter.color = _stun > 0f ? Color.magenta : _grease > 0f ? Color.green : _boost > 0f ? Color.yellow : Color.white;

        if (_held == PowerUp.None || _stun > 0f) return PowerUp.None;   // a skull stalls his attack

        _useTimer -= dt;
        if (_useTimer < windupTime)
            heldIcon.transform.localScale = Vector3.one * (1f + Mathf.PingPong(Time.time * 3f, 0.4f));
        if (_useTimer > 0f) return PowerUp.None;

        PowerUp used = _held;
        Hold(PowerUp.None);
        if (used != PowerUp.Boost) return used;
        _boost = boostTime;
        return PowerUp.None;
    }

    private void Hold(PowerUp p)
    {
        _held = p;
        heldIcon.gameObject.SetActive(p != PowerUp.None);
        heldIcon.transform.localScale = Vector3.one;
        if (p != PowerUp.None) heldIcon.sprite = powerUps.Icon(p);
    }
    public void SetDifficulty(float climb, float chance)
    {
        climbTime = climb;
        catchChance = chance;
    }
}