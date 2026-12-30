using UnityEngine;

public class HandSway : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CharacterController characterController;
    [SerializeField] private Transform playerBody;      // PlayerCapsule (yaw)
    [SerializeField] private Transform cameraRoot;      // PlayerCameraRoot (pitch)
    [SerializeField] private PlayerCrouch playerCrouch;
    [SerializeField] private AimDownSights aimDownSights;

    [Header("Idle Breathing")]
    [SerializeField] private float idleAmplitude = 0.003f;
    [SerializeField] private float idleFrequency = 1.2f;

    [Header("Movement Bob")]
    [SerializeField] private float bobAmplitude = 0.012f;
    [SerializeField] private float bobCycleDistance = 4f;   // metres per left-right cycle
    [SerializeField] private float referenceSpeed = 4f;     // speed where bob = full amplitude
    [SerializeField] private float maxSpeedScale = 1.5f;    // cap for sprinting

    [Header("Look Sway")]
    [SerializeField] private float swayAmount = 0.02f;
    [SerializeField] private float maxSway = 3f;            // degrees
    [SerializeField] private float swayRoll = 0.5f;

    [Header("Modifiers")]
    [SerializeField, Range(0f, 1f)] private float crouchMultiplier = 0.5f;
    [SerializeField, Range(0f, 1f)] private float aimMultiplier = 0.15f;
    [SerializeField] private float smoothing = 10f;

    private float _bobPhase;
    private float _idlePhase;
    private float _lastYaw;
    private float _lastPitch;

    private void Start()
    {
        _lastYaw = playerBody.eulerAngles.y;
        _lastPitch = cameraRoot.localEulerAngles.x;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Overall scale from crouch and aim
        float scale = 1f;
        if (playerCrouch.IsCrouched) scale *= crouchMultiplier;
        scale *= Mathf.Lerp(1f, aimMultiplier, aimDownSights.Blend);

        // Idle breathing
        _idlePhase += dt * idleFrequency * Mathf.PI * 2f;
        Vector3 idle = new Vector3(0f, Mathf.Sin(_idlePhase) * idleAmplitude, 0f);

        // Movement bob: figure-8, distance-driven so it syncs with footsteps
        Vector3 v = characterController.velocity;
        float speed = new Vector3(v.x, 0f, v.z).magnitude;
        float speedScale = Mathf.Clamp(speed / referenceSpeed, 0f, maxSpeedScale);

        _bobPhase += dt * (speed / bobCycleDistance) * Mathf.PI * 2f;
        Vector3 bob = new Vector3(
            Mathf.Sin(_bobPhase) * bobAmplitude,
            Mathf.Sin(_bobPhase * 2f) * bobAmplitude * 0.5f,
            0f) * speedScale;

        Vector3 targetPos = (idle + bob) * scale;

        // Look sway: hands lag behind camera rotation
        float yaw = playerBody.eulerAngles.y;
        float pitch = cameraRoot.localEulerAngles.x;
        float yawRate = Mathf.DeltaAngle(_lastYaw, yaw) / dt;
        float pitchRate = Mathf.DeltaAngle(_lastPitch, pitch) / dt;
        _lastYaw = yaw;
        _lastPitch = pitch;

        float swayX = Mathf.Clamp(-pitchRate * swayAmount, -maxSway, maxSway);
        float swayY = Mathf.Clamp(-yawRate * swayAmount, -maxSway, maxSway);
        Quaternion targetRot = Quaternion.Euler(swayX * scale, swayY * scale, swayY * swayRoll * scale);

        float t = 1f - Mathf.Exp(-smoothing * dt);
        transform.localPosition = Vector3.Lerp(transform.localPosition, targetPos, t);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, targetRot, t);
    }
}