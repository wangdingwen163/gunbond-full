using UnityEngine;
using UnityEngine.UI;

/// <summary>【v0.2fl · 鼎文拍板 B 方案】全局手柄提示带。
///
/// 为什么要有它：之前每个面板各写一行小字，位置/字号/颜色都不一样，
/// 而且开始页和操作说明页的小字还压到了按钮上。玩家要满屏找“这页能按什么”。
/// 现在收成**屏幕底部一条**：所有面板共用同一坐标、同一套样式，键鼠一动就淡出。
///
/// 它自己**轮询** PadFocus.Top() 决定显示哪套提示 —— 不需要每个面板调用，
/// 以后新加面板只要在 Hints() 里加一行映射即可，不会再出现“某页忘了加提示”。
/// </summary>
public class PadHintBar : MonoBehaviour
{
    static PadHintBar inst;

    CanvasGroup cg;
    RectTransform root;
    Font font;
    Sprite pillSprite;
    Sprite badgeSprite;

    // 当前已建出来的条目（每次换面板重建，条目数 ≤ 5，开销可忽略）
    string sig = "";
    System.Collections.Generic.List<Image> badgeImgs = new System.Collections.Generic.List<Image>();
    System.Collections.Generic.List<Text> badgeTxts = new System.Collections.Generic.List<Text>();
    System.Collections.Generic.List<Text> labelTxts = new System.Collections.Generic.List<Text>();
    System.Collections.Generic.List<string> keys = new System.Collections.Generic.List<string>();

    // 按下反馈：记录每个徽章被按下的剩余高亮时间
    float[] pressT;

