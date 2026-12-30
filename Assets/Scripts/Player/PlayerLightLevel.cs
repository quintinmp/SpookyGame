using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Goes on the player, on the same object as the CharacterController.
// Works out how lit the player is: 0 = full dark, 1 = fully lit.
[RequireComponent(typeof(CharacterController))]
public class PlayerLightLevel : MonoBehaviour
{
    public static PlayerLightLevel Instance { get; private set; }

    [Header("Light amounts (compare with Raw in the debug text)")]
    [Tooltip("Raw light at or below this counts as level 0")]
    [SerializeField] private float darkAmount = 0.02f;
    [Tooltip("Raw light at or above this counts as level 1")]
    [SerializeField] private float brightAmount = 0.5f;
    [Tooltip("1 = no change. Lower lifts the middle, so the level drops off slower")]
    [Range(0.2f, 1f)]
    [SerializeField] private float curve = 0.45f;
    [Tooltip("The level never goes below this while the flashlight is on")]
    [Range(0f, 1f)]
    [SerializeField] private float flashlightLevel = 0.7f;

    [Header("Checking")]
    [Tooltip("Layers that block light completely")]
    [SerializeField] private LayerMask walls;
    [Tooltip("Layers that only dim light")]
    [SerializeField] private LayerMask props;
    [Tooltip("How much light is left behind a prop. 0 = none, 1 = all of it")]
    [Range(0f, 1f)]
    [SerializeField] private float behindProp = 0.4f;
    [Tooltip("Colliders this close to a light don't block it, so a lamp doesn't block itself")]
    [SerializeField] private float ignoreNearLight = 0.3f;
    [Tooltip("Seconds between checks")]
    [SerializeField] private float checkInterval = 0.1f;
    [Tooltip("Seconds between looking for newly spawned lights")]
    [SerializeField] private float findLightsInterval = 3f;

    [Tooltip("How fast the level moves to a new value, per second. Higher is snappier")]
    [SerializeField] private float changeSpeed = 4f;

    [Header("Debug")]
    [SerializeField] private bool showDebug = true;

    private const float DirectionalCheckDistance = 100f;

    private readonly List<Light> _lights = new List<Light>();
    private readonly List<Light> _roomLights = new List<Light>();   // _lights without the ones on enemies
    private Transform _ignore;
    private readonly Vector3[] _points = new Vector3[5];
    private CharacterController _controller;
    private float _nextCheck;
    private float _nextFind;
    private float _raw;
    private float _target;
    private string _brightest = "none";
    private GUIStyle _style;

    // 0 = full dark, 1 = fully lit
    public float Level { get; private set; }

    private void Awake()
    {
        Instance = this;
        _controller = GetComponent<CharacterController>();
    }

    private void OnEnable() => SceneManager.sceneLoaded += HandleSceneLoaded;
    private void OnDisable() => SceneManager.sceneLoaded -= HandleSceneLoaded;

