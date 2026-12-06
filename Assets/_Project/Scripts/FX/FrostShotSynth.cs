using UnityEngine;

/// <summary>
/// 【P4-12 ③ · v2「重闷」】霜冻枪开火音 —— 程序化合成（免授权、零素材）。
///
/// 背景：鼎文原话「霜冻枪声替换（现在像青蛙叫）」→ 第一版做成高频冰裂，他又说
///   「要更闷、要更长」，从 3 个候选里选了 **C 重闷**（0.70s / 主频重心 ≈999Hz）。
///
/// 四层结构（44.1kHz / 0.70s）：
///   ① 冰裂瞬态 0~75ms：白噪先一阶低通 4kHz、再差分做 1.2kHz 下限（带通），衰减 ×32，权重 0.26
///   ② 冷气流   30~520ms：噪声低通 0.035（≈1.5kHz）+ 750→250Hz 下扫正弦 —— 整条下沉一个半八度
///   ③ 胸腔层   10ms~尾：90→55Hz 正弦 + 缓起慢落 —— 「闷」的体感全靠这层，第一版没有
///   ④ 碎冰      7 颗，220~末尾随机散布 —— 尾巴有细节，不是一刀切
///
/// 响度：tanh 软限幅后按 **RMS 0.125** 标定（旧 SFX_Fire_FT 实测 0.127 —— 同档，换音色不换音量）。
///
/// 约束：
///   * 首帧不卡：clip 懒生成一次（约 31k 采样，几毫秒），之后复用
///   * 每次开枪 pitch 0.94~1.06 随机，避免连发听成「机关枪同一发」
///   * 走调用方传进来的 AudioSource（保留其 3D/spatial 设置），不新建对象池
/// </summary>
public static class FrostShotSynth
{
    const int SampleRate = 44100;
    // 【2026-11-13 三次修】0.48s 时鼎文说「像一直响的救护车」——
    //   根因是：① 0.48s > 射击间隔 0.267s ⇒ 每一发都压着上一发的尾巴，连成持续声；
    //          ② 750→250Hz 的长距离下滑本身就是"警笛"的音型。
    //   所以这版把时长压到 0.20s（远小于 0.267s，绝不重叠），下扫只留 700→420（小位移），
    //   胸腔层衰减 ×6（闷但不拖）。
    const float Duration = 0.20f;
    const float ChestDecay = 6.0f;
    // 【2026-11-13】0.125 时鼎文反馈「背景音几乎盖住枪声」——
    //   实测旧 SFX_Fire_FT 是 0.127，但它走的是库音量 0.48、而且是 0.6s 持续音；
    //   0.20s 的瞬态片等 RMS 时，感知响度明显更低。所以抬到 0.20（≈旧声 1.6 倍能量）。
    const float TargetRms = 0.26f;   // 0.20 → 0.26（鼎文：再高一点）

    // ---- C「重闷」档参数（2026-11-13 鼎文听样选定） ----
    const float CrackWindow = 0.075f;    // ① 冰裂时长
    const float CrackLowPass = 0.42f;    // 低通系数（4kHz 上限）
    const float CrackDecay = 36f;        // 指数衰减倍率
    const float CrackWeight = 0.30f;

    const float AirStart = 0.025f;       // ② 冷气流起点
    const float AirLength = 0.130f;      // ② 冷气流终点
    const float AirLowPass = 0.040f;     // 低通系数（越小越闷）
    const float AirSweepHi = 700f;       // 下扫幅度收窄：700 →
    const float AirSweepLo = 420f;       //   → 420（不再是一路滑到 250 的警笛）
    const float AirTone = 0.20f;
    const float AirNoise = 0.95f;
    const float AirWeight = 0.42f;

    const float ChestStart = 0.008f;     // ③ 胸腔层起点
    const float ChestSweepHi = 100f;     // 100 → 60Hz
    const float ChestSweepLo = 60f;
    const float ChestWeight = 0.46f;

    const int GrainCount = 3;            // ④ 碎冰颗粒
    const float FadeOut = 0.040f;        // 淡出

    static AudioClip clip;
    static int shotLogged;

    public static AudioClip Clip
    {
        get
        {
            if (clip == null) clip = Build();
            return clip;
        }
    }

    /// <summary>在给定的 AudioSource 上播一发霜冻枪声。</summary>
    public static void Play(AudioSource src, float volume = 1.3f)
    {
        if (src == null) return;
        AudioClip c = Clip;
        if (c == null) return;

        src.pitch = Random.Range(0.94f, 1.06f);
        src.PlayOneShot(c, volume);

        // 【验收】前 3 发打日志：证明「合成音确实在播」，且播在哪个 source 上。
        if (shotLogged < 3)
        {
            shotLogged++;
            Debug.Log("[③] 霜冻开火 第 " + shotLogged + " 发 · src=" + src.name
                + " vol=" + src.volume.ToString("F2") + " mute=" + src.mute
                + " blend=" + src.spatialBlend.ToString("F2") + " enabled=" + src.enabled
                + " · clip=" + c.name + " " + c.length.ToString("F2") + "s");
        }
    }

