using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P2-C2b 修复】给主 Canvas 补上 <see cref="CanvasScaler"/>。
///
/// 问题（鼎文实测："第二局找不到点开始的地方"）：
///   场景里的 Canvas **根本没有 CanvasScaler 组件** → UI 走恒定像素（scaleFactor = 1），
///   而所有面板都是按 **1600×900** 手写像素坐标摆的。
///   → 只要 Game 视图小于 1600×900，靠边的 UI 就会被顶出屏幕。
///   实测那天 Game 视图是 **1170×669**，开机封面的「开始」按钮落在 y707..749
///   （屏高只有 669）→ 完全在屏幕外 → 玩家找不到可以点的地方。
///
/// 为什么用**运行时补**而不是改场景：
///   本工程的 UI 几乎全是 `EnsureExists()` 运行时自建（封面/选枪/暂停/图鉴/进化板…），
///   CanvasScaler 用运行时补与本架构一致；
///   而且构建版本（build）里同样生效，不依赖"记得在场景里点一下"。
///
/// 取值：ScaleWithScreenSize · 参考 1600×900 · MatchWidthOrHeight 0.5
///   → 在 1600×900 下 scaleFactor = 1，**画面与之前逐像素一致**（不会动到已调好的版面）；
///     视图更小时等比缩小 → 永远不会把 UI 顶出去。
///
/// ⚠️ 踩过的坑（第一版写错、已撤）：
///   我曾在 Apply() 里"顺手把根画布的 sizeDelta 直接写成期望尺寸"，
///   想在**同一帧**就让后建的 UI 读到正确宽度。
///   实测下来这个期望值算歪了（日志打出 屏 1170x669 却把画布写成 3174x1815 = 2 倍），
///   而且它会**覆盖 Unity 自己正确的计算** → 界面被放大 2 倍、四边被切。
///   结论：**不要替 Unity 算画布尺寸。** 交给 CanvasScaler，读取方改成"下一帧自校正"。
/// </summary>
public static class UiScaler
{
    public static readonly Vector2 Reference = new Vector2(1600f, 900f);
    public const float Match = 0.5f;

    static bool applied;

    /// <summary>幂等：重复调用只补缺失的 Scaler，不会反复改已配好的值。</summary>
    public static void Apply()
    {
        Canvas[] all = Object.FindObjectsOfType<Canvas>(true);
        int touched = 0;

        for (int i = 0; i < all.Length; i++)
        {
            Canvas c = all[i];
            // 只处理**根 Canvas**：运行时面板自建的嵌套 Canvas（overrideSorting）不能带 Scaler，
            // 否则会二次缩放，界面直接错位。
            if (c == null || !c.isRootCanvas)
                continue;

            CanvasScaler s = c.GetComponent<CanvasScaler>();
            if (s == null)
            {
                s = c.gameObject.AddComponent<CanvasScaler>();
                touched++;
            }

            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = Reference;
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = Match;
            s.referencePixelsPerUnit = 100f;
        }

        if (touched > 0 || !applied)
        {
            applied = true;
            Canvas probe = null;
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].isRootCanvas) { probe = all[i]; break; }

            if (probe != null && probe.GetComponent<RectTransform>() != null)
            {
                // 注意：这一行是**诊断用**。此刻画布尺寸可能还是本帧的旧值，
                // 下一帧才准 —— 所以不要拿它去驱动布局（GunSelectUI 已改成不读它）。
                var sb = new System.Text.StringBuilder();
                sb.Append("[UiScaler] 主 Canvas 缩放就绪 · ScaleWithScreenSize · 参考 ")
                  .Append(Reference.x).Append('x').Append(Reference.y)
                  .Append(" · match ").Append(Match)
                  .Append(" · 屏 ").Append(Screen.width).Append('x').Append(Screen.height)
                  .Append(touched > 0 ? "（本次新加 Scaler " + touched + " 个）" : "（沿用已有 Scaler）");

                // 把所有**根 Canvas** 逐个列出来（含 scaleFactor）——
                // 本工程除了主 UI，还有自建 Canvas 的子系统（伤害数字 / 敌人血条 / 特效）。
                // 出问题时一眼能看出到底是哪个画布、多大、缩放多少。
                for (int i = 0; i < all.Length; i++)
                {
                    Canvas c = all[i];
                    if (c == null || !c.isRootCanvas)
                        continue;
                    RectTransform rt = c.GetComponent<RectTransform>();
                    sb.Append("\n    · ").Append(c.gameObject.name)
                      .Append("  scaleFactor ").Append(c.scaleFactor.ToString("0.###"))
                      .Append("  rect ").Append(rt != null ? rt.rect.width.ToString("0") + "x" + rt.rect.height.ToString("0") : "?")
                      .Append("  pos ").Append(rt != null ? rt.anchoredPosition.ToString("0") : "?")
                      .Append("  localScale ").Append(rt != null ? rt.localScale.x.ToString("0.###") : "?");
                }

                Debug.Log(sb.ToString());
            }
        }
    }
}
