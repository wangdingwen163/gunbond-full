using System;
using UnityEngine;

/// <summary>
/// 全局中文字体入口。
///
/// 用**随包分发**的 SIL OFL 字体（Noto Sans SC Regular），
/// 不再依赖玩家机器上的系统字体。
///
/// 旧实现是 Font.CreateDynamicFontFromOSFont("Microsoft YaHei")：
///   * 玩家机器（尤其非中文 Windows）没装微软雅黑 → 回退 Arial → 中文全变豆腐块
///   * 且微软雅黑是专有字体，不允许随游戏分发
/// </summary>
public static class CjkFont
{
    /// Resources 下的路径：Assets/_Project/Resources/Fonts/NotoSansSC-Regular.otf
    const string ResourcePath = "Fonts/NotoSansSC-Regular";

    static Font cached;

    /// <summary>取中文字体。首次调用会从 Resources 加载并缓存。</summary>
    public static Font Get()
    {
        if (cached != null)
            return cached;

        // 1) 随包分发的 SIL OFL 字体（正常路径）
        cached = Resources.Load<Font>(ResourcePath);
        if (cached != null)
            return cached;
        Debug.LogWarning("[CjkFont] 没能在 Resources 里找到 " + ResourcePath + "，退回系统字体");

        // 2) 兜底：本机系统字体（只保证开发机可看，不保证发行机）
        string[] preferred = { "Microsoft YaHei", "微软雅黑", "SimHei", "Noto Sans CJK SC" };
        try
        {
            string[] installed = Font.GetOSInstalledFontNames();
            for (int i = 0; i < preferred.Length; i++)
                for (int j = 0; j < installed.Length; j++)
                    if (string.Equals(installed[j], preferred[i], StringComparison.OrdinalIgnoreCase))
                    {
                        cached = Font.CreateDynamicFontFromOSFont(preferred[i], 28);
                        if (cached != null) return cached;
                    }
        }
        catch (Exception e) { Debug.LogWarning("[CjkFont] 系统字体查找失败: " + e.Message); }

        // 3) 最后兜底：编辑器内置字体（2022.2+ 叫 LegacyRuntime.ttf；老版叫 Arial.ttf）
        string[] builtin = { "LegacyRuntime.ttf", "Arial.ttf" };
        for (int i = 0; i < builtin.Length; i++)
        {
            try
            {
                Font f = Resources.GetBuiltinResource<Font>(builtin[i]);
                if (f != null) return cached = f;
            }
            catch { }
        }

        Debug.LogError("[CjkFont] 一个字体都拿不到");
        return null;
    }
}
