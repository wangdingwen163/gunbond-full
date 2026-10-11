// P2.5 · S5-5c 音量平衡 pass
//   量：每个 clip 的「50ms 短时 RMS 峰值」→ dBFS
//   算：gain_dB = clamp(类别目标 - 实测, -15 .. +6)
//   写：SoundLibrary.Entry.clipGains（每 clip 一个线性增益）+ entry.volume=1（事件级不再叠）
//   出：报告（每 clip 前/后 dBFS、每条事件内极差、类别排序）
// 幂等：可反复跑；不动 ogg/wav 源文件、不改 GUID。
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEngine;

public static class P2_5_AudioBalance
{
    const string AssetPath = "Assets/Resources/GUNBOND/SoundLibrary.asset";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\audio";

    const float WinMs = 50f;      // 短时窗口
    const float GainMinDb = -15f; // 最大衰减
    const float GainMaxDb = 6f;   // 最大提升（防削顶）

    // 类别目标（dBFS 短时 RMS）—— 越靠上越响；顺序就是「玩法重要性」
    static readonly (string prefix, float target, string note)[] CATS = new (string, float, string)[]
    {
        ("SFX_Explosion",      -11f, "爆炸：最响"),
        ("SFX_Fire_",          -13f, "开火"),
        ("SFX_Death_",         -15f, "敌人死亡"),
        ("SFX_Player_Death",   -14f, "玩家死亡"),
        ("SFX_Elem_",          -16f, "元素命中"),
        ("SFX_Fusion_",        -16f, "融合成功"),
        ("SFX_Hit_Enemy",      -17f, "击中反馈"),
        ("SFX_Player_Hurt",    -17f, "玩家受伤"),
        ("SFX_Player_Heal",    -18f, "玩家回血"),
        ("SFX_Player_Armor",   -18f, "玩家护甲"),
        ("SFX_Upgrade_",       -18f, "升级选择"),
        ("SFX_Enemy_Hurt_",    -19f, "敌人受伤"),
        ("SFX_Entrance_",      -19f, "敌人登场"),
        ("SFX_Pickup_",        -21f, "拾取"),
        ("SFX_UI_",            -25f, "UI：最轻"),
    };

