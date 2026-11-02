using UnityEngine;

/// <summary>【P4-4 · 三轮】环境音合成器（2026-10-31）
///
/// 为什么程序化：项目里没有可用的、授权明确的雨/风/雷素材。
///   运行时合成波形 = 零外部素材、零授权风险、零体积（不占包）。
///
/// 三条技术要点（不这么做就会「咔」或「像静电」）：
///   ① 循环必须无缝：生成 n+fade 个采样，把尾巴折进开头做交叉淡化（Loopify）。
///   ② 噪声必须滤波：纯白噪声在 44.1k 下是刺耳的「嘶」；雨要低通，风要更低的低通 + 慢速摆动。
///   ③ 音量自己压：合成完统一归一化，避免不同层忽大忽小。
///
/// ★【五轮 · 2026-10-31 鼎文实测】「只听得见 L2 的雨」
///   根因：L3/L4/L5 的能量几乎全在 400Hz 以下；笔电/手机喇叭 100Hz 以下几乎不发声。
///   雨的 LP 到 2600Hz ⇒ 有中高频，才活得下来。
///   ⇒ 两条修法：
///     (a) 给风/雷/低频加「中高频层」（700~3200 / 220~1400 / 120~420+600~2000）；
///     (b) **分量各自定标再相加** —— 低通噪声的峰值远大于高频层，
///         若整段按峰值归一化，高频层会被压到听不见（第一次修复就栽在这）。
/// </summary>
public static class AmbientSynth
{
    const int SR = 44100;

    // ---------------------------------------------------------------- 公共

    static AudioClip Make(string name, float[] data, bool loop, float peak = 0.85f)
    {
        Scale(data, peak);
        return MakeRaw(name, data, loop);
    }

