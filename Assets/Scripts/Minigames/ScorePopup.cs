using TMPro;
using UnityEngine;

// "+2" that floats up from a hit target and fades. Always faces the camera.
[RequireComponent(typeof(TextMeshPro))]
public class ScorePopup : MonoBehaviour
{
    [SerializeField] private float lifetime = 1f;
    [SerializeField] private float rise = 0.4f;
    [SerializeField] private float popScale = 1.3f;     // starts a bit bigger, settles to normal
    [SerializeField, Range(0f, 1f)] private float fadeStart = 0.5f;   // fraction of lifetime before fading

    private TextMeshPro _text;
    private Transform _cam;
    private Vector3 _start, _baseScale;
    private Color _color;
    private float _t;

    public void Show(string message, Color color)
    {
        _text = GetComponent<TextMeshPro>();
        _text.text = message;
        _color = color;
        _text.color = color;
        _start = transform.position;
        _baseScale = transform.localScale;
        if (Camera.main != null) _cam = Camera.main.transform;
    }

    private void LateUpdate()
    {
        _t += Time.deltaTime;
        float k = _t / lifetime;
        if (k >= 1f) { Destroy(gameObject); return; }

        float ease = 1f - (1f - k) * (1f - k);   // fast rise, slows at the top
        transform.position = _start + Vector3.up * (rise * ease);
        transform.localScale = _baseScale * Mathf.Lerp(popScale, 1f, Mathf.Clamp01(k * 4f));
        if (_cam != null) transform.rotation = _cam.rotation;

        Color c = _color;
        c.a = k < fadeStart ? 1f : 1f - (k - fadeStart) / (1f - fadeStart);
        _text.color = c;
    }
}