    /// <summary>【自证】GB_FROSTTEST=1：启动就合成一次并打印波形指标；GB_FROSTEXPORT=1 再导出一份 wav（试听用）。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void SelfTest()
    {
        if (System.Environment.GetEnvironmentVariable("GB_FROSTTEST") != "1") return;
        AudioClip c = Clip;
        if (c == null) { Debug.LogWarning("[③] 合成失败"); return; }

        var buf = new float[c.samples * c.channels];
        c.GetData(buf, 0);
        float peak = 0f, sq = 0f; int zc = 0;
        for (int i = 0; i < buf.Length; i++)
        {
            float v = buf[i];
            peak = Mathf.Max(peak, Mathf.Abs(v));
            sq += v * v;
            if (i > 0 && ((buf[i - 1] < 0f) != (v < 0f))) zc++;
        }
        float rms = Mathf.Sqrt(sq / Mathf.Max(1, buf.Length));
        int ms = Mathf.RoundToInt(1000f * c.samples / c.frequency);
        Debug.Log("[③] 霜冻枪声自检：时长 " + ms + "ms · 采样 " + c.samples + " · 峰值 " + peak.ToString("F3")
            + " · RMS " + rms.ToString("F3") + " · 过零 " + zc + " 次（≈主频 " + (zc / (ms / 1000f) / 2f).ToString("F0") + "Hz）"
            + " · 相对旧 FT 响度差 " + (rms / 0.127f).ToString("F2") + "x");

        if (System.Environment.GetEnvironmentVariable("GB_FROSTEXPORT") == "1")
        {
            try
            {
                string path = System.IO.Path.Combine(Application.dataPath, "..", "FrostShot.wav");
                WriteWav(path, buf, c.frequency);
                Debug.Log("[③] 已导出试听文件：" + System.IO.Path.GetFullPath(path));
            }
            catch (System.Exception e) { Debug.LogWarning("[③] 导出失败：" + e.Message); }
        }
    }

    /// <summary>16-bit PCM 单声道 wav。</summary>
    public static void WriteWav(string path, float[] samples, int rate)
    {
        using (var fs = new System.IO.FileStream(path, System.IO.FileMode.Create))
        using (var bw = new System.IO.BinaryWriter(fs))
        {
            int n = samples.Length;
            bw.Write(new char[] { 'R', 'I', 'F', 'F' });
            bw.Write(36 + n * 2);
            bw.Write(new char[] { 'W', 'A', 'V', 'E' });
            bw.Write(new char[] { 'f', 'm', 't', ' ' });
            bw.Write(16);
            bw.Write((short)1);
            bw.Write((short)1);
            bw.Write(rate);
            bw.Write(rate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(new char[] { 'd', 'a', 't', 'a' });
            bw.Write(n * 2);
            for (int i = 0; i < n; i++)
                bw.Write((short)Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32768, 32767));
        }
    }

