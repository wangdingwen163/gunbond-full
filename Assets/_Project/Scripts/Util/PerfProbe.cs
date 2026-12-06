// GUNBOND · 性能探针（P2-3，2026-11-15）
//
// 为什么不用 Unity Profiler：Profiler 只能连开发机、且会拖慢帧率，
// 量出来的数字不是玩家真实体验。这里在 **Release 包里**自己采样，
// 一局打完就有一份「真实帧率 / GC 抖动 / 内存曲线」。
//
// 输出（每 30 秒一行，游戏结束一行总结）：
//   [PERF] t=30s | FPS 均 58.4 最低 41.2 (1%低 47.1) | 帧时 p50 17.1ms p99 24.3ms
//          | GC +0.4MB (3 次) | 托管堆 82.1MB | 游戏内存 512MB | 敌 24 | 波 3
//
// 关闭方式：设置 GB_PERFLOG=0（默认开，双 exe 就有数据）
using System.Collections.Generic;
using UnityEngine;

public class PerfProbe : MonoBehaviour
{
    public static PerfProbe instance;

    const float Window = 30f;          // 每 30 秒一段
    const int MaxSamples = 1800;       // 30s @60fps 的采样上限

    readonly List<float> frameMs = new List<float>(MaxSamples);
    float windowStart;
    float fpsSum;
    int fpsCount;
    float fpsMin;

    long gcLast;
    int gcCount;

    static bool? _on;
    static bool On
    {
        get
        {
            if (_on == null)
                _on = System.Environment.GetEnvironmentVariable("GB_PERFLOG") != "0";
            return _on.Value;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!On || instance != null) return;
        var go = new GameObject("PerfProbe");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PerfProbe>();
    }

    void Awake()
    {
        instance = this;
        windowStart = Time.unscaledTime;
        fpsMin = 999f;
        gcLast = System.GC.GetTotalMemory(false);
        Debug.Log("[PERF] 探针就绪（每 " + Window.ToString("0") + "s 一段 · 设置 GB_PERFLOG=0 关闭）");
    }

    void Update()
    {
        if (Time.unscaledDeltaTime <= 0f) return;

        float ms = Time.unscaledDeltaTime * 1000f;
        if (frameMs.Count < MaxSamples) frameMs.Add(ms);

        float fps = 1f / Time.unscaledDeltaTime;
        fpsSum += fps;
        fpsCount++;
        if (fps < fpsMin) fpsMin = fps;

        long gc = System.GC.GetTotalMemory(false);
        if (gc < gcLast) gcCount++;          // 托管堆下降 = 发生过回收
        gcLast = gc;

        if (Time.unscaledTime - windowStart >= Window)
        {
            Flush();
            windowStart = Time.unscaledTime;
            frameMs.Clear();
            fpsSum = 0f; fpsCount = 0; fpsMin = 999f;
            gcCount = 0;
        }
    }

    void Flush()
    {
        if (fpsCount == 0) return;

        frameMs.Sort();
        int n = frameMs.Count;
        float p50 = n > 0 ? frameMs[Mathf.Clamp(n / 2, 0, n - 1)] : 0f;
        float p99 = n > 0 ? frameMs[Mathf.Clamp((int)(n * 0.99f), 0, n - 1)] : 0f;

        // 1% 低帧：最慢的 1% 帧的平均 fps
        int slowN = Mathf.Max(1, n / 100);
        float slowSum = 0f;
        for (int i = Mathf.Max(0, n - slowN); i < n; i++)
            slowSum += 1000f / Mathf.Max(0.01f, frameMs[i]);
        float fps1pct = slowSum / slowN;

        long heap = System.GC.GetTotalMemory(false);
        long unityMem = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();

        int enemies = EnemyHealth.All != null ? EnemyHealth.All.Count : 0;
        int wave = LevelDirector.instance != null ? LevelDirector.instance.WaveNo : 0;
        bool combat = LevelDirector.instance != null;

        string line = "[PERF] t=" + Time.unscaledTime.ToString("0") + "s"
            + " | FPS 均 " + (fpsSum / fpsCount).ToString("F1")
            + " 最低 " + fpsMin.ToString("F1")
            + " (1%低 " + fps1pct.ToString("F1") + ")"
            + " | 帧时 p50 " + p50.ToString("F1") + "ms p99 " + p99.ToString("F1") + "ms"
            + " | GC " + gcCount + " 次 | 托管堆 " + (heap / 1048576f).ToString("F1") + "MB"
            + " | 游戏内存 " + (unityMem / 1048576f).ToString("0") + "MB"
            + " | 敌 " + enemies + (combat ? " | 波 " + wave : "");

        // 只有真正在打的时候才值得记（菜单里 fps 没意义）
        if (combat && wave > 0)
            Debug.Log(line);
        else
            Debug.Log(line + " ｜ 非战斗段");
    }
}
