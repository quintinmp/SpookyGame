using UnityEngine;
using UnityEngine.UI;

// Heart monitor line drawn as a UI mesh. A pen sweeps along the rect writing a generated
// ECG waveform; a small gap clears just ahead of the pen. Driven from outside:
// BeatsPerMinute, Irregularity, Flatline. Line color is the Graphic's Color.
[RequireComponent(typeof(CanvasRenderer))]
public class ECGGraphic : MaskableGraphic
{
    [Header("Layout")]
    [SerializeField] private bool vertical = true;                    // pen sweeps bottom to top; off = left to right
    [SerializeField, Range(32, 512)] private int sampleCount = 200;
    [SerializeField] private float sweepDuration = 2.5f;              // seconds for the pen to cross the strip
    [SerializeField] private int gapSamples = 8;                      // cleared space ahead of the pen
    [SerializeField] private float thickness = 2f;
    [SerializeField, Range(0f, 1f)] private float amplitude = 0.8f;   // fraction of half the strip's width

    [Header("Fade")]
    [SerializeField, Range(0.05f, 1f)] private float fadeLength = 0.9f;   // fraction of the strip behind the pen it takes to fade out
    [SerializeField, Range(0f, 1f)] private float minAlpha = 0f;          // alpha at the oldest part of the trace

    [Header("Glow")]
    [SerializeField] private bool glow = true;
    [SerializeField] private float glowThickness = 10f;
    [SerializeField, Range(0f, 1f)] private float glowAlpha = 0.25f;   // brightness at the glow's center

    [Header("Hit Spike")]
    [SerializeField] private float spikeDuration = 0.3f;
    [SerializeField] private float spikeStrength = 1.2f;   // 1 = height of a normal beat's spike

    [Header("Beat")]
    [SerializeField] private float beatsPerMinute = 70f;
    [SerializeField, Range(0f, 1f)] private float irregularity = 0f;

    public float BeatsPerMinute { get => beatsPerMinute; set => beatsPerMinute = Mathf.Max(1f, value); }
    public float Irregularity { get => irregularity; set => irregularity = Mathf.Clamp01(value); }
    public bool Flatline { get; set; }

    private const int SubSteps = 4;   // checks between samples so the narrow spike isn't skipped

    private float[] _samples;
    private int _pen;                 // next index to write
    private float _acc;
    private float _beatPhase;         // 0..1 through the current beat
    private float _beatInterval = 1f;
    private float _beatScale = 1f;
    private float _spikeTimer;

    // Jagged burst written by the pen for a moment (on a hit). Plays even into a flatline.
    public void Spike() => _spikeTimer = spikeDuration;

    protected override void OnEnable()
    {
        base.OnEnable();
        NewBeat();
    }

    private void Update()
    {
        if (!Application.isPlaying) return;
        EnsureBuffer();

        float sampleDt = sweepDuration / sampleCount;
        _acc = Mathf.Min(_acc + Time.deltaTime, sweepDuration);   // cap after long hitches

        bool changed = false;
        while (_acc >= sampleDt)
        {
            _acc -= sampleDt;
            _samples[_pen] = NextSample(sampleDt);
            _pen = (_pen + 1) % sampleCount;
            changed = true;
        }

        if (changed) SetVerticesDirty();
    }

    // ---------- Waveform ----------

    private float NextSample(float sampleDt)
    {
        float best = 0f;
        for (int s = 0; s < SubSteps; s++)
        {
            _beatPhase += sampleDt / SubSteps / _beatInterval;
            if (_beatPhase >= 1f)
            {
                _beatPhase -= 1f;
                NewBeat();
            }

            float v;
            if (_spikeTimer > 0f)
            {
                _spikeTimer -= sampleDt / SubSteps;
                float strength = spikeStrength * Mathf.Clamp01(_spikeTimer / spikeDuration);   // dies down over the burst
                v = Random.Range(-strength, strength);
            }
            else
            {
                v = Flatline ? 0f : Waveform(_beatPhase) * _beatScale;
            }

            if (Mathf.Abs(v) > Mathf.Abs(best)) best = v;
        }
        return best;
    }

    private void NewBeat()
    {
        float jitter = Random.Range(-irregularity, irregularity);
        _beatInterval = 60f / beatsPerMinute * (1f + jitter * 0.5f);
        _beatScale = 1f + Random.Range(-irregularity, irregularity) * 0.4f;
    }