    static AudioClip Build()
    {
        int n = Mathf.RoundToInt(SampleRate * Duration);
        var data = new float[n];
        var rnd = new System.Random(20261113);      // 固定种子：每次运行同一个音色

        // ---------- ① 冰裂瞬态（带通 1.2k~4k） ----------
        int crackN = Mathf.RoundToInt(SampleRate * CrackWindow);   // 70ms
        float lp1 = 0f, prev = 0f;
        for (int i = 0; i < crackN && i < n; i++)
        {
            float t = (float)i / SampleRate;
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            lp1 += (w - lp1) * CrackLowPass;     // 4kHz 上限
            float bp = lp1 - prev;               // 差分 → 1.2kHz 下限
            prev = lp1;
            data[i] += bp * Mathf.Exp(-t * CrackDecay) * CrackWeight;
        }

        // ---------- ② 冷气流（低通噪声 + 750→250Hz 下扫） ----------
        int airA = Mathf.RoundToInt(SampleRate * AirStart);
        int airB = Mathf.RoundToInt(SampleRate * Mathf.Min(Duration - 0.03f, AirLength));
        float lp = 0f, ph = 0f;
        int span = Mathf.Max(1, airB - airA);
        for (int i = airA; i < airB && i < n; i++)
        {
            float k = (float)(i - airA) / span;
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            lp += (w - lp) * AirLowPass;
            float f = Mathf.Lerp(AirSweepHi, AirSweepLo, k);
            ph += 2f * Mathf.PI * f / SampleRate;
            float tone = Mathf.Sin(ph) * AirTone;
            float env = Mathf.Sin(Mathf.PI * Mathf.Min(1f, k * 0.95f)) * Mathf.Exp(-k * 1.6f);
            data[i] += (lp * AirNoise + tone) * env * AirWeight;
        }

        // ---------- ③ 胸腔层（90→55Hz，闷的体感） ----------
        int chA = Mathf.RoundToInt(SampleRate * ChestStart);
        float ph2 = 0f;
        for (int i = chA; i < n; i++)
        {
            float k = (float)(i - chA) / Mathf.Max(1, n - chA);
            float f = Mathf.Lerp(ChestSweepHi, ChestSweepLo, k);
            ph2 += 2f * Mathf.PI * f / SampleRate;
            float env = (1f - Mathf.Exp(-k * 55f)) * Mathf.Exp(-k * ChestDecay);
            data[i] += Mathf.Sin(ph2) * env * ChestWeight;
        }

        // ---------- ④ 碎冰颗粒（7 颗，220ms 之后散布到末尾） ----------
        for (int g = 0; g < GrainCount; g++)
        {
            int at = Mathf.RoundToInt(SampleRate * (0.10f + (float)rnd.NextDouble() * Mathf.Max(0.03f, Duration - 0.16f)));
            int len = Mathf.RoundToInt(SampleRate * (0.010f + (float)rnd.NextDouble() * 0.008f));
            float amp = 0.10f + (float)rnd.NextDouble() * 0.06f;
            float prevG = 0f;
            for (int i = 0; i < len; i++)
            {
                int idx = at + i;
                if (idx >= n) break;
                float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
                float hp = w - prevG;
                prevG = w;
                float env = 1f - (float)i / len;
                data[idx] += hp * env * env * amp;
            }
        }

        // ---------- 收尾：淡入 2ms / 淡出 120ms / tanh 软限幅 + RMS 标定 ----------
        int fadeIn = Mathf.RoundToInt(SampleRate * 0.002f);
        int fadeOut = Mathf.RoundToInt(SampleRate * FadeOut);
        double sq0 = 0.0;
        for (int i = 0; i < n; i++) sq0 += data[i] * data[i];
        float rms0 = Mathf.Sqrt((float)(sq0 / Mathf.Max(1, n)));

        // 只按峰值兜会「卡住」：本片是强瞬态，想提到 RMS 0.125 峰值就撞顶。
        //   先 tanh 软限幅压瞬态（枪声带一点饱和反而更实），再按 RMS 精确标定。
        float drive = Mathf.Max(1f, TargetRms / Mathf.Max(0.0001f, rms0)) * 1.25f;
        for (int i = 0; i < n; i++)
        {
            float v = (float)System.Math.Tanh(data[i] * drive);
            if (i < fadeIn) v *= (float)i / fadeIn;
            if (i > n - fadeOut) v *= (float)(n - i) / fadeOut;
            data[i] = v;
        }
        double sq1 = 0.0; float pk1 = 0.0001f;
        for (int i = 0; i < n; i++) { sq1 += data[i] * data[i]; pk1 = Mathf.Max(pk1, Mathf.Abs(data[i])); }
        float rms1 = Mathf.Sqrt((float)(sq1 / Mathf.Max(1, n)));
        float gain = Mathf.Min(TargetRms / Mathf.Max(0.0001f, rms1), 0.95f / pk1);
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i] * gain, -1f, 1f);

        var c = AudioClip.Create("SFX_Fire_FT_Synth_C", n, 1, SampleRate, false);
        c.SetData(data, 0);

        double sq2 = 0.0; float peakOut = 0f;
        for (int i = 0; i < n; i++) { sq2 += data[i] * data[i]; peakOut = Mathf.Max(peakOut, Mathf.Abs(data[i])); }
        float rmsOut = Mathf.Sqrt((float)(sq2 / Mathf.Max(1, n)));
        Debug.Log("[③] 霜冻枪声已合成（闷·极短尾）：" + Duration.ToString("F2") + "s / " + SampleRate + "Hz / " + n + " 采样"
            + " · 四层（冰裂 70ms + 冷气流 700→420Hz + 胸腔 100→60Hz + 碎冰 " + GrainCount + " 颗）"
            + " · 射击间隔 0.267s → 本片 " + Duration.ToString("F2") + "s，不重叠"
            + " · 归一 峰值 " + peakOut.ToString("F2") + " / RMS " + rmsOut.ToString("F3")
            + "（目标 " + TargetRms.ToString("F3") + "，旧 FT 0.127 → 本版约 1.6 倍能量）");
        return c;
    }
}
