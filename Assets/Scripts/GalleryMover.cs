using System;
using UnityEngine;

// Carries a gallery target across a lane. Scores when its Breakable breaks or its EnemyHealth dies.
public class GalleryMover : MonoBehaviour
{
    [SerializeField] private float bobHeight = 0.1f;               // 0 for walkers
    [SerializeField] private Vector2 bobSpeedRange = new Vector2(1.5f, 2.5f);
    [SerializeField] private bool faceTravelDirection = true;
    [SerializeField] private float heightOffset = 0f;   // above the lane points; balloons ~1.5, walkers 0

    public event Action<GalleryMover> Scored;
    public event Action<GalleryMover> Escaped;

    public bool DestroyOnScore => _health == null;   // balloons vanish, enemies leave a body
    public float Speed => _running ? _speed : 0f;

    private Breakable _breakable;
    private EnemyHealth _health;
    private Vector3 _from, _to;
    private float _speed, _distance, _travelled;
    private float _bobSpeed, _bobPhase;
    private bool _running;

    public void Begin(Vector3 from, Vector3 to, float speed)
    {
        Debug.Log($"[Mover] {name} from {from} to {to}, distance {_distance:0.00}, speed {_speed:0.00}", this);
        from += Vector3.up * heightOffset;
        to += Vector3.up * heightOffset;
        _from = from;
        _to = to;
        _speed = speed;
        _distance = Mathf.Max(0.01f, Vector3.Distance(from, to));
        _travelled = 0f;
        _bobSpeed = UnityEngine.Random.Range(bobSpeedRange.x, bobSpeedRange.y);
        _bobPhase = UnityEngine.Random.Range(0f, Mathf.PI * 2f);

        transform.position = from;
        Vector3 flat = new Vector3(to.x - from.x, 0f, to.z - from.z);
        if (faceTravelDirection && flat.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(flat);

        _breakable = GetComponentInChildren<Breakable>(true);
        _health = GetComponentInChildren<EnemyHealth>(true);
        if (_breakable != null) _breakable.Broken += OnBroken;
        if (_health != null) _health.OnDied += OnDied;

        _running = true;
    }

    private void OnDestroy()
    {
        if (_breakable != null) _breakable.Broken -= OnBroken;
        if (_health != null) _health.OnDied -= OnDied;
    }

    private void OnBroken(Breakable b) => Score();
    private void OnDied() => Score();

    private void Score()
    {
        if (!_running) return;
        _running = false;   // stops moving; a body stays where it fell
        Debug.Log($"[Mover] {name} SCORED at {_travelled:0.00} of {_distance:0.00}", this);
        Scored?.Invoke(this);
    }

    private void Update()
    {
        if (!_running) return;

        _travelled += _speed * Time.deltaTime;
        float t = _travelled / _distance;

        if (t >= 1f)
        {
            _running = false;
            Debug.Log($"[Mover] {name} ESCAPED after {_travelled:0.00} of {_distance:0.00}", this);
            Escaped?.Invoke(this);
            Destroy(gameObject);
            return;
        }

        float bob = Mathf.Sin(Time.time * _bobSpeed + _bobPhase) * bobHeight;
        transform.position = Vector3.Lerp(_from, _to, t) + Vector3.up * bob;
    }
}