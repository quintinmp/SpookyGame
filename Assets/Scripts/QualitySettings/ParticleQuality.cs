using UnityEngine;

// Goes on a particle effect. 1 = exactly how the effect is set up now, 2 = twice as much, 0.5 = half.
public class ParticleQuality : MonoBehaviour
{
    [System.Serializable]
    private class Level
    {
        [Tooltip("How many particles")]
        public float amount = 1f;
        [Tooltip("How big they can get on screen up close (Max Particle Size)")]
        public float closeUpSize = 1f;
    }

    [SerializeField] private Level low = new Level();
    [SerializeField] private Level medium = new Level();
    [SerializeField] private Level high = new Level();
    [Tooltip("Also changes every particle system underneath this one")]
    [SerializeField] private bool includeChildren = true;

    // How each system was set up before any changes
    private class Original
    {
        public ParticleSystem system;
        public ParticleSystemRenderer renderer;
        public ParticleSystem.MinMaxCurve overTime, overDistance;
        public ParticleSystem.Burst[] bursts;
        public int maxParticles;
        public float maxSize;
    }

    private Original[] originals;

    private void Awake()
    {
        ParticleSystem[] systems = includeChildren
            ? GetComponentsInChildren<ParticleSystem>(true)
            : GetComponents<ParticleSystem>();

        originals = new Original[systems.Length];
        for (int i = 0; i < systems.Length; i++)
        {
            ParticleSystem.EmissionModule emission = systems[i].emission;
            Original o = new Original
            {
                system = systems[i],
                renderer = systems[i].GetComponent<ParticleSystemRenderer>(),
                overTime = emission.rateOverTime,
                overDistance = emission.rateOverDistance,
                bursts = new ParticleSystem.Burst[emission.burstCount],
                maxParticles = systems[i].main.maxParticles
            };
            emission.GetBursts(o.bursts);
            if (o.renderer != null) o.maxSize = o.renderer.maxParticleSize;
            originals[i] = o;
        }
    }

    private void OnEnable()
    {
        GraphicsQuality.Changed += Apply;
        Apply();
    }

    private void OnDisable() => GraphicsQuality.Changed -= Apply;

    private void Apply()
    {
        QualityTier tier = GraphicsQuality.Current;
        Level level = tier == QualityTier.Low ? low : tier == QualityTier.Medium ? medium : high;

        foreach (Original o in originals)
        {
            if (o.system == null) continue;

            ParticleSystem.MainModule main = o.system.main;
            main.maxParticles = Mathf.CeilToInt(o.maxParticles * level.amount);

            ParticleSystem.EmissionModule emission = o.system.emission;
            emission.rateOverTime = Scale(o.overTime, level.amount);
            emission.rateOverDistance = Scale(o.overDistance, level.amount);

            for (int i = 0; i < o.bursts.Length; i++)
            {
                ParticleSystem.Burst burst = o.bursts[i];
                burst.count = Scale(burst.count, level.amount);
                emission.SetBurst(i, burst);
            }

            if (o.renderer != null) o.renderer.maxParticleSize = o.maxSize * level.closeUpSize;
        }
    }

    private static ParticleSystem.MinMaxCurve Scale(ParticleSystem.MinMaxCurve curve, float amount)
    {
        switch (curve.mode)
        {
            case ParticleSystemCurveMode.Constant:
                return new ParticleSystem.MinMaxCurve(curve.constant * amount);
            case ParticleSystemCurveMode.TwoConstants:
                return new ParticleSystem.MinMaxCurve(curve.constantMin * amount, curve.constantMax * amount);
            default:
                curve.curveMultiplier *= amount;
                return curve;
        }
    }
}