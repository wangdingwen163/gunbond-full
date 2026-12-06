using UnityEngine;

/// <summary>
/// 设置：分辨率 / 全屏 / 音量 / 语言。
/// 数据存在 <see cref="SaveSystem"/> 的 JSON 里，启动时自动读入并应用。
/// </summary>
public static class SettingsManager
{
    public static float MasterVolume { get; private set; } = 1f;
    public static int   ScreenWidth  { get; private set; } = 1920;
    public static int   ScreenHeight { get; private set; } = 1080;
    public static bool  Fullscreen   { get; private set; } = true;
    public static int   Language     { get; private set; } = 0;

    /// <summary>【S3 · 语言 A+B】玩家有没有亲手选过语言（没选过 = 首次启动按系统语言自动判断）。</summary>
    public static bool LangChosen { get { return SaveSystem.Data.langChosen != 0; } }

    public static readonly int[][] Resolutions =
    {
        new[] { 1920, 1080 },
        new[] { 2560, 1440 },
        new[] { 1600, 900 },
        new[] { 1280, 720 },
        new[] { 1024, 768 },
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        Load();
        Apply();
    }

    public static void Load()
    {
        SaveData d = SaveSystem.Data;
        MasterVolume = Mathf.Clamp(d.masterVolume, GameAudio.MinAudible, 1f);
        ScreenWidth  = d.screenWidth  > 0 ? d.screenWidth  : 1920;
        ScreenHeight = d.screenHeight > 0 ? d.screenHeight : 1080;
        Fullscreen   = d.fullscreen;
        Language     = d.language;
        Debug.Log("[Settings] 已载入 音量=" + MasterVolume + " 分辨率=" + ScreenWidth + "x" + ScreenHeight
                  + " 全屏=" + Fullscreen + " 语言=" + Language);
    }

    public static void Apply()
    {
        GameAudio.SetVolume(MasterVolume);
        ApplyScreen();
    }

    static void ApplyScreen()
    {
        if (Application.isEditor)
            return;     // 别去改编辑器 Game 视图的尺寸
        try
        {
            Screen.SetResolution(ScreenWidth, ScreenHeight, Fullscreen);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("[Settings] 设置分辨率失败: " + e.Message);
        }
    }

    // ------------------------------------------------------------------ 修改入口
    public static void SetMasterVolume(float v)
    {
        MasterVolume = Mathf.Clamp(v, GameAudio.MinAudible, 1f);
        GameAudio.SetVolume(MasterVolume);
        SaveSystem.Data.masterVolume = MasterVolume;
        SaveSystem.Save();
    }

    public static void SetFullscreen(bool on)
    {
        Fullscreen = on;
        SaveSystem.Data.fullscreen = on;
        ApplyScreen();
        SaveSystem.Save();
    }

    public static void SetResolution(int w, int h)
    {
        ScreenWidth = w; ScreenHeight = h;
        SaveData d = SaveSystem.Data;
        d.screenWidth = w; d.screenHeight = h;
        ApplyScreen();
        SaveSystem.Save();
    }

    public static void SetLanguage(int lang)
    {
        Language = lang;
        SaveData d = SaveSystem.Data;
        d.language = lang;
        d.langChosen = 1;   // 【S3】亲手选过 → 以后不再按系统语言自动判断
        SaveSystem.Save();
    }

    /// <summary>把当前生效值同步进存档（音量滑块松开时调）</summary>
    public static void CommitVolume()
    {
        SaveSystem.Data.masterVolume = GameAudio.Volume;
        MasterVolume = GameAudio.Volume;
        SaveSystem.Save();
    }
}