    /// <summary>【v0.2fm · 取证】GB_UISHOT 截图时强制显示。
    ///   正常游戏恒 false；只有 UiShotProbe 会置 true。</summary>
    public static bool ForceShow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst != null) return;
        var go = new GameObject("PadHintBar");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<PadHintBar>();
        inst.Build();
    }

    // ---------------------------------------------------------------- 样式常量
    const float BarY = 25f;   // 【P4-13】30 → 25：封面「退出游戏」不再被压        // 距屏幕底（1600x900 参考系）
    const float BarH = 44f;
    const float BadgeH = 30f;
    const float GapEntry = 26f;    // 【C1】22 → 26：条目之间松一点，四键一排不再挤成一坨
    const float GapBadgeText = 8f;
    static readonly Color PillColor = new Color(0f, 0f, 0f, 0.55f);
    static readonly Color BadgeColor = new Color(1f, 1f, 1f, 0.16f);
    static readonly Color BadgeOnColor = new Color(1f, 0.86f, 0.42f, 0.95f);
    static readonly Color LabelColor = new Color(0.78f, 0.79f, 0.82f, 0.95f);

    void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 9000;          // 压过结算(6000)/军械库(6500)/图鉴(6600)

        var sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1600f, 900f);
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        sc.matchWidthOrHeight = 0.5f;

        cg = gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.blocksRaycasts = false;
        cg.interactable = false;

        font = CjkFont.Get();
        pillSprite = RoundedSprite(64, 22, out _);
        badgeSprite = RoundedSprite(64, 15, out _);   // 【C1】12 → 15：30 高的徽章 = 两头全圆（胶囊）

        var go = new GameObject("Bar", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        root = go.GetComponent<RectTransform>();
        root.anchorMin = new Vector2(0.5f, 0f);
        root.anchorMax = new Vector2(0.5f, 0f);
        root.pivot = new Vector2(0.5f, 0f);
        root.anchoredPosition = new Vector2(0f, BarY);
        root.sizeDelta = new Vector2(100f, BarH);

        var bg = go.GetComponent<Image>();
        bg.sprite = pillSprite;
        bg.type = Image.Type.Sliced;
        bg.color = PillColor;
        bg.raycastTarget = false;
    }

    // ---------------------------------------------------------------- 轮询
    void Update()
    {
        string panel = CurrentPanel();
        string[] hints = Hints(panel);
        if (hints == null || hints.Length == 0)
        {
            FadeTo(0f);
            if (sig != "") { sig = ""; }
            return;
        }

        string s = panel + "|" + string.Join(",", hints);
        if (s != sig) { sig = s; Rebuild(panel, hints); }

        // 只在手柄模式显示；键鼠一动就淡出（避免占屏）
        FadeTo((ForceShow || InputHub.UsingGamepad) ? 1f : 0f);

        // 按下反馈
        if (pressT != null)
        {
            for (int i = 0; i < pressT.Length; i++)
            {
                if (pressT[i] > 0f) pressT[i] -= Time.unscaledDeltaTime;
                bool on = pressT[i] > 0f;
                if (badgeImgs[i] != null) badgeImgs[i].color = on ? BadgeOnColor : BadgeColor;
                if (badgeTxts[i] != null) badgeTxts[i].color = on ? new Color(0.12f, 0.09f, 0.04f) : new Color(0.96f, 0.95f, 0.92f);
            }
        }

        for (int i = 0; i < keys.Count; i++)
            if (PadButtonOf(keys[i]) >= 0 && InputHub.PadDown(PadButtonOf(keys[i])))
                pressT[i] = 0.14f;
    }

    float fadeTarget = 0f;
    void FadeTo(float a)
    {
        fadeTarget = a;
        cg.alpha = Mathf.MoveTowards(cg.alpha, fadeTarget, Time.unscaledDeltaTime * 6f);
    }

    static string CurrentPanel()
    {
        // 【2026-11-15 · 甲】致谢页：这页是从封面之上打开的，PadFocus 仍报 "cover"
        //   → 底部会显示「LB/RB 选择 · A 确认」，可这页既没有选择也没有确认（A 是关闭）。
        //   这里返回一个 Hints() 里没有的 key，走到 default → null → 整条淡出。
        if (CreditsUI.IsOpen) return "credits";
        // 操作说明是封面的子页，PadFocus 里没有它 → 单独判
        if (CoverUI.TutorialOpen) return "tutorial";
        return PadFocus.Top();
    }

    static string[] Hints(string panel)
    {
        // 【S2-c · 2026-11-25】文案走 L.T：Update 里用 `panel|hints` 做签名，
        //   翻译一变签名就变 → 自动重建，不用另挂 OnChanged。
        //   注意：条目按 ':' 拆分（左=键帽，右=标签），译文里不能出现英文冒号。
        switch (panel)
        {
            case "cover": return new[] { "LB/RB:" + L.T("选择"), "A:" + L.T("确认") };
            case "tutorial": return new[] { "A:" + L.T("开始游戏"), "B:" + L.T("返回封面") };
            case "gunselect":
                return GunSelectUI.FusionOpen
                    ? new[] { "LB/RB:" + L.T("选材料"), "A:" + L.T("合成(扣{0})", EconomyTuning.FusionCost), "B:" + L.T("暂不合成") }
                    : new[] { "LB/RB:" + L.T("选择"), "A:" + L.T("确认") };
            case "buff": return new[] { "LB/RB:" + L.T("选择"), "A:" + L.T("确认"), "B:" + L.T("跳过") };
            case "codex": return new[] { "LB/RB:" + L.T("切页"), L.T("摇杆") + ":" + L.T("选格"), "A:" + L.T("查看"), "B:" + L.T("关闭") };
            case "armory": return new[] { "LB/RB:" + L.T("选择"), "A:" + L.T("购买"), "B:" + L.T("返回") };
            case "result": return new[] { "A:" + L.T("再战"), "B:" + L.T("返回封面"), "X:" + L.T("军械库"), "Y:" + L.T("图鉴") };
            case "pause": return new[] { "LB/RB:" + L.T("选择"), "A:" + L.T("确认"), "B:" + L.T("返回游戏") };
            case "intermission": return new[] { "LB/RB:" + L.T("选择"), "A:" + L.T("确认") };
            // 【S2-c · 方案 A】手柄操作从面板提示行搬到全局底部带：一页只靠一个地方说“怎么操作”。
            case "keybind": return new[] { "LB/RB:" + L.T("移动"), "A:" + L.T("确认"), "B:" + L.T("返回") };
            default: return null;
        }
    }

    static int PadButtonOf(string k)
    {
        switch (k)
        {
            case "A": return InputHub.PadA;
            case "B": return InputHub.PadB;
            case "X": return InputHub.PadX;
            case "Y": return InputHub.PadY;
            case "LB": return InputHub.PadLB;
            case "RB": return InputHub.PadRB;
            case "LB/RB": return -1;   // 组合键不做单键反馈
            default: return -1;
        }
    }

    // ---------------------------------------------------------------- 生成
    void Rebuild(string panel, string[] hints)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var c = root.GetChild(i);
            if (c.name != "BG") Destroy(c.gameObject);
        }
        badgeImgs.Clear(); badgeTxts.Clear(); labelTxts.Clear(); keys.Clear();

        // 先量宽度
        float x = 18f;
        var widths = new float[hints.Length];
        for (int i = 0; i < hints.Length; i++)
        {
            string[] kv = hints[i].Split(':');
            string key = kv[0];
            string lab = kv.Length > 1 ? kv[1] : "";
            float bw = BadgeWidth(key);
            // 【S2-c · 2026-11-25】lw 必须**向上取整 + 留 3px**：
            //   旧写法把量出来的宽度原样当 rect 宽（零余量），拉丁字在浮点边界上会丟最后一个字母
            //   （实测底部条把 "Retry" 画成 "Retr"）。中文是整字宽，所以以前从未暴露。
            float lw = Mathf.Ceil(TextWidth(lab, 16)) + 3f;
            float bwPad = 4f;   // 【C1】徽章加宽 4px，16px 粗字不再顶边
            widths[i] = bw + bwPad + GapBadgeText + lw;
            x += widths[i] + (i == hints.Length - 1 ? 0f : GapEntry);
        }
        float total = x + 18f;
        root.sizeDelta = new Vector2(total, BarH);

        pressT = new float[hints.Length];

        float cx = 18f;
        for (int i = 0; i < hints.Length; i++)
        {
            string[] kv = hints[i].Split(':');
            string key = kv[0];
            string lab = kv.Length > 1 ? kv[1] : "";
            float bw = BadgeWidth(key) + 4f;   // 【C1】与量宽同步

            var bgo = new GameObject("K" + i, typeof(RectTransform), typeof(Image));
            bgo.transform.SetParent(root, false);
            var brt = bgo.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = new Vector2(cx, 0f);
            brt.sizeDelta = new Vector2(bw, BadgeH);
            var bimg = bgo.GetComponent<Image>();
            bimg.sprite = badgeSprite;
            bimg.type = Image.Type.Sliced;
            bimg.color = BadgeColor;
            bimg.raycastTarget = false;

            var bt = new GameObject("T", typeof(RectTransform)).AddComponent<Text>();
            bt.transform.SetParent(bgo.transform, false);
            var btrt = bt.rectTransform;
            btrt.anchorMin = Vector2.zero; btrt.anchorMax = Vector2.one;
            btrt.offsetMin = Vector2.zero; btrt.offsetMax = Vector2.zero;
            bt.font = font;
            bt.fontSize = 16;   // 【C1】15 → 16
            bt.fontStyle = FontStyle.Bold;
            bt.alignment = TextAnchor.MiddleCenter;
            bt.color = new Color(0.96f, 0.95f, 0.92f);
            bt.text = key;
            bt.raycastTarget = false;

            var lgo = new GameObject("L" + i, typeof(RectTransform)).AddComponent<Text>();
            lgo.transform.SetParent(root, false);
            var lrt = lgo.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0.5f);
            lrt.anchorMax = new Vector2(0f, 0.5f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.anchoredPosition = new Vector2(cx + bw + GapBadgeText, 0f);
            lrt.sizeDelta = new Vector2(widths[i] - bw - GapBadgeText, BarH);
            lgo.font = font;
            lgo.fontSize = 16;
            lgo.fontStyle = FontStyle.Normal;
            lgo.alignment = TextAnchor.MiddleLeft;
            lgo.color = LabelColor;
            lgo.text = lab;
            lgo.raycastTarget = false;

            badgeImgs.Add(bimg); badgeTxts.Add(bt); labelTxts.Add(lgo); keys.Add(key);
            cx += widths[i] + GapEntry;
        }

        // 位置自证（鼎文要求：9 个面板同坐标）
        Vector3[] corners = new Vector3[4];
        root.GetWorldCorners(corners);
        Dbg.Log("[PADHINT] 面板=" + panel + " 键数=" + hints.Length
            + " 底边y=" + corners[0].y.ToString("F0") + " 宽=" + total.ToString("F0")
            + " 项=" + string.Join(" / ", hints));
    }

    static float BadgeWidth(string key)
    {
        switch (key)
        {
            case "LB/RB": return 52f;
            case "摇杆": return 46f;
            case "LB": case "RB": case "LT": case "RT": return 34f;
            default: return key.Length >= 2 ? 44f : 32f;
        }
    }

    float TextWidth(string s, int size)
    {
        if (string.IsNullOrEmpty(s)) return 0f;
        var settings = new TextGenerationSettings();
        settings.font = font;
        settings.fontSize = size;
        settings.scaleFactor = 1f;
        settings.textAnchor = TextAnchor.MiddleLeft;
        settings.color = Color.white;
        settings.generateOutOfBounds = true;
        settings.horizontalOverflow = HorizontalWrapMode.Overflow;
        settings.verticalOverflow = VerticalWrapMode.Overflow;
        settings.lineSpacing = 1f;
        var gen = new TextGenerator();
        gen.Populate(s, settings);
        return gen.GetPreferredWidth(s, settings) / 1f;
    }

    /// <summary>生成圆角矩形 sprite（九宫格 border = radius），用于胶囊底与按键徽章。</summary>
    static Sprite RoundedSprite(int size, int radius, out Vector4 border)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        int r = Mathf.Clamp(radius, 1, size / 2);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = 0f, dy = 0f;
                if (x < r) dx = r - x - 0.5f;
                else if (x > size - r - 1) dx = x - (size - r - 1) + 0.5f;
                if (y < r) dy = r - y - 0.5f;
                else if (y > size - r - 1) dy = y - (size - r - 1) + 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        border = new Vector4(r, r, r, r);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, border);
    }
}
