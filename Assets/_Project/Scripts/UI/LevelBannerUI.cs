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

    static readonly Color BgColor = new Color(0.045f, 0.055f, 0.070f, 0.90f);
    static readonly Color TitleColor = new Color(0.97f, 0.93f, 0.84f);
    static readonly Color SubColor = new Color(0.66f, 0.70f, 0.76f);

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

        title.text = "第 " + lv + " 层" + (string.IsNullOrEmpty(name) ? "" : " · " + name);
        sub.text = string.IsNullOrEmpty(subtitle) ? ("第 " + lv + " / " + total + " 层") : subtitle;
        accent.color = accentColor;

        root.SetActive(true);
        group.alpha = 0f;
        shownAt = Time.unscaledTime;
        hold = 2.5f;
        var rootRt = root.GetComponent<RectTransform>();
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
        rt.anchoredPosition = new Vector2(44f, -136f);
        rt.sizeDelta = new Vector2(320f, 80f);

        var bg = NewImage(root.transform, "BG", BgColor);
        var brt = bg.rectTransform;
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero;
        brt.offsetMax = Vector2.zero;

        accent = NewImage(root.transform, "Accent", Color.white);
        var art = accent.rectTransform;
        art.anchorMin = new Vector2(0f, 0f);
        art.anchorMax = new Vector2(0f, 1f);
        art.pivot = new Vector2(0f, 0.5f);
        art.offsetMin = new Vector2(10f, 10f);
        art.offsetMax = new Vector2(13f, -10f);

        title = NewText(root.transform, "Title", 22, TitleColor);
        var trt = title.rectTransform;
        trt.anchorMin = new Vector2(0f, 1f);
        trt.anchorMax = new Vector2(1f, 1f);
        trt.pivot = new Vector2(0f, 1f);
        trt.offsetMin = new Vector2(26f, -44f);
        trt.offsetMax = new Vector2(-12f, -10f);

        sub = NewText(root.transform, "Sub", 13, SubColor);
        var srt = sub.rectTransform;
        srt.anchorMin = new Vector2(0f, 0f);
        srt.anchorMax = new Vector2(1f, 0f);
        srt.pivot = new Vector2(0f, 0f);
        srt.offsetMin = new Vector2(26f, 8f);
        srt.offsetMax = new Vector2(-12f, 32f);

        root.SetActive(false);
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
        if (e < 0.20f) a = e / 0.20f;
        else if (e < hold) a = 1f;
        else if (e < hold + 0.45f) a = 1f - (e - hold) / 0.45f;
        else { root.SetActive(false); return; }
        group.alpha = a;
    }
}
