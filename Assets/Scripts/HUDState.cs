using UnityEngine;

// Set by things like the shooting gallery to hide the gameplay HUD
public static class HUDState
{
    public static bool Hidden { get; set; }

    // Statics survive play mode when domain reload is off
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Hidden = false;
}