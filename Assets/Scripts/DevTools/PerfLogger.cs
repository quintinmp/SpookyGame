#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// Dev builds only. Creates itself, nothing to place in a scene.
// Writes slow frames and a 5 second average to perf_log.txt, with where the player was.
public class PerfLogger : MonoBehaviour
{
    private const float SpikeMs = 25f;
    private const float AverageEvery = 5f;

    private readonly FrameTiming[] timings = new FrameTiming[1];
    private StreamWriter file;
    private float periodTime, worst;
    private double mainTotal, renderTotal, gpuTotal;
    private int frames, timedFrames;
    private int skipFrames = 5;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject holder = new GameObject("PerfLogger");
        DontDestroyOnLoad(holder);
        holder.AddComponent<PerfLogger>();
    }

    private void Awake()
    {
        string path = Path.Combine(Application.persistentDataPath, "perf_log.txt");
        file = new StreamWriter(path, false);
        file.WriteLine($"{SystemInfo.processorType} | {SystemInfo.graphicsDeviceName} | {Screen.width}x{Screen.height} | VSync {QualitySettings.vSyncCount}");
        file.Flush();
        Debug.Log($"PerfLogger: writing to {path}");
    }

    private void Update()
    {
        FrameTimingManager.CaptureFrameTimings();

        // Alt-tabbing causes fake spikes
        if (!Application.isFocused) { skipFrames = 5; return; }
        if (skipFrames > 0) { skipFrames--; return; }

        float ms = Time.unscaledDeltaTime * 1000f;
        if (ms > SpikeMs) file.WriteLine($"SPIKE {ms,6:F0} ms   {Where()}");

        frames++;
        periodTime += Time.unscaledDeltaTime;
        worst = Mathf.Max(worst, ms);

        if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
        {
            mainTotal += timings[0].cpuMainThreadFrameTime;
            renderTotal += timings[0].cpuRenderThreadFrameTime;
            gpuTotal += timings[0].gpuFrameTime;
            timedFrames++;
        }

        if (periodTime < AverageEvery) return;

        double count = Mathf.Max(1, timedFrames);
        file.WriteLine($"avg {periodTime * 1000f / frames,5:F1} ms | main {mainTotal / count,5:F1} | render {renderTotal / count,5:F1} | gpu {gpuTotal / count,5:F1} | worst {worst,5:F0}   {Where()}");
        file.Flush();

        periodTime = worst = 0f;
        mainTotal = renderTotal = gpuTotal = 0;
        frames = timedFrames = 0;
    }

    private string Where()
    {
        string scene = SceneManager.GetSceneAt(SceneManager.sceneCount - 1).name;
        Camera cam = Camera.main;
        string position = cam != null ? cam.transform.position.ToString("F1") : "no camera";
        return $"{Time.realtimeSinceStartup,6:F1}s  {scene}  {position}";
    }

    private void OnDestroy()
    {
        file?.Dispose();
    }
}
#endif