using UnityEngine;

/// <summary>【P4-4 · 三轮】分层环境音（2026-10-31）
///
/// 鼎文的判断很对：L5 怪多、画面本来就乱 → **氛围该让位给战斗，改用声音来做「换地方」**。
///   所以这一版把「季节」的视觉预算砍掉一半，把区分度挪到耳朵上：
///
///   L1 石桥 —— 无（基准）
///   L2 弩廊 —— 雨声
///   L3 铁墙 —— 风声 + 每 20~40 秒一次闷雷
///   L4 裂谷 —— 更急的风（呼啸，比 L3 高一个音区）
///   L5 王座 —— 极低频的「空间呼吸」（几乎听不出是风，只让空间变大变冷）
///
/// 音量口径：**总音量 = AudioManager.MusicVolume × 0.65**。
///   【四轮 · 2026-10-31】鼎文实机反馈「30% BGM 完全听不出来」→ 0.30 抬到 0.65（约 +6.7 dB），
///   并给各层不同 trim（低频最吃增益，雨风接近 1.0）。逐帧读，滑杆一动立刻跟。
///   ★ 教训：**0.30 是「算出来的合理值」，不是「听得到的值」**。环境音是宽频低能量噪声，
///   被枪声/爆炸一掩就没了；这类「背景层」要按**能听出来**定，不是按比例定。
///
/// 开关：`GB_AMBOFF=1` 整组关掉（A/B 用）。
/// </summary>
public class AmbientDirector : MonoBehaviour
{
    static AmbientDirector inst;

    /// <summary>整体音量 = BGM 音量 × 这个系数（四轮实测 0.30 听不见 → 0.65）</summary>
    public const float VolumeVsBgm = 0.65f;

    int cur = -1;

    AudioSource srcA, srcB, thunderSrc, cueSrc;
    bool useA = true;

    AudioClip rain, windL3, windL4, rumble, thunder, entryL3, entryL4;

    float fadeT = 1f;              // 0 → 1 淡入完成
    const float FadeSec = 1.4f;

    float thunderTimer;
    float curBase;                 // 当前层的相对音量（1 = 满，雷 0.55）

    static void L(string s) { Debug.Log("[环境音] " + s); }

    public static bool Disabled
    {
        get { return System.Environment.GetEnvironmentVariable("GB_AMBOFF") == "1"; }
    }

    /// <summary>【2026-11-20·开机预热】合成 41 秒程序化音频（雨/风×2/低频/雷/换层音）
    ///   原来是「进第 1 关那一帧」现场做 ⇒ 开局那一下掉帧。
    ///   挪到开机（封面还在的时候），并把耗时打进日志，方便验收有没有真挪走。</summary>
    public static void Prewarm()
    {
        if (Disabled || inst != null) return;
        var go = new GameObject("GUNBOND_Ambient");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<AmbientDirector>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        inst.Build();
        L("预热完成（开机合成，不进关现场做）· 耗时 " + sw.ElapsedMilliseconds + " ms");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BootPrewarm() { Prewarm(); }

    public static void Apply(int lv)
    {
        if (Disabled) return;
        Debug.Log("[环境音] Apply(lv=" + lv + ") cur=" + (inst == null ? -2 : inst.cur));
        if (inst == null)
        {
            var go = new GameObject("GUNBOND_Ambient");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<AmbientDirector>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            inst.Build();
            L("合成耗时（现场，说明预热没跑到）" + sw.ElapsedMilliseconds + " ms");
        }
        inst.SetLevel(lv);
    }

    void Build()
    {
        srcA = MakeSource("ambA");
        srcB = MakeSource("ambB");
        thunderSrc = MakeSource("ambThunder");
        thunderSrc.loop = false;
        // 【P4-4 六轮】换层记忆音：一次性，不受 loop 影响
        cueSrc = MakeSource("ambCue");
        cueSrc.loop = false;

        rain = AmbientSynth.Rain(1101);
        // 【五轮】baseCut 抬高（260→420 / 620→900）+ 空气层 0.26/0.34
        windL3 = AmbientSynth.Wind(2203, 420f, 0.09f, 9f);   // 干、闷、起伏慢
        windL4 = AmbientSynth.Wind(3307, 900f, 0.14f, 9f, 0.95f, 450f, 2000f);   // 更急、更高、像从裂口灌进来
        rumble = AmbientSynth.Rumble(4409);
        thunder = AmbientSynth.Thunder(5501);
        entryL3 = AmbientSynth.EntryCue(3);
        entryL4 = AmbientSynth.EntryCue(4);

        L("合成完成：雨 " + rain.length.ToString("F1") + "s / 风 " + windL3.length.ToString("F1")
          + "s ×2 / 低频 " + rumble.length.ToString("F1") + "s / 雷 " + thunder.length.ToString("F1") + "s");
        // 【五轮】自证换成「分频段」：只看 RMS 会得出「都够响」的错误结论
        L("频段 雨   " + AmbientSynth.Bands(rain));
        L("频段 风L3 " + AmbientSynth.Bands(windL3));
        L("频段 风L4 " + AmbientSynth.Bands(windL4));
        L("频段 低频 " + AmbientSynth.Bands(rumble));
        L("频段 雷   " + AmbientSynth.Bands(thunder));
    }

    static string Rms(AudioClip c)
    {
        if (c == null || c.samples == 0) return "null";
        var buf = new float[c.samples * c.channels];
        if (!c.GetData(buf, 0)) return "err";
        double acc = 0; float peak = 0f;
        for (int i = 0; i < buf.Length; i++)
        {
            acc += buf[i] * (double)buf[i];
            float a = Mathf.Abs(buf[i]);
            if (a > peak) peak = a;
        }
        return Mathf.Sqrt((float)(acc / buf.Length)).ToString("F3") + "/" + peak.ToString("F2");
    }

    /// <summary>给探针用：当前层 / 实际音量 / 是否在播</summary>
    public static string DebugState()
    {
        if (inst == null) return "ambient=null";
        AudioSource on = inst.useA ? inst.srcB : inst.srcA;
        return "lv=" + inst.cur + " vol=" + (on != null ? on.volume.ToString("F3") : "-")
             + " playing=" + (on != null && on.isPlaying)
             + " target=" + (AudioManager.MusicVolume * VolumeVsBgm).ToString("F3");
    }

    AudioSource MakeSource(string n)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = true;
        s.spatialBlend = 0f;
        s.volume = 0f;
        s.priority = 128;
        return s;
    }