    // One heartbeat over phase 0..1: small bump, sharp spike with dips, wider bump, then flat
    private static float Waveform(float x)
    {
        return Bump(x, 0.10f, 0.025f, 0.12f)    // P
             + Bump(x, 0.19f, 0.008f, -0.12f)   // Q
             + Bump(x, 0.21f, 0.010f, 1.00f)    // R
             + Bump(x, 0.23f, 0.010f, -0.25f)   // S
             + Bump(x, 0.38f, 0.040f, 0.25f);   // T
    }

    private static float Bump(float x, float center, float width, float height)
    {
        float d = (x - center) / width;
        return height * Mathf.Exp(-d * d);
    }

    // ---------- Mesh ----------

    private void EnsureBuffer()
    {
        if (_samples != null && _samples.Length == sampleCount) return;
        _samples = new float[sampleCount];
        _pen = 0;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        EnsureBuffer();

        Rect r = rectTransform.rect;
        int n = _samples.Length;

        // Glow first so the sharp line draws on top
        if (glow)
        {
            for (int i = 0; i < n - 1; i++)
            {
                if (InGap(i) || InGap(i + 1)) continue;
                AddGlowSegment(vh, Point(i, r), Point(i + 1, r), FadedColor(i, glowAlpha), FadedColor(i + 1, glowAlpha));
            }
        }

        for (int i = 0; i < n - 1; i++)
        {
            if (InGap(i) || InGap(i + 1)) continue;
            AddSegment(vh, Point(i, r), Point(i + 1, r), FadedColor(i), FadedColor(i + 1));
        }
    }

    private bool InGap(int i)
    {
        int ahead = (i - _pen + _samples.Length) % _samples.Length;
        return ahead < gapSamples;
    }

    // Newest sample at full alpha, older ones fade toward minAlpha
    private Color32 FadedColor(int i, float alphaScale = 1f)
    {
        int n = _samples.Length;
        int behind = (_pen - 1 - i + n) % n;   // 0 = just written
        float t = Mathf.Clamp01(1f - behind / (fadeLength * n));
        Color c = color;
        c.a *= Mathf.Lerp(minAlpha, 1f, t) * alphaScale;
        return c;
    }

    private Vector2 Point(int i, Rect r)
    {
        float t = (float)i / (_samples.Length - 1);
        float v = _samples[i] * amplitude;

        return vertical
            ? new Vector2(r.center.x + v * r.width * 0.5f, Mathf.Lerp(r.yMin, r.yMax, t))
            : new Vector2(Mathf.Lerp(r.xMin, r.xMax, t), r.center.y + v * r.height * 0.5f);
    }

    private void AddSegment(VertexHelper vh, Vector2 a, Vector2 b, Color32 colorA, Color32 colorB)
    {
        Vector2 dir = b - a;
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();

        float half = thickness * 0.5f;
        a -= dir * half;   // overlap neighbours slightly so corners don't crack
        b += dir * half;
        Vector2 n = new Vector2(-dir.y, dir.x) * half;

        int start = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;

        v.color = colorA;
        v.position = a - n; vh.AddVert(v);
        v.position = a + n; vh.AddVert(v);
        v.color = colorB;
        v.position = b + n; vh.AddVert(v);
        v.position = b - n; vh.AddVert(v);

        vh.AddTriangle(start, start + 1, start + 2);
        vh.AddTriangle(start, start + 2, start + 3);
    }

    // Soft band: bright along the line, fading to nothing at both edges
    private void AddGlowSegment(VertexHelper vh, Vector2 a, Vector2 b, Color32 colorA, Color32 colorB)
    {
        Vector2 dir = b - a;
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();
        Vector2 n = new Vector2(-dir.y, dir.x) * (glowThickness * 0.5f);

        Color32 edgeA = colorA; edgeA.a = 0;
        Color32 edgeB = colorB; edgeB.a = 0;

        int start = vh.currentVertCount;
        UIVertex v = UIVertex.simpleVert;

        v.color = edgeA; v.position = a - n; vh.AddVert(v);   // 0
        v.color = colorA; v.position = a; vh.AddVert(v);   // 1
        v.color = edgeA; v.position = a + n; vh.AddVert(v);   // 2
        v.color = edgeB; v.position = b - n; vh.AddVert(v);   // 3
        v.color = colorB; v.position = b; vh.AddVert(v);   // 4
        v.color = edgeB; v.position = b + n; vh.AddVert(v);   // 5

        vh.AddTriangle(start + 0, start + 1, start + 4);
        vh.AddTriangle(start + 0, start + 4, start + 3);
        vh.AddTriangle(start + 1, start + 2, start + 5);
        vh.AddTriangle(start + 1, start + 5, start + 4);
    }
}