    [MenuItem("Tools/GUNBOND/P2.5-72 音量平衡 pass(S5-5c)", false, 85)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var lib = AssetDatabase.LoadAssetAtPath<SoundLibrary>(AssetPath);
        if (lib == null) { Debug.LogError("[S5-5c] 找不到 " + AssetPath); return; }

        sb.AppendLine("== S5-5c 音量平衡 pass ==");
        sb.AppendLine("测量法：50ms 短时 RMS 的**峰值**（对瞬态音更贴近听感）→ dBFS");
        sb.AppendLine("增益范围：[" + GainMinDb + " .. " + GainMaxDb + "] dB；entry.volume 统一置 1（只留 clipGains 调）");
        sb.AppendLine();

        int measured = 0, failed = 0;
        var perCat = new Dictionary<string, List<float>>();

        sb.AppendLine("事件                              clip                     实测dBFS  目标  增益dB   调后dBFS");
        sb.AppendLine("----------------------------------------------------------------------------------------");
        foreach (var e in lib.entries)
        {
            if (e == null || e.clips == null || e.clips.Length == 0) continue;
            float target = TargetOf(e.id);
            var gains = new float[e.clips.Length];
            var afters = new List<float>();
            for (int i = 0; i < e.clips.Length; i++)
            {
                AudioClip c = e.clips[i];
                float db;
                if (c == null || !Measure(c, out db))
                {
                    gains[i] = 1f; failed++;
                    sb.AppendLine(Pad(e.id, 32) + Pad(c != null ? c.name : "null", 26) + "   n/a");
                    continue;
                }
                measured++;
                float gdb = Mathf.Clamp(target - db, GainMinDb, GainMaxDb);
                gains[i] = Mathf.Pow(10f, gdb / 20f);
                float after = db + gdb;
                afters.Add(after);
                sb.AppendLine(Pad(e.id, 32) + Pad(c.name, 26)
                    + Pad(db.ToString("F1"), 9) + Pad(target.ToString("F0"), 6)
                    + Pad(gdb.ToString("+0.0;-0.0;0.0"), 9) + after.ToString("F1"));
            }
            e.clipGains = gains;
            e.volume = 1f;
            EditorUtility.SetDirty(lib);

            if (afters.Count > 1)
            {
                float mn = float.MaxValue, mx = float.MinValue;
                foreach (var a in afters) { if (a < mn) mn = a; if (a > mx) mx = a; }
                string cat = CatOf(e.id);
                if (!perCat.ContainsKey(cat)) perCat[cat] = new List<float>();
                perCat[cat].Add(mx - mn);
            }
        }

        AssetDatabase.SaveAssets();

        sb.AppendLine();
        sb.AppendLine("---- 汇总 ----");
        sb.AppendLine("实测 clip = " + measured + "  无法测量 = " + failed);
        sb.AppendLine();
        sb.AppendLine("类别排序（目标 dBFS 从响到轻）：");
        foreach (var c in CATS)
        {
            sb.AppendLine("  " + Pad(c.prefix, 20) + Pad(c.target.ToString("F0"), 7) + c.note);
        }
        sb.AppendLine();
        sb.AppendLine("同事件内「变体之间」调后极差（越小越齐）：");
        foreach (var kv in perCat)
        {
            float mn = float.MaxValue, mx = float.MinValue;
            foreach (var v in kv.Value) { if (v < mn) mn = v; if (v > mx) mx = v; }
            sb.AppendLine("  " + Pad(kv.Key, 22) + "条数 " + Pad(kv.Value.Count.ToString(), 4)
                + " 最大极差 " + mx.ToString("F2") + " dB");
        }

        File.WriteAllText(Path.Combine(OutDir, "audiobalance.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[S5-5c] DONE");
    }

    static string Pad(string s, int n)
    {
        if (s == null) s = "";
        int w = 0; foreach (var ch in s) w += (ch > 0x2E80) ? 2 : 1;   // 中文按 2 列
        var r = new StringBuilder(s);
        while (w < n) { r.Append(' '); w++; }
        return r.ToString();
    }

    static string CatOf(string id)
    {
        foreach (var c in CATS) if (id.StartsWith(c.prefix)) return c.prefix;
        return "(其他)";
    }

    static float TargetOf(string id)
    {
        foreach (var c in CATS) if (id.StartsWith(c.prefix)) return c.target;
        return -15f;
    }

    /// <summary>50ms 短时 RMS 的峰值 → dBFS</summary>
    static bool Measure(AudioClip c, out float dbfs)
    {
        dbfs = -120f;
        try
        {
            int ch = Mathf.Max(1, c.channels);
            int n = c.samples;
            if (n <= 0) return false;
            var data = new float[n * ch];
            if (!c.GetData(data, 0)) return false;

            int win = Mathf.Max(64, Mathf.RoundToInt(c.frequency * WinMs / 1000f));
            double best = 0.0;
            for (int s = 0; s + win <= n; s += win / 2)
            {
                double acc = 0.0;
                for (int i = 0; i < win; i++)
                {
                    float v = 0f;
                    for (int k = 0; k < ch; k++) v += data[(s + i) * ch + k];
                    v /= ch;
                    acc += (double)v * v;
                }
                double rms = System.Math.Sqrt(acc / win);
                if (rms > best) best = rms;
            }
            if (n < win)
            {
                double acc = 0.0;
                for (int i = 0; i < n; i++)
                {
                    float v = 0f;
                    for (int k = 0; k < ch; k++) v += data[i * ch + k];
                    v /= ch; acc += (double)v * v;
                }
                best = System.Math.Sqrt(acc / Mathf.Max(1, n));
            }
            if (best <= 1e-7) return false;
            dbfs = (float)(20.0 * System.Math.Log10(best));
            return true;
        }
        catch { return false; }
    }
}
