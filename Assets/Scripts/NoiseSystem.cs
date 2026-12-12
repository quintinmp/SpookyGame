using System;
using UnityEngine;

public static class NoiseSystem
{
    public static event Action<Vector3, float> NoiseMade;

    public static void Emit(Vector3 position, float radius)
    {
        NoiseMade?.Invoke(position, radius);
    }
}