using UnityEngine;
using UnityEditor;

/// <summary>【P4-4 · 五轮】环境音「听不见」自证（2026-10-31）
///
/// 鼎文实测：L2 雨听得见，L3 风/闷雷、L4 急风、L5 低频**全都听不见**。
/// 根因假设：能量几乎全在 400Hz 以下，笔电/手机喇叭在那里几乎不发声；
///           雨有 2.6kHz 高频所以能活下来。
///
/// 这份审计的判据不是 RMS（旧版 RMS 也不低，照样听不见），而是
/// **400~4000Hz 占比（"小喇叭可闻度"）**。
/// 同时用 airMix/midMix/bodyMix = 0 复现旧版，做同代码 A/B。
///
/// 跑法（Unity 必须没开）：
///   Unity.exe -batchmode -nographics -quit -projectPath &lt;repo&gt; \
///     -logFile &lt;log&gt; -executeMethod P4_4_AudioAudit.Run
/// </summary>
public static class P4_4_AudioAudit
{
    const float MIN_WIND3 = 30f;
    const float MIN_WIND4 = 38f;
    const float MIN_RUMBLE = 25f;
    const float MIN_THUNDER = 30f;

    static float Audible(string bands)
    {
        int i = bands.IndexOf("可闻度=");
        if (i < 0) return -1f;
        string t = bands.Substring(i + 4).TrimEnd('%');
        float v;
        return float.TryParse(t, out v) ? v : -1f;
    }

    static void Row(string name, AudioClip c)
    {
        Debug.Log("[AUDIO-AUDIT] " + name + "ᐅ " + AmbientSynth.Bands(c));
    }

    [MenuItem("GUNBOND/审计/环境音频段（P4-4 五轮）")]
    public static void Run()
    {
        Debug.Log("[AUDIO-AUDIT] ===== 旧版（mix=0 复现）=====");
        var rain = AmbientSynth.Rain(1101);
        var w3old = AmbientSynth.Wind(2203, 260f, 0.09f, 9f, 0f);
        var w4old = AmbientSynth.Wind(3307, 620f, 0.14f, 9f, 0f);
        var rumOld = AmbientSynth.Rumble(4409, 0f);
        var thOld = AmbientSynth.Thunder(5501, 0f);
        Row("雨  (旧/基准)", rain);
        Row("风L3 旧       ", w3old);
        Row("风L4 旧       ", w4old);
        Row("低频 旧       ", rumOld);
        Row("雷   旧       ", thOld);

        Debug.Log("[AUDIO-AUDIT] ===== 新版（当前出货参数）=====");
        var w3 = AmbientSynth.Wind(2203, 420f, 0.09f, 9f);
        var w4 = AmbientSynth.Wind(3307, 900f, 0.14f, 9f, 0.95f, 450f, 2000f);
        var rum = AmbientSynth.Rumble(4409);
        var th = AmbientSynth.Thunder(5501);
        Row("雨  (不变)    ", rain);
        Row("风L3 新       ", w3);
        Row("风L4 新       ", w4);
        Row("低频 新       ", rum);
        Row("雷   新       ", th);

        int fail = 0;
        fail += Check("风L3", Audible(AmbientSynth.Bands(w3)), MIN_WIND3);
        fail += Check("风L4", Audible(AmbientSynth.Bands(w4)), MIN_WIND4);
        fail += Check("低频", Audible(AmbientSynth.Bands(rum)), MIN_RUMBLE);
        fail += Check("雷  ", Audible(AmbientSynth.Bands(th)), MIN_THUNDER);

        Debug.Log("[AUDIO-AUDIT] ===== 结果：" + (fail == 0 ? "PASS" : "FAIL " + fail) + " =====");
        if (fail > 0) throw new System.Exception("[AUDIO-AUDIT] 有 " + fail + " 项未达可闻度判据");
    }

    static int Check(string name, float got, float min)
    {
        bool ok = got >= min;
        Debug.Log("[AUDIO-AUDIT] " + (ok ? "OK  " : "BAD ") + name + " 可闻度 " + got.ToString("F0") + "% (判据 >= " + min.ToString("F0") + "%)");
        return ok ? 0 : 1;
    }
}
