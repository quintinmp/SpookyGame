using UnityEngine;

public class FootstepNoise : MonoBehaviour
{
    [SerializeField] private PlayerFootsteps footsteps;
    [SerializeField] private CharacterController characterController;

    [SerializeField] private float radiusAtFullVolume = 7f;
    [SerializeField] private float sprintSpeedThreshold = 5f;
    [SerializeField] private float sprintMultiplier = 1.8f;

    private void OnEnable() => footsteps.Footstep += HandleStep;
    private void OnDisable() => footsteps.Footstep -= HandleStep;

    private void HandleStep(float volume)
    {
        Vector3 v = characterController.velocity;
        float speed = new Vector3(v.x, 0f, v.z).magnitude;

        float radius = volume * radiusAtFullVolume;
        if (speed >= sprintSpeedThreshold) radius *= sprintMultiplier;

        NoiseSystem.Emit(transform.position, radius);
    }
}