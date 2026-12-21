using System.Collections.Generic;
using UnityEngine;

// Draws a marker over every interactable in range and in view. The one PlayerInteract
// has focused shows the button image + prompt word instead of the dot.
// Put under the GameplayHUD root so menus / HUDState hide it with everything else.
public class InteractMarkers : MonoBehaviour
{
    [SerializeField] private PlayerInteract playerInteract;
    [SerializeField] private RectTransform container;         // full-screen rect the markers sit in
    [SerializeField] private InteractMarker markerPrefab;

    [Header("Detection")]
    [SerializeField] private float markerRange = 6f;
    [Tooltip("Layers that hide a marker when they're between the camera and the object")]
    [SerializeField] private LayerMask blockers;
    [SerializeField] private float scanInterval = 0.15f;

    [SerializeField] private float fadeSpeed = 8f;

    private readonly Collider[] _hits = new Collider[64];
    private readonly HashSet<Collider> _inRange = new HashSet<Collider>();
    private readonly Dictionary<Collider, InteractMarker> _active = new Dictionary<Collider, InteractMarker>();
    private readonly Stack<InteractMarker> _pool = new Stack<InteractMarker>();
    private readonly List<Collider> _remove = new List<Collider>();

    private Camera _uiCamera;   // null for Screen Space Overlay
    private float _scanTimer;

    private void Start()
    {
        Canvas canvas = container.GetComponentInParent<Canvas>();
        _uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
    }

    private void LateUpdate()
    {
        Camera cam = playerInteract.Camera;
        Vector3 camPos = cam.transform.position;
        float step = fadeSpeed * Time.unscaledDeltaTime;

        _scanTimer -= Time.unscaledDeltaTime;
        if (_scanTimer <= 0f)
        {
            _scanTimer = scanInterval;
            Scan(camPos);
        }

        // Focused object always gets a marker, even between scans
        Collider focusedCol = playerInteract.FocusedCollider;
        if (focusedCol != null && !_active.ContainsKey(focusedCol))
            _active[focusedCol] = Get(focusedCol, playerInteract.Focused);

        Sprite buttonSprite = InputDeviceWatcher.Instance != null ? InputDeviceWatcher.Instance.GetSprite("Interact") : null;

        foreach (KeyValuePair<Collider, InteractMarker> pair in _active)
        {
            InteractMarker marker = pair.Value;
            Collider target = pair.Key;

            // Picked up / destroyed / switched off: drop right away
            if (target == null || !target.enabled || !target.gameObject.activeInHierarchy)
            {
                _remove.Add(target);
                continue;
            }

            Vector3 point = marker.WorldPoint;
            Vector3 screen = cam.WorldToScreenPoint(point);
            if (screen.z <= 0f)
            {
                marker.HideNow();   // behind the camera
                if (!_inRange.Contains(target)) _remove.Add(target);
                continue;
            }

            bool focused = target == focusedCol;
            string prompt = marker.Interactable.InteractPrompt;

            bool show = playerInteract.IsActive
                        && !string.IsNullOrEmpty(prompt)
                        && (focused || (_inRange.Contains(target)
                                        && (point - camPos).sqrMagnitude <= markerRange * markerRange
                                        && InView(camPos, point, target)));

            RectTransformUtility.ScreenPointToLocalPointInRectangle(container, screen, _uiCamera, out Vector2 local);
            marker.Rect.anchoredPosition = local;

            Sprite sprite = focused && marker.Interactable.ShowButton ? buttonSprite : null;
            marker.Tick(show, focused, prompt, sprite, step);

            if (!show && marker.Alpha <= 0f) _remove.Add(target);
        }

        foreach (Collider c in _remove) Release(c);
        _remove.Clear();
    }

    private void Scan(Vector3 origin)
    {
        _inRange.Clear();
        int count = Physics.OverlapSphereNonAlloc(origin, markerRange, _hits);

        for (int i = 0; i < count; i++)
        {
            Collider c = _hits[i];
            if (!c.TryGetComponent(out IInteractable interactable)) continue;   // same rule as PlayerInteract

            _inRange.Add(c);
            if (!_active.ContainsKey(c)) _active[c] = Get(c, interactable);
        }
    }

    // Nothing on the blocker layers between the camera and the marker point (the object itself doesn't count)
    private bool InView(Vector3 from, Vector3 to, Collider target)
    {
        if (!Physics.Linecast(from, to, out RaycastHit hit, blockers, QueryTriggerInteraction.Ignore))
            return true;

        return hit.collider == target || hit.transform.IsChildOf(target.transform);
    }

    private InteractMarker Get(Collider target, IInteractable interactable)
    {
        InteractMarker marker = _pool.Count > 0 ? _pool.Pop() : Instantiate(markerPrefab, container);
        marker.Assign(target, interactable);
        return marker;
    }

    private void Release(Collider key)
    {
        if (!_active.TryGetValue(key, out InteractMarker marker)) return;
        _active.Remove(key);
        marker.Clear();
        _pool.Push(marker);
    }
}