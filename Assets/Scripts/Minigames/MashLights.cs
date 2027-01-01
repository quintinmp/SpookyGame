using System;
using System.Collections.Generic;
using UnityEngine;

// Tower lights. Game set: on once you play. Rungs: each comes on as the flyer passes it
public class MashLights : MonoBehaviour
{
    [Serializable]
    private class Rung
    {
        public Renderer bar;
        public Light[] lights;
        [NonSerialized] public bool lit;
    }

    [Header("Game set")]
    [SerializeField] private Light[] gameLights;
    [SerializeField] private Renderer[] gameBars;           // main pole, hammer glow
    [SerializeField] private bool stayOnAfterPlay = true;   // off = goes dark when the game ends

    [Header("Rungs")]
    [SerializeField] private Rung[] rungs;

    private readonly Dictionary<Material, Color> _glow = new();   // each bar's normal emission
    private const string PlayedKey = "mash.played";

    private void Awake()
    {
        foreach (Renderer r in gameBars) Remember(r);
        foreach (Rung rung in rungs) Remember(rung.bar);
        SetGame(false);
        ResetRungs();

        // played before: the game lights are already on
        if (stayOnAfterPlay && GetComponent<PersistentID>().GetBool(PlayedKey))
            foreach (Light l in gameLights) l.enabled = true;
    }

    public void GameOn()
    {
        SetGame(true);
        GetComponent<PersistentID>().SetBool(PlayedKey, true);
    }

    public void GameOff()
    {
        if (!stayOnAfterPlay) SetGame(false);
    }

    public void ResetRungs()
    {
        foreach (Rung rung in rungs) SetRung(rung, false);
    }

    // Lights every rung at or below this height
    public void Reach(float height)
    {
        foreach (Rung rung in rungs)
            if (!rung.lit && height >= rung.bar.bounds.center.y) SetRung(rung, true);
    }

    private void SetGame(bool on)
    {
        foreach (Light l in gameLights) l.enabled = on;
        foreach (Renderer r in gameBars) SetGlow(r, on);
    }

    private void SetRung(Rung rung, bool on)
    {
        rung.lit = on;
        SetGlow(rung.bar, on);
        foreach (Light l in rung.lights) l.enabled = on;
    }

    // .materials gives each bar its own copy, so sharing one material is fine
    private void Remember(Renderer r)
    {
        foreach (Material m in r.materials)
            if (m.IsKeywordEnabled("_EMISSION")) _glow[m] = m.GetColor("_EmissionColor");
    }

    private void SetGlow(Renderer r, bool on)
    {
        foreach (Material m in r.materials)
            if (_glow.TryGetValue(m, out Color c)) m.SetColor("_EmissionColor", on ? c : Color.black);
    }
}