using UnityEngine;

// Goes on a light whose shadows should only be on from a certain quality level up.
// Lights without this stay the same on every level.
[RequireComponent(typeof(Light))]
public class LightQuality : MonoBehaviour
{
    [Tooltip("Lowest level where this light casts shadows. Below it, the light stays on without them")]
    [SerializeField] private QualityTier shadowsFrom = QualityTier.High;
    [SerializeField] private LightShadows shadowType = LightShadows.Soft;

    private Light _light;

    private void Awake() => _light = GetComponent<Light>();

    private void OnEnable()
    {
        GraphicsQuality.Changed += Apply;
        Apply();
    }

    private void OnDisable() => GraphicsQuality.Changed -= Apply;

    private void Apply()
    {
        _light.shadows = GraphicsQuality.Current >= shadowsFrom ? shadowType : LightShadows.None;
    }
}