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
    static Canvas mainCache;
    static UnityEngine.SceneManagement.Scene cachedScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        applied = false;
        mainCache = null;
    }

    /// <summary>
    /// 【P2-C2f】取"主 UI 画布"。★ 本轮的真正根因 ★
    ///
    /// 本工程同时存在**多个根 Canvas**，它们的 rect 和缩放各不相同：
    ///     Canvas（主，手搭，1600x900）
    ///     DamageCanvas / EnemyBarCanvas（伤害数字 / 敌人血条，1920x1080，自带 Scaler）
    ///     BuffChoicePanel（运行时面板被挂错后变成的根画布，1920x1080）
    /// 而所有面板原来都用 `FindObjectOfType&lt;Canvas&gt;()` 找画布 ——
    /// **它返回哪一个是不确定的**。一旦盖到 1920x1080 那个上，
    /// 整个面板的缩放/定位全错（实测：封面文字被推到屏幕外、按钮找不到）。
    ///
    /// 判据：优先取名字恰好是 "Canvas" 的根画布（场景里手搭的那个）；
    ///   拿不到时再按"rect 最接近 1600x900"选。
    /// 为什么名字优先：面板在 Awake 内向它时，rect 可能还是 0/旧值，靠尺寸判不准。
    /// </summary>
    public static Canvas Main()
    {
        // ★ 缓存必须**跟着场景作废** —— 否则第二局会直接复用第一局那个（正在销毁的）画布，
        //   比不做缓存还糟。
        var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        if (mainCache != null && cachedScene == active)
            return mainCache;
        mainCache = null;

        Canvas[] all = Object.FindObjectsOfType<Canvas>(true);

        // ★ 关键：优先只认**当前活动场景**里的画布。
        //   LoadScene 时旧场景的对象要到帧末才销毁 → 第二局开局那一瞬间
        //   第一局的 BuffChoicePanel / GunbondCover 等还在。
        //   FindObjectOfType 很可能返回那个"正在销毁的" → 新面板挂在将死的画布上 →
        //   帧末一起消失/或布局算错。实测就是"只有第二局出问题"。
        Canvas fallback = null;

        for (int i = 0; i < all.Length; i++)
        {
            Canvas c = all[i];
            if (c == null || !c.isRootCanvas)
                continue;

            bool inActive = c.gameObject.scene == active;

            // 1) 名字恰好是 "Canvas" 且属于当前场景 → 就是它
            if (inActive && c.gameObject.name == "Canvas")
            {
                cachedScene = active;
                return mainCache = c;
            }

            // 备选：名字对但场景不符（退化情形）
            if (c.gameObject.name == "Canvas" && fallback == null)
                fallback = c;
        }

        // 2) 没有叫 Canvas 的 → 在当前场景的根画布里挑 rect 最接近 1600x900 的
        Canvas best = null;
        float bestScore = float.MaxValue;
        for (int i = 0; i < all.Length; i++)
        {
            Canvas c = all[i];
            if (c == null || !c.isRootCanvas || c.gameObject.scene != active)
                continue;
            RectTransform rt = c.GetComponent<RectTransform>();
            if (rt == null)
                continue;
            float score = Mathf.Abs(rt.rect.width - Reference.x) + Mathf.Abs(rt.rect.height - Reference.y);
            if (score < bestScore)
            {
                bestScore = score;
                best = c;
            }
        }

        if (best == null)
            best = fallback;

        if (best != null && best.gameObject.name != "Canvas")
            Debug.LogWarning("[UiScaler] 没找到名叫 Canvas 的主画布，退而取：" + best.gameObject.name);

        cachedScene = active;
        return mainCache = best;
    }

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
            else
            {
                // 【P2-C2f】**已经有 Scaler 的画布绝对不碰** ——
                //   实测：DamageCanvas / EnemyBarCanvas 自带 1920x1080 基准的 Scaler，
                //   我上一版把它们改成 1600x900 基准 → 血条/伤害数字全错位。
                continue;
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
