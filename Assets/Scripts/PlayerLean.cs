using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerLean : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private Transform leanPivot;
    [SerializeField] private Transform cameraRoot;
    [SerializeField] private StarterAssets.StarterAssetsInputs starterInputs;
    [SerializeField] private CharacterController controller;


    [Header("Lean")]
    [SerializeField] private float leanAngle = 15f;
    [SerializeField] private float leanSpeed = 8f;

    [Header("Collision")]
    [SerializeField] private float headRadius = 0.2f;
    [SerializeField] private LayerMask obstructionLayers = ~0;
    [SerializeField] private float handReach = 0.4f;

    private InputAction _leftAction;
    private InputAction _rightAction;
    private float _lean;   // -1 = full left, 1 = full right
    private InputAction _holdAction;
    public float LeanAmount => _lean;

    private void Start()
    {
        _leftAction = playerInput.actions["LeanLeft"];
        _rightAction = playerInput.actions["LeanRight"];
        _holdAction = playerInput.actions["LeanHold"];
    }

    private void Update()
    {
        float input = 0f;
        bool inputActive = playerInput.enabled && playerInput.inputIsActive;
        bool leanMode = inputActive && _holdAction.IsPressed();

        starterInputs.MoveLocked = leanMode;

        if (leanMode)
        {
            input = starterInputs.RawMove.x;          // analog lean from the stick
        }
        else if (inputActive)
        {
            if (_rightAction.IsPressed()) input += 1f;
            if (_leftAction.IsPressed()) input -= 1f;
        }

        input = Mathf.Clamp(input, -1f, 1f);
        PushFromWall();
        float target = input == 0f ? 0f : input * AllowedLean(Mathf.Sign(input));

        float t = 1f - Mathf.Exp(-leanSpeed * Time.deltaTime);
        _lean = Mathf.Lerp(_lean, target, t);

        leanPivot.localRotation = Quaternion.Euler(0f, 0f, -_lean * leanAngle);
    }

    // Returns 0..1: how far we can lean in this direction before the head hits something
    private float AllowedLean(float dir)
    {
        Vector3 headLocal = cameraRoot.localPosition;
        Vector3 from = transform.TransformPoint(leanPivot.localPosition + headLocal);
        Vector3 to = transform.TransformPoint(leanPivot.localPosition +
                     Quaternion.Euler(0f, 0f, -dir * leanAngle) * headLocal);

        Vector3 delta = to - from;
        float dist = delta.magnitude;

        if (Physics.SphereCast(from, headRadius, delta / dist, out RaycastHit hit, dist,
                               obstructionLayers, QueryTriggerInteraction.Ignore))
        {
            return Mathf.Clamp01(hit.distance / dist);
        }
        return 1f;
    }

    private void PushFromWall()
    {
        if (Mathf.Abs(_lean) < 0.01f) return;

        float dir = Mathf.Sign(_lean);
        Vector3 side = transform.right * dir;

        Vector3 headLocal = cameraRoot.localPosition;
        Vector3 from = transform.TransformPoint(leanPivot.localPosition + headLocal);
        Vector3 to = transform.TransformPoint(leanPivot.localPosition +
                     Quaternion.Euler(0f, 0f, -dir * leanAngle) * headLocal);

        float lateral = Vector3.Dot(to - from, side);
        float needed = (lateral + handReach) * Mathf.Abs(_lean);

        if (Physics.SphereCast(from, headRadius, side, out RaycastHit hit, needed,
                               obstructionLayers, QueryTriggerInteraction.Ignore))
        {
            controller.Move(-side * (needed - hit.distance));
        }
    }
}