    static AudioClip MakeRaw(string name, float[] data, bool loop)
    {
        Limit(data, 0.97f);
        var c = AudioClip.Create(name, data.Length, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>归一到指定峰值（会放大）</summary>
    static void Scale(float[] d, float peak)
    {
        float m = 0f;
        for (int i = 0; i < d.Length; i++) { float v = Mathf.Abs(d[i]); if (v > m) m = v; }
        if (m < 1e-6f) return;
        float k = peak / m;
        for (int i = 0; i < d.Length; i++) d[i] *= k;
    }

    /// <summary>只在超过上限时整体压（不放大）</summary>
    static void Limit(float[] d, float ceil)
    {
        float m = 0f;
        for (int i = 0; i < d.Length; i++) { float v = Mathf.Abs(d[i]); if (v > m) m = v; }
        if (m <= ceil || m < 1e-6f) return;
        float k = ceil / m;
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

    /// <summary>风：褐噪声（低频「厚度」）+ 空气层（中高频「呼啸」）+ 阵风包络。
    /// baseCut 越低越「闷」，gust 越大起伏越明显，airMix 越大越「尖」。
    ///
    /// ★【五轮】airMix = 空气层（700~3200Hz）相对于低频层的电平。默认 0.42：
    ///   再低就被低频掩蔽（小喇叭上等于静音）；airMix=0 可复现旧版做 A/B。</summary>
    public static AudioClip Wind(int seed, float baseCut, float gustRate, float length, float airMix = 0.90f, float airLo = 300f, float airHi = 1800f)
    {
        int n = (int)(SR * length), fade = (int)(SR * 0.4f);
        int len = n + fade;
        var lo = new float[len];
        var hi = new float[len];
        var rnd = new System.Random(seed);
        float brown = 0f, z1 = 0f, z2 = 0f, za = 0f, zb = 0f, zc = 0f;
        for (int i = 0; i < len; i++)
        {
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            brown = (brown + 0.02f * w) / 1.02f;            // 积分成褐噪声（风的「厚」）
            float t = (float)i / SR;
            float lfo = 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * gustRate);
            float cut = baseCut * (0.55f + 0.95f * lfo);
            float s = LP(ref z1, brown * 6f, cut);
            s = LP(ref z2, s, cut * 1.6f);
            lo[i] = s * (0.45f + 0.55f * lfo);               // 阵风：弱→强

            // 空气层：跟着阵风同起同落，不做成静止嘶声。
            // 二阶低通（LP 两次）：一阶在 3.2k 之上还会漏很多「嘶」到 >4k，全是噪声不做功。
            float air = HP(ref za, w, airLo);
            air = LP(ref zb, air, airHi);
            air = LP(ref zc, air, airHi);
            hi[i] = air * (0.55f + 0.45f * lfo);
        }

        // ★ 分量各自定标：否则低频的大峰值会把空气层压到听不见
        Scale(lo, 0.62f);
        Scale(hi, 0.62f * airMix);
        var raw = new float[len];
        for (int i = 0; i < len; i++) raw[i] = lo[i] + hi[i];
        return MakeRaw("amb_wind", Loopify(raw, n, fade), true);
    }

    // ---------------------------------------------------------------- 雷（L3）

    /// <summary>闷雷：短「裂」+ 中频「实体」+ 长低频轰鸣。一次性，不循环。
    /// 【五轮】旧版只有 &lt;150Hz 轰鸣 ⇒ 小喇叭上等于静音（只剩 0.12s 的「咔」）。
    ///   bodyMix = 中频（220~1400Hz）相对电平；bodyMix=0 复现旧版。</summary>
    public static AudioClip Thunder(int seed, float bodyMix = 1.0f)
    {
        int n = (int)(SR * 3.6f);
        var crack = new float[n];
        var body = new float[n];
        var rum = new float[n];
        var rnd = new System.Random(seed);
        float zh = 0f, zr = 0f, zr2 = 0f, zb1 = 0f, zb2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);

            // ① 起头的「裂」：0~0.12s 的高频噪声，快速衰减
            float crackEnv = Mathf.Exp(-t * 34f) * Mathf.Clamp01(t * 120f);
            crack[i] = HP(ref zh, w, 1400f) * crackEnv;

            // ② 中频「实体」：0.02s 起、约 1.2s 衰减的 220~1400Hz 滚动噪声
            float bodyEnv = Mathf.Clamp01(t * 16f) * Mathf.Exp(-t * 2.1f);
            float b = HP(ref zb1, w, 220f);
            b = LP(ref zb2, b, 1400f);
            body[i] = b * bodyEnv;

            // ③ 低频轰鸣：长衰减 + 内部起伏
            float rumbleEnv = Mathf.Clamp01(t * 9f) * Mathf.Exp(-t * 1.05f);
            float r = LP(ref zr, w, 150f);
            r = LP(ref zr2, r, 90f);
            float shiver = 0.7f + 0.3f * Mathf.Sin(t * 2f * Mathf.PI * 7.3f);
            rum[i] = r * rumbleEnv * shiver;
        }

        Scale(crack, 0.55f);
        Scale(body, 0.80f * bodyMix);
        Scale(rum, 0.80f);
        var d = new float[n];
        for (int i = 0; i < n; i++) d[i] = crack[i] + body[i] + rum[i];

        // 尾部强制归零，避免一次性音结束时「咔」
        int tail = (int)(SR * 0.25f);
        for (int i = 0; i < tail && i < n; i++) d[n - 1 - i] *= (float)i / tail;
        return MakeRaw("amb_thunder", d, false);
    }

    // ---------------------------------------------------------------- 低频压（L5）