    void SetLevel(int lv)
    {
        if (lv == cur) return;
        cur = lv;

        AudioClip clip = null;
        string name = "无（基准）";
        curBase = 1f;

        switch (lv)
        {
            case 2: clip = rain; name = "雨"; break;
            case 3: clip = windL3; name = "风 + 闷雷"; break;
            case 4: clip = windL4; name = "急风"; break;
            // 【P4-4 六轮 · 鼎文决定】L5 不要环境音（画面已经够乱，安静反而更压）
            case 5: clip = null; name = "静音（L5 不放环境音）"; break;
        }

        // 【四轮】各层 trim：低频（L5）在窄带小喇叭上最不显，给 +35%；急风略抬；雨/闷风保持 1.0
        switch (lv)
        {
            case 4: curBase = 1.15f; break;
            case 5: curBase = 1.35f; break;
            default: curBase = 1f; break;
        }

        // 交叉淡化：新的一路从 0 起，旧的一路淡到 0
        AudioSource next = useA ? srcA : srcB;
        AudioSource prev = useA ? srcB : srcA;
        useA = !useA;

        if (clip == null)
        {
            if (prev.isPlaying) prev.Stop();
            if (next.isPlaying) next.Stop();
            fadeT = 1f;
            L("第 " + lv + " 层 → 停（无环境音）");
            return;
        }

        next.clip = clip;
        next.volume = 0f;
        next.Play();
        fadeT = 0f;

        // 【P4-4 六轮】进层记忆音：放在「没有枪声」的准备时间里，一定听得到
        PlayEntryCue(lv);

        thunderTimer = Random.Range(4f, 8f);    // 【五轮】切到 L3 后先来一次，确认听得见
        L("第 " + lv + " 层 → " + name + "（目标音量 " + (AudioManager.MusicVolume * VolumeVsBgm * curBase).ToString("F3")
          + " = 音乐 " + AudioManager.MusicVolume.ToString("F2") + " × " + VolumeVsBgm.ToString("F2")
          + " × 层增益 " + curBase.ToString("F2") + "）");
    }

    /// <summary>换层 3 秒记忆点：风/雷这类宽频背景会被枪声掩蔽，这一声不会。</summary>
    void PlayEntryCue(int lv)
    {
        AudioClip c = lv == 3 ? entryL3 : (lv == 4 ? entryL4 : null);
        if (c == null || cueSrc == null) return;
        // 【P4-11b】不走 MusicVolume：换层提示是「事件音」，要压得过枪声
        float v = Mathf.Clamp01(AudioManager.SfxVolume * 0.95f);
        cueSrc.PlayOneShot(c, v);
        L("进场音：第 " + lv + " 层（" + v.ToString("F2") + "）");
    }

    void Update()
    {
        float target = AudioManager.MusicVolume * VolumeVsBgm;

        // 结算/暂停时不吵
        bool quiet = ResultScreenUI.isOpen || PauseMenu.isOpen;
        float goal = quiet ? 0f : target;

        if (fadeT < 1f) fadeT = Mathf.Min(1f, fadeT + Time.unscaledDeltaTime / FadeSec);

        AudioSource on = useA ? srcB : srcA;    // SetLevel 里交换过，所以「新」的是上一步的 next
        AudioSource off = useA ? srcA : srcB;

        if (on != null && on.isPlaying) on.volume = Mathf.Lerp(on.volume, goal * curBase, 0.25f);
        if (off != null && off.isPlaying)
        {
            off.volume = Mathf.Lerp(off.volume, 0f, 0.25f);
            if (off.volume < 0.002f) off.Stop();
        }

        // L3 闷雷
        if (cur == 3 && !quiet && thunder != null && thunderSrc != null)
        {
            thunderTimer -= Time.unscaledDeltaTime;
            if (thunderTimer <= 0f)
            {
                thunderSrc.PlayOneShot(thunder, Mathf.Clamp01(goal * 0.85f));
                thunderTimer = Random.Range(12f, 24f);   // 【五轮】20~40s 在 L3 里可能一次都等不到
            }
        }
    }

    /// <summary>回主菜单 / 重开时调用</summary>
    public static void StopAll()
    {
        if (inst == null) return;
        if (inst.srcA != null) inst.srcA.Stop();
        if (inst.srcB != null) inst.srcB.Stop();
        inst.cur = -1;
    }
}
