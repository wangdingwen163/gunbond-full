using UnityEngine;
using UnityEngine.UI;

/// <summary>【v0.2db】换层提示：进关时左上角弹 2.5 秒「第 N 层 · 关卡名」+ 副标题 + 该层主色条。
///
/// 为什么要它：换层现在的感知只有色温微变 + 音乐，玩家容易「不知道自己在第几层」。
/// 复用 TipToast 的圆角贴图（不新增美术资源），独立画布 + 独立倒计时，不进提示条的队列。
/// </summary>
public class LevelBannerUI : MonoBehaviour
{
    public static LevelBannerUI instance;

    GameObject root;
    CanvasGroup group;
    Text title, sub;
    Image accent;
    float shownAt, hold;

    // 【P4-13 · B7】改用主题令牌（原三色是独立硬编码，与其它面板不同源）
    static Color BgColor { get { var c = UITheme.BgCard; c.a = 0.94f; return c; } }
    static Color TitleColor { get { return UITheme.TextPrimary; } }
    static Color SubColor { get { return UITheme.TextSecondary; } }
    static readonly Color GoldStrip = new Color(0.980f, 0.800f, 0.420f, 0.75f);

    // 【P4-13 · B7】几何：320×80 → 300×72，位置 (44,−136) → (40,−128)；入场左滑 20px
    const float BannerW = 300f, BannerH = 72f, BannerX = 40f, BannerY = -128f;
    const float SlideIn = 20f, InDur = 0.25f, HoldDur = 2.2f, OutDur = 0.30f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; }

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("LevelBannerUI");
        instance = go.AddComponent<LevelBannerUI>();
    }

    /// <summary>换层时调用。name/subtitle 来自 LevelDef，accent 用该层的色温。</summary>
    public static void Show(int lv, int total, string name, string subtitle, Color accentColor)
    {
        EnsureExists();
        if (instance != null) instance.Present(lv, total, name, subtitle, accentColor);
    }

    void Present(int lv, int total, string name, string subtitle, Color accentColor)
    {
        if (root == null) Build();
        if (root == null) return;

        // 【S2-c · 2026-11-25】英文后标题/副标题会比中文长 30~40%（副标题最长可达 500px），
        //   原来只有 300px 定宽 + Overflow → 直接画到画布外面。
        //   做法：先翻后量，宽度按实际墨迹撑开（只往右长，左锚点不动），封顶 620；
        //   还是超就把副标题缩字号（12→10），再不行才靠 Overflow 兜底。
        title.text = string.IsNullOrEmpty(name)
            ? L.T("第 {0} 层", lv)
            : L.T("第 {0} 层 · {1}", lv, L.T(name));
        sub.text = string.IsNullOrEmpty(subtitle) ? L.T("第 {0} / {1} 层", lv, total) : L.T1(subtitle);

        sub.fontSize = 12;
        float wTitle = TextFit.Measure(title, title.fontSize);
        float wSub = TextFit.Measure(sub, sub.fontSize);
        float need = Mathf.Max(wTitle, wSub) + 24f + 10f + 14f;   // 左 24 + 右 10 + 竖条余量
        var rootRt0 = root.GetComponent<RectTransform>();
        rootRt0.sizeDelta = new Vector2(Mathf.Clamp(need, BannerW, 620f), BannerH);
        if (need > 620f)
            TextFit.Fit(sub, 620f - 24f - 10f - 14f, 10);
        // 【B7】左竖条统一走主题金；关卡主色改为记录在日志里（若要用回来，见报告）
        accent.color = GoldStrip;
        Debug.Log("[层名] 关卡主色=" + accentColor.ToString("F2") + "（当前未用于竖条）");

        root.SetActive(true);
        group.alpha = 0f;
        shownAt = Time.unscaledTime;
        hold = HoldDur;
        var rootRt = root.GetComponent<RectTransform>();
        rootRt.anchoredPosition = new Vector2(BannerX - SlideIn, BannerY);
        var titleRt = title.rectTransform;
        var subRt = sub.rectTransform;
        Debug.Log("[层名] 显示：" + title.text
            + " | root=" + rootRt.rect.width.ToString("F0") + "x" + rootRt.rect.height.ToString("F0")
            + "@" + rootRt.anchoredPosition
            + " alpha=" + group.alpha.ToString("F2")
            + " | titleRect=" + titleRt.rect.width.ToString("F0") + "x" + titleRt.rect.height.ToString("F0")
            + " subRect=" + subRt.rect.width.ToString("F0") + "x" + subRt.rect.height.ToString("F0")
            + " | titleWorld=" + title.transform.position
            + " subWorld=" + sub.transform.position);
    }

    void Build()
    {
        var canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 2550;   // 提示条 2600 之下

        var sc = gameObject.GetComponent<CanvasScaler>();
        if (sc == null) sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1600f, 900f);
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        sc.matchWidthOrHeight = 0.5f;

        group = gameObject.GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        root = new GameObject("BannerRoot", typeof(RectTransform));
        var rt = root.GetComponent<RectTransform>();
        rt.SetParent(transform, false);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        // 【v0.2em】缩小并下移，避开左上进化板（板底 y≈115）
        rt.anchoredPosition = new Vector2(BannerX, BannerY);
        rt.sizeDelta = new Vector2(BannerW, BannerH);

        // 【P4-12 ②】旧圆角实底 → 发丝线语言：不再铺卡片，
        //   改成「上下两条 1px 金发丝线 + 左 3px 竖条」，文字直接压在画面上（带阴影保证可读）。
        //   几何 300×72 不动（鼎文已核准），只换视觉。
        var lineTop = NewImage(root.transform, "HairTop", new Color(1f, 0.80f, 0.42f, 0.42f));
        var ltr = lineTop.rectTransform;
        ltr.anchorMin = new Vector2(0f, 1f);
        ltr.anchorMax = new Vector2(1f, 1f);
        ltr.pivot = new Vector2(0.5f, 1f);
        ltr.offsetMin = new Vector2(0f, -1f);
        ltr.offsetMax = new Vector2(0f, 0f);

        var lineBot = NewImage(root.transform, "HairBot", new Color(1f, 0.80f, 0.42f, 0.18f));
        var lbr = lineBot.rectTransform;
        lbr.anchorMin = new Vector2(0f, 0f);
        lbr.anchorMax = new Vector2(1f, 0f);
        lbr.pivot = new Vector2(0.5f, 0f);
        lbr.offsetMin = new Vector2(0f, 0f);
        lbr.offsetMax = new Vector2(0f, 1f);

        accent = NewImage(root.transform, "Accent", GoldStrip);
        var art = accent.rectTransform;
        art.anchorMin = new Vector2(0f, 0f);
        art.anchorMax = new Vector2(0f, 1f);
        art.pivot = new Vector2(0f, 0.5f);
        art.offsetMin = new Vector2(9f, 9f);
        art.offsetMax = new Vector2(12f, -9f);

        title = NewText(root.transform, "Title", 20, TitleColor);
        // 没有底板了，文字必须自带阴影才压得住亮地面
        AddShadow(title, 0.85f);
        var trt = title.rectTransform;
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0f, 1f);
        trt.offsetMin = new Vector2(24f, -40f);
        trt.offsetMax = new Vector2(-10f, -8f);

        sub = NewText(root.transform, "Sub", 12, SubColor);
        AddShadow(sub, 0.75f);
        var srt = sub.rectTransform;
        srt.anchorMin = new Vector2(0f, 0f);
        srt.anchorMax = new Vector2(1f, 0f);
        srt.pivot = new Vector2(0f, 0f);
        srt.offsetMin = new Vector2(24f, 6f);
        srt.offsetMax = new Vector2(-10f, 28f);

        root.SetActive(false);
    }

    static void AddShadow(Text t, float alpha)
    {
        var sh = t.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, alpha);
        sh.effectDistance = new Vector2(1f, -1f);
    }

    static Image NewImage(Transform parent, string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = TipToast.RoundedSprite();
        img.type = Image.Type.Sliced;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    static Text NewText(Transform parent, string name, int size, Color c)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
        t.transform.SetParent(parent, false);
        t.font = CjkFont.Get();
        t.fontSize = size;
        t.color = c;
        t.alignment = TextAnchor.MiddleLeft;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    void Update()
    {
        if (root == null || !root.activeSelf) return;
        float e = Time.unscaledTime - shownAt;
        float a;
        if (e < InDur)
        {
            float t = e / InDur;
            a = t;
            float k = t * t * (3f - 2f * t);          // smoothstep
            var rt = root.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(BannerX - SlideIn * (1f - k), BannerY);
        }
        else if (e < InDur + hold)
        {
            a = 1f;
        }
        else if (e < InDur + hold + OutDur)
        {
            a = 1f - (e - InDur - hold) / OutDur;
        }
        else { root.SetActive(false); return; }
        group.alpha = a;
    }
}