    /// <summary>极低频的「空间呼吸」：听不出是风，只让人觉得空间很大、很冷。
    /// 【五轮】旧版是 75Hz→55Hz 两级低通 ⇒ 只有耳机才听得见。
    ///   midMix = 可闻层（120~420Hz 窄带 + 600~2000Hz 极轻空气）；midMix=0 复现旧版。</summary>
    public static AudioClip Rumble(int seed, float midMix = 1.00f)
    {
        int n = (int)(SR * 8f), fade = (int)(SR * 0.6f);
        int len = n + fade;
        var sub = new float[len];
        var mid = new float[len];
        var air = new float[len];
        var rnd = new System.Random(seed);
        float z1 = 0f, z2 = 0f, zm1 = 0f, zm2 = 0f, zm3 = 0f, za1 = 0f, za2 = 0f, za3 = 0f;
        for (int i = 0; i < len; i++)
        {
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            float t = (float)i / SR;
            float s = LP(ref z1, w, 75f);
            s = LP(ref z2, s, 55f);
            float am = 0.62f + 0.24f * Mathf.Sin(t * 2f * Mathf.PI * 0.055f)
                            + 0.14f * Mathf.Sin(t * 2f * Mathf.PI * 0.021f + 1.7f);
            sub[i] = s * am;

            // 可闻层：大空间的「嗡」落在 120~420Hz，小喇叭能推出来
            float m = HP(ref zm1, w, 200f);
            m = LP(ref zm2, m, 700f);
            m = LP(ref zm3, m, 700f);
            float breath = 0.55f + 0.45f * Mathf.Sin(t * 2f * Mathf.PI * 0.033f + 0.6f);
            mid[i] = m * breath;

            float a = HP(ref za1, w, 600f);
            a = LP(ref za2, a, 2000f);
            a = LP(ref za3, a, 2000f);
            air[i] = a * breath;
        }

        Scale(sub, 0.55f);
        Scale(mid, 0.55f * midMix);
        Scale(air, 0.10f);
        var raw = new float[len];
        for (int i = 0; i < len; i++) raw[i] = sub[i] + mid[i] + air[i];
        return MakeRaw("amb_rumble", Loopify(raw, n, fade), true);
    }

    // ---------------------------------------------------------------- 进场音（L3 / L4）

