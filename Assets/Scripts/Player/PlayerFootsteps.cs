using System.Collections.Generic;
using UnityEngine;

public class PlayerFootsteps : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private CharacterController characterController;
    [SerializeField] private PlayerCrouch playerCrouch;
    [SerializeField] private StarterAssets.FirstPersonController firstPersonController;

    [Header("Clips")]
    [SerializeField] private AudioClip[] footstepClips;

    [Header("Timing")]
    [SerializeField] private float walkStepInterval = 0.5f;
    [SerializeField] private float runStepInterval = 0.3f;
    [SerializeField] private float runSpeedThreshold = 4f;
    [SerializeField] private float minMoveSpeed = 0.1f;
    [SerializeField] private float crouchStepInterval = 0.7f;

    [Header("Crouch")]
    [SerializeField, Range(0f, 1f)] private float crouchVolumeMultiplier = 0.35f;

    [Header("Randomization")]
    [SerializeField] private Vector2 volumeRange = new Vector2(0.8f, 1f);
    [SerializeField] private Vector2 pitchRange = new Vector2(0.9f, 1.1f);

    [Header("Landing")]
    [SerializeField] private AudioClip[] landClips;          // falls back to footstep clips if empty
    [SerializeField] private float minLandSpeed = 2f;        // slower than this = silent
    [SerializeField] private float maxLandSpeed = 12f;       // full volume at or above this
    [SerializeField] private Vector2 landVolumeRange = new Vector2(0.3f, 1f);

    [Header("Jump")]
    [SerializeField] private AudioClip[] jumpClips;
    [SerializeField] private Vector2 jumpVolumeRange = new Vector2(0.7f, 0.9f);

    private bool _wasGrounded = true;
    private bool _armed;                       // landings only play once armed
    private int _groundedFrames;
    private const int ArmAfterGroundedFrames = 3;
    private float _maxFallSpeed;
    private float _stepTimer;
    private int _lastClipIndex = -1;
    public event System.Action<float> Footstep;
    private void OnEnable() => firstPersonController.Jumped += PlayJump;
    private void OnDisable() => firstPersonController.Jumped -= PlayJump;

    private void Update()
    {
        if (!firstPersonController.Grounded)
        {
            _maxFallSpeed = Mathf.Max(_maxFallSpeed, -characterController.velocity.y);
            _wasGrounded = false;
            _groundedFrames = 0;
            _stepTimer = 0f;
            return;
        }

        if (!_wasGrounded)
        {
            if (_armed) PlayLanding(_maxFallSpeed);
            _maxFallSpeed = 0f;
            _wasGrounded = true;
        }

        if (!_armed && ++_groundedFrames >= ArmAfterGroundedFrames)
            _armed = true;

        float speed = new Vector3(characterController.velocity.x, 0f, characterController.velocity.z).magnitude;

        if (speed < minMoveSpeed)
        {
            _stepTimer = 0f;
            return;
        }

        float interval;
        if (playerCrouch.IsCrouched) interval = crouchStepInterval;
        else if (speed >= runSpeedThreshold) interval = runStepInterval;
        else interval = walkStepInterval;
        _stepTimer += Time.deltaTime;

        if (_stepTimer >= interval)
        {
            _stepTimer = 0f;
            PlayFootstep();
        }
    }

    private void PlayFootstep()
    {
        if (footstepClips == null || footstepClips.Length == 0) return;

        int index = GetRandomIndex();
        audioSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
        float volume = Random.Range(volumeRange.x, volumeRange.y);
        if (playerCrouch.IsCrouched) volume *= crouchVolumeMultiplier;

        audioSource.PlayOneShot(footstepClips[index], volume);
        Footstep?.Invoke(volume);
        _lastClipIndex = index;
    }

    private int GetRandomIndex()
    {
        if (footstepClips.Length == 1) return 0;

        List<int> available = new List<int>();
        for (int i = 0; i < footstepClips.Length; i++)
        {
            if (i != _lastClipIndex)
                available.Add(i);
        }

        return available[Random.Range(0, available.Count)];
    }

    private void PlayLanding(float fallSpeed)
    {
        if (fallSpeed < minLandSpeed) return;

        AudioClip[] clips = (landClips != null && landClips.Length > 0) ? landClips : footstepClips;
        if (clips == null || clips.Length == 0) return;

        float t = Mathf.InverseLerp(minLandSpeed, maxLandSpeed, fallSpeed);
        float volume = Mathf.Lerp(landVolumeRange.x, landVolumeRange.y, t);
        if (playerCrouch.IsCrouched) volume *= crouchVolumeMultiplier;

        audioSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
        audioSource.PlayOneShot(clips[Random.Range(0, clips.Length)], volume);
        Footstep?.Invoke(volume);
    }

    public void ResetGrounding()
    {
        _armed = false;
        _groundedFrames = 0;
        _maxFallSpeed = 0f;
        _stepTimer = 0f;
    }

    private void PlayJump()
    {
        if (jumpClips == null || jumpClips.Length == 0) return;

        float volume = Random.Range(jumpVolumeRange.x, jumpVolumeRange.y);
        if (playerCrouch.IsCrouched) volume *= crouchVolumeMultiplier;

        audioSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
        audioSource.PlayOneShot(jumpClips[Random.Range(0, jumpClips.Length)], volume);
    }
}