using System.Text;
using UnityEngine;
using UnityEditor;

/// <summary>【P4-12 · 2026-11-01】枪械音效响度体检（只读，不改任何资产）
///
/// 为什么需要：鼎文「喷火枪太大声」，但我不能靠**文件大小**判断响度 ——
///   ogg 码率/时长不同，文件大不代表响。必须解出采样算 RMS/峰值。
///
/// 口径：有效响度 = 20*log10(clip RMS × entry.volume × clipGain)，单位 dBFS。
///   只比同一类（SFX_Fire_*）之间的相对差；跨类（UI/爆炸）不可直接比。
///
/// 跑法（Unity 必须没开）：
///   Unity.exe -batchmode -nographics -quit -projectPath &lt;repo&gt; \
///     -logFile &lt;log&gt; -executeMethod GunAudioAudit.Run
/// </summary>
public static class GunAudioAudit
{
    [MenuItem("GUNBOND/审计/枪械音效响度")]
    public static void Run()
    {
        var lib = Resources.Load<SoundLibrary>("GUNBOND/SoundLibrary");
        if (lib == null) { Debug.LogError("[GUN-AUDIO] 找不到 SoundLibrary"); return; }

        var rows = new System.Collections.Generic.List<string>();
        var rmsList = new System.Collections.Generic.List<float>();

        foreach (var e in lib.entries)
        {
            if (e == null || string.IsNullOrEmpty(e.id)) continue;
            if (!e.id.StartsWith("SFX_Fire_")) continue;

            for (int i = 0; i < e.clips.Length; i++)
            {
                var c = e.clips[i];
                if (c == null) { rows.Add(e.id + "[" + i + "] clip=null"); continue; }
                float gain = (e.clipGains != null && i < e.clipGains.Length) ? e.clipGains[i] : 1f;
                float rms, peak;
                bool ok = Measure(c, out rms, out peak);
                string line;
                if (!ok)
                {
                    line = string.Format("{0,-14}[{1}] 读不到采样 samples={2}", e.id, i, c.samples);
                }
                else
                {
                    float eff = rms * Mathf.Clamp01(e.volume) * gain;
                    float db = 20f * Mathf.Log10(Mathf.Max(eff, 1e-6f));
                    line = string.Format("{0,-14}[{1}] rms={2:F3} peak={3:F2} vol={4:F2} gain={5:F2} => 有效 {6:F1} dBFS  len={7:F2}s",
                        e.id, i, rms, peak, e.volume, gain, db, c.length);
                    rmsList.Add(eff);
                }
                rows.Add(line);
            }
        }

        Debug.Log("[GUN-AUDIO] ===== 枪械音效 =====（共 " + rows.Count + " 条）");
        for (int i = 0; i < rows.Count; i++) Debug.Log("[GUN-AUDIO] " + rows[i]);

        if (rmsList.Count > 0)
        {
            float max = 0f, min = 9f, sum = 0f;
            for (int i = 0; i < rmsList.Count; i++)
            {
                if (rmsList[i] > max) max = rmsList[i];
                if (rmsList[i] < min) min = rmsList[i];
                sum += rmsList[i];
            }
            float mean = sum / rmsList.Count;
            Debug.Log(string.Format("[GUN-AUDIO] 统计：最大 {0:F1} dBFS / 最小 {1:F1} dBFS / 平均 {2:F1} dBFS / 极差 {3:F1} dB",
                20f * Mathf.Log10(Mathf.Max(max, 1e-6f)), 20f * Mathf.Log10(Mathf.Max(min, 1e-6f)),
                20f * Mathf.Log10(Mathf.Max(mean, 1e-6f)),
                20f * Mathf.Log10(Mathf.Max(max, 1e-6f)) - 20f * Mathf.Log10(Mathf.Max(min, 1e-6f))));
        }
    }

    static bool Measure(AudioClip c, out float rms, out float peak)
    {
        rms = 0f; peak = 0f;
        if (c == null || c.samples == 0) return false;
        var buf = new float[c.samples * c.channels];
        if (!c.GetData(buf, 0)) return false;
        double acc = 0;
        for (int i = 0; i < buf.Length; i++)
        {
            acc += buf[i] * (double)buf[i];
            float a = Mathf.Abs(buf[i]);
            if (a > peak) peak = a;
        }
        rms = Mathf.Sqrt((float)(acc / buf.Length));
        return true;
    }
}