    /// <summary>【P4-4 六轮 · 2026-11-01】换层的「3 秒记忆点」。
    /// 为什么需要：全程背景音是宽频低能量，被枪声/命中音掩蔽，抬音量只会「安静时吵、开打时没有」。
    /// 进层时有准备时间、没有枪声 ⇒ 这 2.8 秒一定听得到，「换了地方」就记在这一刻。
    /// 写法：噪声渐强→渐弱（风感）+ 一个下滑的低频「咚」（空间感）。</summary>
    public static AudioClip EntryCue(int lv)
    {
        int n = (int)(SR * 3.4f);
        var d = new float[n];
        var rnd = new System.Random(9100 + lv);
        float z1 = 0f, z2 = 0f;
        // L3 闷、L4 尖、L5 深
        float f0 = lv == 4 ? 700f : (lv == 5 ? 220f : 340f);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / SR;
            float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
            float env = Mathf.Clamp01(t / 0.60f) * Mathf.Exp(-Mathf.Max(0f, t - 0.60f) * 1.5f);
            float s = HP(ref z2, w, f0 * 0.55f);
            s = LP(ref z1, s, f0 * 3.0f);
            float thump = Mathf.Sin(2f * Mathf.PI * (72f - 20f * Mathf.Min(t, 1f)) * t)
                        * Mathf.Exp(-t * 3.0f) * Mathf.Clamp01(t * 40f);
            // 【v0.2cw】两记「敲门」：132/176Hz 在笔电喇叭上等于静音（实测鼎文完全听不到）。
            //   移到 540/680Hz（人耳最敏感区），并加一层八度泛音让它在小喇叭上更“硬”。
            float knock = 0f;
            float k1 = t - 0.25f, k2 = t - 1.05f;
            if (k1 > 0f)
                knock += Mathf.Sin(2f * Mathf.PI * 540f * k1) * Mathf.Exp(-k1 * 16f)
                       + Mathf.Sin(2f * Mathf.PI * 1080f * k1) * Mathf.Exp(-k1 * 26f) * 0.45f;
            if (k2 > 0f)
                knock += (Mathf.Sin(2f * Mathf.PI * 680f * k2) * Mathf.Exp(-k2 * 12f)
                       + Mathf.Sin(2f * Mathf.PI * 1360f * k2) * Mathf.Exp(-k2 * 22f) * 0.45f) * 0.8f;
            d[i] = s * env * 1.35f + thump * 0.55f + knock * 0.75f;
        }
        return Make("amb_entry" + lv, d, false, 0.98f);
    }

    // ---------------------------------------------------------------- 自证（P4-4 五轮）

    public static float[] Samples(AudioClip c)
    {
        if (c == null || c.samples == 0) return new float[0];
        var buf = new float[c.samples * c.channels];
        if (!c.GetData(buf, 0)) return new float[0];
        return buf;
    }

    static float RmsOf(float[] d)
    {
        if (d.Length == 0) return 0f;
        double acc = 0;
        for (int i = 0; i < d.Length; i++) acc += d[i] * (double)d[i];
        return Mathf.Sqrt((float)(acc / d.Length));
    }

    /// <summary>FFT 分频段能量报告（互不重叠，百分比和 = 100）。
    /// ★ 判据：**400~4000Hz 功率占比** = 「小喇叭可闻度」。
    /// 一阶滤波器分频会互相泄漏（五个百分比能加出 208%），所以必须用 FFT。</summary>
    public static string Bands(AudioClip c)
    {
        var d = Samples(c);
        if (d.Length == 0) return "null";

        int N = 16384;
        while (N > d.Length && N > 1024) N >>= 1;
        int[] starts = { 0, Mathf.Max(0, (d.Length - N) / 2), Mathf.Max(0, d.Length - N) };
        int best = starts[0]; float bestR = -1f;
        foreach (int st in starts)
        {
            if (st + N > d.Length) continue;
            var seg = new float[N];
            System.Array.Copy(d, st, seg, 0, N);
            float r = RmsOf(seg);
            if (r > bestR) { bestR = r; best = st; }
        }

        // Hann 窗
        var re = new float[N];
        var im = new float[N];
        for (int i = 0; i < N; i++)
        {
            double w = 0.5 - 0.5 * System.Math.Cos(2.0 * System.Math.PI * i / (N - 1));
            re[i] = (float)(d[best + i] * w);
        }
        Fft(re, im);

        double p1 = 0, p2 = 0, p3 = 0, p4 = 0, p5 = 0;
        for (int i = 1; i < N / 2; i++)
        {
            double f = (double)i * SR / N;
            double p = re[i] * (double)re[i] + im[i] * (double)im[i];
            if (f < 120) p1 += p;
            else if (f < 400) p2 += p;
            else if (f < 1200) p3 += p;
            else if (f < 4000) p4 += p;
            else p5 += p;
        }
        double tot = p1 + p2 + p3 + p4 + p5;
        if (tot < 1e-12) return "silent";
        return string.Format("rms={0:F3} <120:{1:F0}% 120-400:{2:F0}% 400-1.2k:{3:F0}% 1.2-4k:{4:F0}% >4k:{5:F0}% | 可闻度={6:F0}%",
            RmsOf(d), p1 / tot * 100, p2 / tot * 100, p3 / tot * 100, p4 / tot * 100, p5 / tot * 100,
            (p3 + p4) / tot * 100);
    }

    /// <summary>原地基-2 FFT（N 必须是 2 的幂）</summary>
    static void Fft(float[] re, float[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { float t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2.0 * System.Math.PI / len;
            float wr = (float)System.Math.Cos(ang), wi = (float)System.Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                float cr = 1f, ci = 0f;
                for (int k = 0; k < len / 2; k++)
                {
                    int a = i + k, b = i + k + len / 2;
                    float tr = re[b] * cr - im[b] * ci;
                    float ti = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - tr; im[b] = im[a] - ti;
                    re[a] += tr; im[a] += ti;
                    float nr = cr * wr - ci * wi;
                    ci = cr * wi + ci * wr; cr = nr;
                }
            }
        }
    }
}
