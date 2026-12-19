using UnityEngine;

public class Breakable : MonoBehaviour
{
    [SerializeField] private GameObject breakEffectPrefab;   // glass particles + sound, optional for now
    [SerializeField] private float effectLifetime = 5f;
    [SerializeField] private bool stopsBullets;   // tick for harder stuff (wood, thick props)

    [Header("Audio")]
    [SerializeField] private AudioClip[] breakClips;
    [SerializeField] private float breakVolume = 1f;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup outputGroup;

    private bool _broken;
    public event System.Action<Breakable> Broken;

    public bool StopsBullets => stopsBullets;

    [ContextMenu("Break")]
    public void Break()
    {
        if (_broken) return;   // several shotgun pellets can hit at once
        _broken = true;
        Broken?.Invoke(this);

        if (breakClips != null && breakClips.Length > 0)
        {
            AudioClip clip = breakClips[Random.Range(0, breakClips.Length)];
            AudioUtil.PlayClipAt(clip, transform.position, breakVolume, outputGroup);
        }

        if (breakEffectPrefab != null)
        {
            Renderer rend = GetComponentInChildren<Renderer>();
            Vector3 center = rend != null ? rend.bounds.center : transform.position;

            GameObject effect = Instantiate(breakEffectPrefab, center, Quaternion.identity);
            Destroy(effect, effectLifetime);
        }

        gameObject.SetActive(false);
    }

    public void ResetBreakable()
    {
        _broken = false;
        gameObject.SetActive(true);
    }
}