using UnityEngine;

public class NPCAnimator : MonoBehaviour
{
    public enum Pose { Idle, Wave, Talk, Celebrate, Lose }

    [Header("Animator state names")]
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string waveState = "Wave";
    [SerializeField] private string talkState = "Talk";
    [SerializeField] private string celebrateState = "Celebrate";
    [SerializeField] private string loseState = "Lose";
    [SerializeField] private float blendTime = 0.2f;

    [Header("Head look")]
    [SerializeField] private Pose[] headLookOff = { Pose.Lose };   // head follows the animation only

    [Header("Wave")]
    [SerializeField] private float waveRange = 10f;   // starts waving inside this
    [SerializeField] private float closeRange = 3f;   // back to idle inside this

    private Animator _animator;
    private Transform _player;
    private Pose _current = Pose.Idle;
    private Pose? _held;
    private bool _inDialogue;
    private float _waveEnd = -1f;
    private AnimatronicLook _look;

    public bool Talking { get; set; }

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _look = GetComponent<AnimatronicLook>();
    }

    // Keeps one pose until the dialogue ends
    public void Hold(Pose pose) => _held = pose;

    public void BeginDialogue() => _inDialogue = true;

    public void EndDialogue()
    {
        _inDialogue = false;
        Talking = false;
        _held = null;
    }

    private void Update()
    {
        if (_held.HasValue) { SwitchTo(_held.Value); return; }
        if (_inDialogue) { SwitchTo(Talking ? Pose.Talk : Pose.Idle); return; }

        if (PlayerInWaveRange())
        {
            _waveEnd = -1f;
            SwitchTo(Pose.Wave);
        }
        else if (_current != Pose.Wave || WaveFinished())
        {
            SwitchTo(Pose.Idle);
        }
    }

    private bool PlayerInWaveRange()
    {
        if (_player == null)
        {
            var controller = FindFirstObjectByType<StarterAssets.FirstPersonController>();
            if (controller == null) return false;
            _player = controller.transform;
        }

        Vector3 to = _player.position - transform.position;
        to.y = 0f;
        float distance = to.magnitude;
        return distance <= waveRange && distance > closeRange;
    }

    // True once the wave loop he's in reaches its end
    private bool WaveFinished()
    {
        AnimatorStateInfo info = _animator.GetCurrentAnimatorStateInfo(0);
        if (_animator.IsInTransition(0) || !info.IsName(waveState)) return false;

        if (_waveEnd < 0f) _waveEnd = Mathf.Ceil(info.normalizedTime);
        return info.normalizedTime >= _waveEnd - blendTime / info.length;
    }

    private void SwitchTo(Pose pose)
    {
        if (pose == _current) return;
        _current = pose;
        _waveEnd = -1f;
        _animator.CrossFadeInFixedTime(StateFor(pose), blendTime);
        if (_look != null) _look.SetTracking(System.Array.IndexOf(headLookOff, pose) < 0);
    }

    private string StateFor(Pose pose) => pose switch
    {
        Pose.Wave => waveState,
        Pose.Talk => talkState,
        Pose.Celebrate => celebrateState,
        Pose.Lose => loseState,
        _ => idleState,
    };

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, waveRange);
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, closeRange);
    }
}