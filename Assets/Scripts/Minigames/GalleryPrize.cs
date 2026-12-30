using UnityEngine;

// A booth prize token: hidden until the booth releases it, then remembers where it landed.
[RequireComponent(typeof(PersistentID), typeof(Rigidbody))]
public class GalleryPrize : MonoBehaviour
{
    [Header("Drop")]
    [SerializeField] private float spin = 6f;

    [Header("Clink")]
    [SerializeField] private AudioClip[] clinkClips;
    [SerializeField] private float minImpact = 0.4f;     // slower hits are silent
    [SerializeField] private float maxImpact = 4f;       // full volume at or above this
    [SerializeField] private Vector2 clinkVolume = new Vector2(0.1f, 0.8f);
    [SerializeField] private float clinkCooldown = 0.06f;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup outputGroup;

    private const string ReleasedKey = "prize.released";
    private const string PoseKey = "prize.pose";

    private PersistentID _pid;
    private Rigidbody _rb;
    private float _nextClink;

    private PersistentID Pid => _pid != null ? _pid : _pid = GetComponent<PersistentID>();
    public bool IsReleased => Pid.GetBool(ReleasedKey);
    public event System.Action<GalleryPrize> Removed;

    // Released and still lying around (not picked up)
    public bool IsWaiting => IsReleased && !Pid.GetBool("pickup.taken");

    private void OnDestroy() => Removed?.Invoke(this);

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();

        if (!IsReleased)
        {
            gameObject.SetActive(false);
            return;
        }

        if (Pid.TryGetPose(PoseKey, out Pose p))
            transform.SetPositionAndRotation(p.position, p.rotation);
    }

    private void OnEnable() => SaveSystem.BeforeSave += SavePose;

    private void OnDisable()
    {
        SaveSystem.BeforeSave -= SavePose;
        SavePose();   // leaving the scene: remember where it lies
    }

    // Booth claims this prize. Saved right away so leaving mid-drop can't lose it.
    public void MarkReleased(Vector3 position)
    {
        Pid.SetBool(ReleasedKey, true);
        Pid.SetPose(PoseKey, new Pose(position, Quaternion.identity));
    }

    public void Drop(Vector3 position, Vector3 velocity)
    {
        transform.SetPositionAndRotation(position, Random.rotation);
        gameObject.SetActive(true);

        if (_rb == null) _rb = GetComponent<Rigidbody>();
        _rb.linearVelocity = velocity;
        _rb.angularVelocity = Random.insideUnitSphere * spin;
    }

    private void SavePose()
    {
        if (!IsReleased || !gameObject.activeInHierarchy) return;
        Pid.SetPose(PoseKey, new Pose(transform.position, transform.rotation));
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (clinkClips == null || clinkClips.Length == 0 || Time.time < _nextClink) return;

        float speed = collision.relativeVelocity.magnitude;
        if (speed < minImpact) return;

        float t = Mathf.InverseLerp(minImpact, maxImpact, speed);
        AudioClip clip = clinkClips[Random.Range(0, clinkClips.Length)];
        AudioUtil.PlayClipAt(clip, transform.position, Mathf.Lerp(clinkVolume.x, clinkVolume.y, t), outputGroup);
        _nextClink = Time.time + clinkCooldown;
    }
}