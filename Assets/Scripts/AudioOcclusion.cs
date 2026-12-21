using UnityEngine;

// Muffles this object's audio when a wall is between it and the listener.
[RequireComponent(typeof(AudioLowPassFilter))]
public class AudioOcclusion : MonoBehaviour
{
    [SerializeField] private LayerMask occluderLayers;        // walls/environment only
    [SerializeField] private float clearCutoff = 22000f;
    [SerializeField] private float blockedCutoff = 1000f;
    [SerializeField] private float checkInterval = 0.1f;
    [SerializeField] private float smoothSpeed = 8f;

    private AudioLowPassFilter filter;
    private AudioListener listener;
    private float targetCutoff;
    private float nextCheck;

    void Awake()
    {
        filter = GetComponent<AudioLowPassFilter>();
        targetCutoff = clearCutoff;
        filter.cutoffFrequency = clearCutoff;
    }

    void Update()
    {
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + checkInterval;
            targetCutoff = IsBlocked() ? blockedCutoff : clearCutoff;
        }

        // Smooth in log-ish space so the sweep sounds even
        filter.cutoffFrequency = Mathf.Lerp(filter.cutoffFrequency, targetCutoff, Time.deltaTime * smoothSpeed);
    }

    bool IsBlocked()
    {
        if (listener == null)
        {
            listener = FindFirstObjectByType<AudioListener>();
            if (listener == null) return false;
        }

        Vector3 from = listener.transform.position;
        Vector3 to = transform.position;
        return Physics.Linecast(from, to, occluderLayers, QueryTriggerInteraction.Ignore);
    }
}