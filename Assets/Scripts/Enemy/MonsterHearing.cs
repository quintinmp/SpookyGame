using System;
using UnityEngine;

public class MonsterHearing : MonoBehaviour
{
    [SerializeField] private float hearingMultiplier = 1f;
    [SerializeField, Range(0f, 1f)] private float occludedMultiplier = 0.5f;
    [SerializeField] private LayerMask occlusionLayers;
    [SerializeField] private Vector3 earOffset = new Vector3(0f, 1.6f, 0f);
    [SerializeField] private bool debugDraw = true;

    public event Action<Vector3> Heard;

    private void OnEnable() => NoiseSystem.NoiseMade += OnNoise;
    private void OnDisable() => NoiseSystem.NoiseMade -= OnNoise;

    private void OnNoise(Vector3 position, float radius)
    {
        Vector3 ear = transform.position + earOffset;
        Vector3 target = position + Vector3.up * 0.5f;
        float range = radius * hearingMultiplier;
        float dist = Vector3.Distance(ear, target);

        if (dist > range) return;

        // Walls muffle sound
        bool occluded = Physics.Linecast(ear, target, occlusionLayers, QueryTriggerInteraction.Ignore);
        if (occluded && dist > range * occludedMultiplier) return;

        if (debugDraw) Debug.DrawLine(ear, target, occluded ? Color.cyan : Color.yellow, 1f);

        Heard?.Invoke(position);
    }
}