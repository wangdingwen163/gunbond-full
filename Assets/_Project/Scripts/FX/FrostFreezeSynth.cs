using UnityEngine;

/// <summary>
/// 【P4-12 ③ · 独立件】霜冻命中时的「结冰」音 —— 替换 `SFX_Elem_Frost_Freeze` 那条素材。
///
/// 为什么单独做：鼎文原话「基础枪没有青蛙叫，只有点霜冻合成时才出现」。
///   这条线索把元凶钉死了 —— 基础枪不会走 `def.frostOnHit` 分支，只有霜冻融合枪每命中一次
///   就播一条库里的 `SFX_Elem_Frost_Freeze`（6KB ogg，低频"咕"一声）。3.75 发/秒命中同一目标，
///   连起来就是持续的青蛙叫，把新枪声整个盖住。
///   上一轮我只把它降到 0.55 并限流 —— 音色没变，所以还是青蛙。
///
/// 音色设计（0.12s，轻，只是"命中细节"不是主角）：
///   ① 结晶脆响：两次 2.2k~6kHz 带通噪声脉冲（0ms / 22ms），衰减极快
///   ② 玻片余韵：1.5kHz 正弦，45ms 内衰完 —— "冰面刚裂"的那种薄薄的嗡
///
/// 音量策略：RMS 标定 0.05（比开火音 0.125 低一半多），限流 0.13s / 最多 2 路。
/// 目的：**听得见冰碎了，但绝不抢枪声**。
/// </summary>
public static class FrostFreezeSynth
{
    const int SampleRate = 44100;
    const float Duration = 0.12f;
    const float TargetRms = 0.05f;
    const float MinInterval = 0.13f;
    const int MaxVoices = 2;

    static AudioClip clip;
    static AudioSource[] pool;
    static int next;
    static float lastPlay = -99f;

    static AudioClip Clip
    {
        get
        {
            if (clip == null) clip = Build();
            return clip;
        }
    }

    /// <summary>在世界坐标 pos 播一发结冰音（限流 + 2 路对象池）。</summary>
    public static void PlayAt(Vector3 pos, float volMul = 1f)
    {
        // 【A/B】GB_FROSTFREEZE_OLD=1 → 回到旧素材，方便对比
        if (System.Environment.GetEnvironmentVariable("GB_FROSTFREEZE_OLD") == "1")
        {
            SoundLibrary.PlayAtLimited("SFX_Elem_Frost_Freeze", pos, 0.55f, 0.16f, 2);
            return;
        }

        if (Time.unscaledTime - lastPlay < MinInterval) return;
        AudioClip c = Clip;
        if (c == null) return;

        EnsurePool();
        lastPlay = Time.unscaledTime;
        AudioSource s = pool[next];
        next = (next + 1) % pool.Length;
        s.transform.position = pos;
        s.Stop();
        s.pitch = Random.Range(0.92f, 1.10f);
        s.PlayOneShot(c, Mathf.Clamp01(volMul));
    }

    static void EnsurePool()
    {
        if (pool != null) return;

        var go = new GameObject("SFX_FrostFreezeSynth");
        Object.DontDestroyOnLoad(go);
        pool = new AudioSource[MaxVoices];
        for (int i = 0; i < pool.Length; i++)
        {
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;              // 3D：命中点在哪，声音就在哪
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 4f;
            a.maxDistance = 40f;
            a.volume = 1f;
            pool[i] = a;
        }
        Debug.Log("[③] 结冰音对象池就绪：" + MaxVoices + " 路 · 限流 " + MinInterval + "s · RMS 目标 " + TargetRms);
    }

