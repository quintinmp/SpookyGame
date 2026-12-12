using Unity.Cinemachine;
using UnityEngine;

public class AimZoom : MonoBehaviour
{
#pragma warning disable CS0618   // using the deprecated vcam on purpose for now
    [SerializeField] private CinemachineVirtualCamera vcam;
#pragma warning restore CS0618
    [SerializeField] private AimDownSights aimDownSights;
    [SerializeField, Range(0.5f, 1f)] private float aimFovMultiplier = 0.8f;

    private float _baseFov;

    private void Start()
    {
        _baseFov = vcam.m_Lens.FieldOfView;
    }

    private void LateUpdate()
    {
        float k = Mathf.SmoothStep(0f, 1f, aimDownSights.Blend);
        vcam.m_Lens.FieldOfView = Mathf.Lerp(_baseFov, _baseFov * aimFovMultiplier, k);
    }
}