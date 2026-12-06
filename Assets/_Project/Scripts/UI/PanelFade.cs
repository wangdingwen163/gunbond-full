using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P4-13 · C3】面板入场统一：0.15s 淡入 + 上移 12px。
///
/// 背景：清单 C3 —— 全站面板都是「直接 SetActive(true)」瞬间出现，没有过渡，
///   观感上像"幻灯片切换"。统一成一个入口后，任何面板只要在 SetActive(true) 之后调
///   `PanelFade.In(root)`，就自动获得同一套入场节奏。
///
/// 硬约束（照着清单写的来）：
///   * **只走 CanvasGroup.alpha**，不碰 Time.timeScale（暂停归 PauseHub 管，这里绝不能再插一手）
///   * 用 unscaledDeltaTime —— 面板本身常常是 timeScale=0 状态下打开的
///   * 位移只用 RectTransform.anchoredPosition，**动画结束精确写回原位**，不留累积误差
///   * 任何异常情况下都要落到 alpha=1（宁可没动画，也不能让面板透明看不见）
/// </summary>
public static class PanelFade
{
    public const float Dur = 0.15f;
    public const float Slide = 12f;

    /// <summary>面板显示后调用：淡入 + 轻微上浮。</summary>
    public static void In(GameObject root)
    {
        if (root == null || !root.activeInHierarchy)
            return;

        CanvasGroup cg = root.GetComponent<CanvasGroup>();
        if (cg == null) cg = root.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = true;
        cg.interactable = true;

        PanelFadeRunner runner = root.GetComponent<PanelFadeRunner>();
        if (runner == null) runner = root.AddComponent<PanelFadeRunner>();

        // **根 Canvas** 的 RectTransform 由引擎驱动，位移会被忽略 → 只做淡入；
        //   嵌套 Canvas（挂在别的 canvas 下面，如 BuffChoicePanel / CodexRoot）可以照常位移。
        var cv = root.GetComponent<Canvas>();
        bool canSlide = (cv == null || !cv.isRootCanvas) && root.transform is RectTransform;
        runner.Play(Dur, canSlide ? Slide : 0f);

        Debug.Log("[PANELFADE] " + root.name + " 淡入 " + Dur.ToString("F2") + "s"
            + (canSlide ? " + 上浮 " + Slide.ToString("0") + "px" : "（Canvas 根，只淡入）"));
    }
}

/// <summary>面板入场动画的执行者（由 PanelFade.In 自动挂上，不需要手动加）。</summary>
public class PanelFadeRunner : MonoBehaviour
{
    CanvasGroup cg;
    RectTransform rt;
    Vector2 basePos;
    float t, dur, slide;
    bool running;

    public void Play(float d, float s)
    {
        if (cg == null) cg = GetComponent<CanvasGroup>();
        if (rt == null) rt = transform as RectTransform;

        if (cg == null || d <= 0.0001f)
        {
            if (cg != null) cg.alpha = 1f;
            running = false;
            enabled = false;
            return;
        }

        basePos = rt != null ? rt.anchoredPosition : Vector2.zero;
        dur = d;
        slide = s;
        t = 0f;
        cg.alpha = 0f;
        if (rt != null && slide > 0f) rt.anchoredPosition = basePos + new Vector2(0f, -slide);
        running = true;
        enabled = true;
    }

    void Update()
    {
        if (!running) { enabled = false; return; }

        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / dur);
        float e = 1f - (1f - k) * (1f - k);          // ease-out

        if (cg != null) cg.alpha = e;
        if (rt != null && slide > 0f)
            rt.anchoredPosition = basePos + new Vector2(0f, -slide * (1f - e));

        // 收尾：精确写回，绝不把浮点误差留在面板位置上
        if (k >= 1f)
        {
            if (cg != null) cg.alpha = 1f;
            if (rt != null) rt.anchoredPosition = basePos;
            running = false;
            enabled = false;
        }
    }

    /// <summary>兜底：中途被关掉/复用，恢复成完全可见，避免留下半透明面板。</summary>
    void OnDisable()
    {
        running = false;
        if (cg != null) cg.alpha = 1f;
        if (rt != null && slide > 0f) rt.anchoredPosition = basePos;
    }
}