    /// <summary>【自证】GB_FROSTFREEZETEST=1：启动就合成一次并导出 wav（试听用）。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void SelfTest()
    {
        if (System.Environment.GetEnvironmentVariable("GB_FROSTFREEZETEST") != "1") return;
        AudioClip c = Clip;
        if (c == null) { Debug.LogWarning("[③] 结冰音合成失败"); return; }

        var buf = new float[c.samples * c.channels];
        c.GetData(buf, 0);
        float peak = 0f, sq = 0f;
        for (int i = 0; i < buf.Length; i++) { peak = Mathf.Max(peak, Mathf.Abs(buf[i])); sq += buf[i] * buf[i]; }
        Debug.Log("[③] 结冰音自检：" + c.samples + " 采样 / " + Mathf.RoundToInt(1000f * c.samples / c.frequency)
            + "ms · 峰值 " + peak.ToString("F3") + " · RMS " + Mathf.Sqrt(sq / Mathf.Max(1, buf.Length)).ToString("F3"));

        if (System.Environment.GetEnvironmentVariable("GB_FROSTEXPORT") == "1")
        {
            try
            {
                string path = System.IO.Path.Combine(Application.dataPath, "..", "FrostFreeze.wav");
                FrostShotSynth.WriteWav(path, buf, c.frequency);
                Debug.Log("[③] 结冰音已导出：" + System.IO.Path.GetFullPath(path));
            }
            catch (System.Exception e) { Debug.LogWarning("[③] 结冰音导出失败：" + e.Message); }
        }
    }

    static AudioClip Build()
    {
        int n = Mathf.RoundToInt(SampleRate * Duration);
        var data = new float[n];
        var rnd = new System.Random(20261114);

        // ---------- ① 结晶脆响：两次带通噪声脉冲 ----------
        float[] starts = { 0f, 0.022f };
        for (int b = 0; b < starts.Length; b++)
        {
            int at = Mathf.RoundToInt(SampleRate * starts[b]);
            int len = Mathf.RoundToInt(SampleRate * 0.010f);
            float amp = b == 0 ? 0.55f : 0.38f;
            float lp = 0f, prev = 0f;
            for (int i = 0; i < len; i++)
            {
                int idx = at + i;
                if (idx >= n) break;
                float w = (float)(rnd.NextDouble() * 2.0 - 1.0);
                lp += (w - lp) * 0.55f;        // 6kHz 上限
                float bp = lp - prev;          // 差分 → 2.2kHz 下限
                prev = lp;
                float env = 1f - (float)i / len;
                data[idx] += bp * env * env * amp;
            }
        }

        // ---------- ② 玻片余韵：1.5kHz 薄嗡 ----------
        float ph = 0f;
        int ringStart = Mathf.RoundToInt(SampleRate * 0.004f);
        for (int i = ringStart; i < n; i++)
        {
            float t = (float)(i - ringStart) / SampleRate;
            ph += 2f * Mathf.PI * 1500f / SampleRate;
            data[i] += Mathf.Sin(ph) * Mathf.Exp(-t * 72f) * 0.16f;
        }

        // ---------- 收尾：淡入 1ms / 淡出 25ms + tanh + RMS 标定 ----------
        int fadeIn = Mathf.RoundToInt(SampleRate * 0.001f);
        int fadeOut = Mathf.RoundToInt(SampleRate * 0.025f);
        double sq0 = 0.0;
        for (int i = 0; i < n; i++) sq0 += data[i] * data[i];
        float rms0 = Mathf.Sqrt((float)(sq0 / Mathf.Max(1, n)));
        float drive = Mathf.Max(1f, TargetRms / Mathf.Max(0.0001f, rms0)) * 1.15f;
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

        var c = AudioClip.Create("SFX_FrostFreeze_Synth", n, 1, SampleRate, false);
        c.SetData(data, 0);

        double sq2 = 0.0; float pk2 = 0f;
        for (int i = 0; i < n; i++) { sq2 += data[i] * data[i]; pk2 = Mathf.Max(pk2, Mathf.Abs(data[i])); }
        Debug.Log("[③] 结冰音已合成：" + (Duration * 1000f).ToString("F0") + "ms / " + n + " 采样"
            + " · 两次结晶脆响（2.2k~6kHz）+ 1.5kHz 余韵"
            + " · 峰值 " + pk2.ToString("F2") + " / RMS " + Mathf.Sqrt((float)(sq2 / Mathf.Max(1, n))).ToString("F3")
            + "（目标 " + TargetRms.ToString("F3") + "，比开火音 0.125 低一半多）");
        return c;
    }
}
