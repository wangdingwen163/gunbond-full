using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【P4-13 · 2026-11-09】唯一按钮工厂 —— 「同名按钮必须一模一样」。
///
/// 背景：鼎文指出封面的「开始游戏」和操作说明页的「开始游戏」不是同一个样，
///   因为我是逐面板改的（封面一套、暂停一套、教程页压根没进循环）。
/// 规则：**只认 label，不认面板**。任何面板要按钮都走这里：
///     UIButtons.Style(btn, img, "开始游戏");
///   → 颜色 / 圆角 / 金边 / 顶部高光 / 悬停浮起 全部由 UITheme.KindOf(label) 决定。
///   尺寸可以不同（封面 336×54、结算 360×56），风格一定相同。
///
/// 自检：每个 label 第一次出现时打一行
///   [UIButton] 开始游戏 | Primary | 圆角 8 | 边宽 1.5 | 高光 0.22 | 字 28
///   —— 拿日志就能核对「同名是否同款」，不用靠眼睛。
/// </summary>
public static class UIButtons
{
    static readonly HashSet<string> seen = new HashSet<string>();

    public static UITheme.Kind Style(Button btn, Image img, string label, float fontSize = 0f)
    {
        UITheme.Kind kind = UITheme.KindOf(label);
        UITheme.StyleButton(btn, img, kind);

        if (!seen.Contains(label))
        {
            seen.Add(label);
            float hl = kind == UITheme.Kind.Primary ? 0.22f : 0.10f;
            Dbg.Log("[UIButton] " + label + " | " + kind
                      + " | 圆角 " + UITheme.RadiusBtn.ToString("0")
                      + " | 边宽 " + UITheme.EdgeWidth.ToString("0.0")
                      + " | 高光 " + hl.ToString("0.00")
                      + (fontSize > 0f ? " | 字 " + fontSize.ToString("0") : ""));
        }
        return kind;
    }

    /// <summary>字色：主按钮深字，其余冷白。</summary>
    public static Color TextColor(UITheme.Kind kind)
    {
        return kind == UITheme.Kind.Primary ? UITheme.TextOnGold
             : (kind == UITheme.Kind.Quiet || kind == UITheme.Kind.Danger ? UITheme.TextSecondary : UITheme.TextPrimary);
    }
}
