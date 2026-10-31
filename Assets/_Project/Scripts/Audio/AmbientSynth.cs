using UnityEngine;

/// <summary>【P4-4 · 三轮】环境音合成器（2026-10-31）
///
/// 为什么程序化：项目里没有可用的、授权明确的雨/风/雷素材。
///   运行时合成波形 = 零外部素材、零授权风险、零体积（不占包）。
///
/// 三条技术要点（不这么做就会「咔」或「像静电」）：
///   ① 循环必须无缝：生成 n+fade 个采样，把尾巴折进开头做交叉淡化（Loopify）。
///   ② 噪声必须滤波：纯白噪声在 44.1k 下是刺耳的「嘶」；雨要低通，风要更低的低通 + 慢速摆动。
///   ③ 音量自己压：合成完统一归一化到 0.85 峰值，避免不同层忽大忽小。
/// </summary>
public static class AmbientSynth
{
    const int SR = 44100;

    // ---------------------------------------------------------------- 公共

    static AudioClip Make(string name, float[] data, bool loop)
    {
        Normalize(data, 0.85f);
        var c = AudioClip.Create(name, data.Length, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }

    static void Normalize(float[] d, float peak)
    {
        float m = 0f;
        for (int i = 0; i < d.Length; i++) { float v = Mathf.Abs(d[i]); if (v > m) m = v; }
        if (m < 1e-6f) return;
        float k = peak / m;
        for (int i = 0; i < d.Length; i++) d[i] *= k;
    }

    /// <summary>把「n + fade」的缓冲折成「n」的无缝循环（尾巴淡入到开头）。</summary>
    static float[] Loopify(float[] raw, int n, int fade)
    {
        var o = new float[n];
        for (int i = 0; i < n; i++) o[i] = raw[i];
        for (int i = 0; i < fade; i++)
        {
            float t = (float)i / fade;              // 0 → 1
            o[i] = raw[i] * t + raw[n + i] * (1f - t);
        }
        return o;
    }

    /// <summary>一阶低通</summary>
    static float LP(ref float z, float x, float fc)
    {
        float a = 1f - Mathf.Exp(-2f * Mathf.PI * fc / SR);
        z += a * (x - z);
        return z;
    }

    /// <summary>一阶高通（用于去掉低频轰鸣，让雨/风更「薄」）</summary>
    static float HP(ref float z, float x, float fc)
    {
        float a = 1f - Mathf.Exp(-2f * Mathf.PI * fc / SR);
        z += a * (x - z);
        return x - z;
    }

    // ---------------------------------------------------------------- 雨（L2）

    /// <summary>细雨：低通白噪声 + 极慢的疏密起伏。4.5 秒循环。</summary>
    public static AudioClip Rain(int seed)
    {
        int n = (int)(SR * 4.5f), fade = (int)(SR * 0.35f);
        var raw = new float[n + fade];
        var rnd = new System.Random(seed);
        float z1 = 0f, z2 = 0f, zh = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            // 两级低通 ~ 更柔的雨幕；再高通切掉闷响
            float s = LP(ref z1, w, 5200f);
            s = LP(ref z2, s, 2600f);
            s = HP(ref zh, s, 220f);
            // 疏密起伏：0.17Hz 的慢摆（雨不会像白噪声那么平）
            float t = (float)i / SR;
            float am = 0.80f + 0.20f * Mathf.Sin(t * 2f * Mathf.PI * 0.17f);
            // 偶尔的「大颗雨点」：稀疏脉冲
            if (rnd.NextDouble() < 0.00035) am *= 1.7f;
            raw[i] = s * am;
        }
        return Make("amb_rain", Loopify(raw, n, fade), true);
    }

    // ---------------------------------------------------------------- 风（L3 / L4 / L5）

    /// <summary>风：褐噪声 + 摆动低通 + 阵风包络。
    /// baseCut 越低越「闷」，gust 越大起伏越明显。</summary>
    public static AudioClip Wind(int seed, float baseCut, float gustRate, float length)
    {
        int n = (int)(SR * length), fade = (int)(SR * 0.4f);
        var raw = new float[n + fade];
        var rnd = new System.Random(seed);
        float brown = 0f, z1 = 0f, z2 = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            brown = (brown + 0.02f * w) / 1.02f;            // 积分成褐噪声（风的「厚」）
            float t = (float)i / SR;
            float lfo = 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * gustRate);
            float cut = baseCut * (0.55f + 0.95f * lfo);
            float s = LP(ref z1, brown * 6f, cut);
            s = LP(ref z2, s, cut * 1.6f);
            float am = 0.45f + 0.55f * lfo;                  // 阵风：弱→强
            raw[i] = s * am;
        }
        return Make("amb_wind", Loopify(raw, n, fade), true);
    }

    // ---------------------------------------------------------------- 雷（L3）

    /// <summary>闷雷：先一声短「裂」，再拖 3 秒的低频轰鸣。一次性，不循环。</summary>
    public static AudioClip Thunder(int seed)
    {
        int n = (int)(SR * 3.6f);
        var d = new float[n];
        var rnd = new System.Random(seed);
        float zc = 0f, zr = 0f, zr2 = 0f, zh = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);

            // ① 起头的「裂」：0~0.12s 的高频噪声，快速衰减
            float crackEnv = Mathf.Exp(-t * 34f) * Mathf.Clamp01(t * 120f);
            float crack = HP(ref zh, w, 1400f) * crackEnv * 0.55f;

            // ② 主体轰鸣：极低频噪声，长衰减 + 内部起伏
            float rumbleEnv = Mathf.Clamp01(t * 9f) * Mathf.Exp(-t * 1.05f);
            float rumble = LP(ref zr, w, 150f);
            rumble = LP(ref zr2, rumble, 90f);
            float shiver = 0.7f + 0.3f * Mathf.Sin(t * 2f * Mathf.PI * 7.3f);
            rumble *= rumbleEnv * shiver * 9f;

            d[i] = crack + rumble;
        }
        // 尾部强制归零，避免一次性音结束时「咔」
        int tail = (int)(SR * 0.25f);
        for (int i = 0; i < tail && i < n; i++) d[n - 1 - i] *= (float)i / tail;
        return Make("amb_thunder", d, false);
    }

    // ---------------------------------------------------------------- 低频压（L5）

    /// <summary>极低频的「空间呼吸」：听不出是风，只让人觉得空间很大、很冷。</summary>
    public static AudioClip Rumble(int seed)
    {
        int n = (int)(SR * 8f), fade = (int)(SR * 0.6f);
        var raw = new float[n + fade];
        var rnd = new System.Random(seed);
        float z1 = 0f, z2 = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            float t = (float)i / SR;
            float s = LP(ref z1, w, 75f);
            s = LP(ref z2, s, 55f);
            // 两个不同频率的慢摆叠在一起 → 听起来「不循环」
            float am = 0.62f + 0.24f * Mathf.Sin(t * 2f * Mathf.PI * 0.055f)
                            + 0.14f * Mathf.Sin(t * 2f * Mathf.PI * 0.021f + 1.7f);
            raw[i] = s * am;
        }
        return Make("amb_rumble", Loopify(raw, n, fade), true);
    }
}