    // Look for lights again on the next frame
    private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        _nextFind = 0f;
        _nextCheck = 0f;
    }

    private void Update()
    {
        if (Time.time >= _nextFind)
        {
            _nextFind = Time.time + findLightsInterval;
            FindLights();
        }

        if (Time.time >= _nextCheck)
        {
            _nextCheck = Time.time + checkInterval;
            Measure();
        }

        Level = Mathf.MoveTowards(Level, _target, changeSpeed * Time.deltaTime);
    }

    private void FindLights()
    {
        _lights.Clear();
        _roomLights.Clear();

        // Includes lights that are off, so they count as soon as they turn on
        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            // The player's own lights (flashlight, muzzle flash) point away, so they aren't measured here
            if (l.transform.IsChildOf(transform)) continue;

            _lights.Add(l);
            if (l.GetComponentInParent<EnemyHealth>(true) == null) _roomLights.Add(l);
        }
    }

    private void Measure()
    {
        // Middle, head, legs and both sides, following the crouch height
        Bounds body = _controller.bounds;
        Vector3 up = Vector3.up * (body.extents.y * 0.8f);
        Vector3 side = transform.right * (body.extents.x * 0.8f);
        _points[0] = body.center;
        _points[1] = body.center + up;
        _points[2] = body.center - up;
        _points[3] = body.center + side;
        _points[4] = body.center - side;

        _raw = 0f;
        float brightest = 0f;
        _brightest = "none";

        foreach (Light l in _lights)
        {
            if (l == null || !l.isActiveAndEnabled) continue;

            // Average over the body, so being half behind cover counts as half lit
            float amount = 0f;
            foreach (Vector3 point in _points)
                amount += LightAt(l, point);
            amount /= _points.Length;

            _raw += amount;
            if (amount > brightest)
            {
                brightest = amount;
                if (showDebug) _brightest = l.name;
            }
        }

        _target = ToLevel(_raw);

        if (FlashlightToggle.Instance != null && FlashlightToggle.Instance.IsOn)
            _target = Mathf.Max(_target, flashlightLevel);
    }

    private float ToLevel(float raw) => Mathf.Pow(Mathf.InverseLerp(darkAmount, brightAmount, raw), curve);

    // How lit any spot is by room lights, on the same 0 to 1 scale as Level.
    // Leaves out the flashlight and lights on enemies. ignore = whoever is asking, so its own body doesn't block light
    public float RoomLightAt(Vector3 point, Transform ignore)
    {
        _ignore = ignore;
        float raw = 0f;
        foreach (Light l in _roomLights)
            if (l != null && l.isActiveAndEnabled) raw += LightAt(l, point);
        _ignore = null;

        return ToLevel(raw);
    }

    // How much of this light reaches the point, using the same kind of falloff as URP
    private float LightAt(Light l, Vector3 point)
    {
        float amount = l.intensity * l.color.maxColorComponent;
        if (amount <= 0f) return 0f;

        if (l.type == LightType.Directional)
        {
            Vector3 from = point - l.transform.forward * DirectionalCheckDistance;
            return amount * LightLeft(from, point);
        }

        Vector3 lightPos = l.transform.position;
        Vector3 toPoint = point - lightPos;
        float sqrDistance = toPoint.sqrMagnitude;
        float sqrRange = l.range * l.range;
        if (sqrDistance >= sqrRange) return 0f;

        // Fades with distance and reaches zero at the light's range
        float ratio = sqrDistance / sqrRange;
        float fade = 1f - ratio * ratio;
        amount *= fade * fade / Mathf.Max(sqrDistance, 0.1f);

        if (l.type == LightType.Spot)
        {
            float cos = Vector3.Dot(l.transform.forward, toPoint.normalized);
            float outer = Mathf.Cos(l.spotAngle * 0.5f * Mathf.Deg2Rad);
            float inner = Mathf.Cos(l.innerSpotAngle * 0.5f * Mathf.Deg2Rad);
            float cone = Mathf.Clamp01((cos - outer) / Mathf.Max(inner - outer, 0.0001f));
            amount *= cone * cone;
        }

        if (amount <= 0f) return 0f;
        return amount * LightLeft(lightPos, point);
    }

    // 0 behind a wall, behindProp behind a prop, 1 with nothing in the way
    private float LightLeft(Vector3 from, Vector3 point)
    {
        if (IsHit(from, point, walls)) return 0f;
        return IsHit(from, point, props) ? behindProp : 1f;
    }

    private bool IsHit(Vector3 from, Vector3 point, LayerMask layers)
    {
        Vector3 toPoint = point - from;
        float distance = toPoint.magnitude;
        if (distance <= ignoreNearLight) return false;

        Vector3 dir = toPoint / distance;
        if (!Physics.Raycast(from + dir * ignoreNearLight, dir, out RaycastHit hit,
                distance - ignoreNearLight, layers, QueryTriggerInteraction.Ignore))
            return false;

        // Reaching the player, or whoever is asking, means nothing was in the way
        if (_ignore != null && hit.transform.IsChildOf(_ignore)) return false;
        return !hit.transform.IsChildOf(transform);
    }

    private void OnGUI()
    {
        if (!showDebug) return;

        if (_style == null)
            _style = new GUIStyle(GUI.skin.label) { fontSize = 22 };

        GUI.Label(new Rect(20f, 20f, 700f, 100f),
            $"Light level: {Level:F2}\nRaw: {_raw:F3}\nBrightest: {_brightest}", _style);
    }
}