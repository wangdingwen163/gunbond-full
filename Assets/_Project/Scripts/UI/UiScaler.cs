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
///   → 在 1600×900 下 scaleFactor = 1，**画面与今天逐像素一致**（不会动到已调好的版面）；
///     视图更小时等比缩小 → 永远不会把 UI 顶出去。
/// </summary>
public static class UiScaler
{
    public static readonly Vector2 Reference = new Vector2(1600f, 900f);
    public const float Match = 0.5f;

    static bool applied;

    /// <summary>按 CanvasScaler 的算法反推本帧画布应该有多大（与 Scaler 参数同源，不另立一套）。</summary>
    public static Vector2 ExpectedCanvasSize()
    {
        float w = Screen.width > 0 ? Screen.width : Reference.x;
        float h = Screen.height > 0 ? Screen.height : Reference.y;

        float sw = w / Reference.x;
        float sh = h / Reference.y;
        float scale = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(sw, 2f), Mathf.Log(sh, 2f), Match));
        if (scale <= 0f || float.IsNaN(scale))
            scale = 1f;

        return new Vector2(w / scale, h / scale);
    }

    /// <summary>幂等：重复调用无副作用（但每次都刷新一次画布，保证本帧就能读到正确尺寸）。</summary>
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

        // 关键：强制本帧就把画布尺寸算出来。
        //   否则同一帧里后建的 GunSelectUI 会读到未缩放的画布宽（1170），
        //   rowScale 会算成 0.731（偏小），卡片虽然能显示但会整体缩一号。
        //
        //   实测：`Canvas.ForceUpdateCanvases()` 只管图形/布局重建，**不管 Overlay 画布的根尺寸**，
        //   所以这里再把根画布的 sizeDelta 直接写成期望值（与上面那套 Scaler 参数同源），
        //   保证本帧 rect 就是对的；下一帧 Canvas 自己算出来的也是同一个值，不会冲突。
        Canvas.ForceUpdateCanvases();

        Vector2 expected = ExpectedCanvasSize();
        for (int i = 0; i < all.Length; i++)
        {
            Canvas c = all[i];
            if (c == null || !c.isRootCanvas)
                continue;
            RectTransform rt = c.GetComponent<RectTransform>();
            if (rt != null)
                rt.sizeDelta = expected;
        }

        if (touched > 0 || !applied)
        {
            applied = true;
            Canvas probe = null;
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].isRootCanvas) { probe = all[i]; break; }

            if (probe != null)
            {
                RectTransform rt = probe.GetComponent<RectTransform>();
                Debug.Log("[UiScaler] 主 Canvas 缩放就绪 · 模式 ScaleWithScreenSize · 参考 "
                          + Reference.x + "x" + Reference.y + " · match " + Match
                          + " · 本帧画布 " + (rt != null ? rt.rect.width.ToString("0") + "x" + rt.rect.height.ToString("0") : "?")
                          + " · 屏 " + Screen.width + "x" + Screen.height
                          + (touched > 0 ? "（本次新加 Scaler " + touched + " 个）" : "（沿用已有 Scaler）"));
            }
        }
    }
}
