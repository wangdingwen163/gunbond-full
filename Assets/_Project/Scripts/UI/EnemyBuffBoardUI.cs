using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P2-C2】敌人进化板 —— 把「敌人也在变强」变成战局里**随时可见、可复核**的一块状态栏。
///
/// 为什么还需要它（P2-A2 不是已经变红了吗）：
///   变红/血条变宽是"**单个怪身上**"的信息 —— 玩家看得见"这只红了"，
///   却看不见"**哪一类**敌人、被加强了**什么**、已经叠了**几层**"。
///   而动态平衡的乐趣恰好在于"我这次选的东西，会让它们往哪个方向长"。
///   缺了这块，取舍仍然是盲选（验收标准就是"陌生人 3 分钟后能自己说出敌人也在变强"）。
///
/// 内容（全部从 BuffRuntime.Enemies[] 读，本组件**不持有任何游戏状态**）：
///   * 收起态（默认）：3 行，每行「敌人名 + 4 格层数 + 一行摘要」
///   * 展开态（Tab）：每类敌人逐项列出被加强过的副作用 + 各自层数 + 累计数值
///   * 层数刚变化的那一行会闪一下（纯视觉，不弹窗、不打断）
///
/// 设计约束（沿用本工程已有约定）：
///   * 只读展示：所有 Text `raycastTarget = false`，不碰任何 CanvasGroup / GraphicRaycaster
///   * 嵌套 Canvas sortingOrder = 100：压在主 HUD(0) 之上，选卡(200)/弹窗(900)/暂停(5000) 之下
///   * 布局全用显式 anchoredPosition（本工程吃过 LayoutGroup 在"未完成布局时读到 0"的亏），
///     并自动纳入 DebugPanel 的「UI 出界自查」（它是 FindObjectsOfType&lt;RectTransform&gt; 动态扫的）
///
/// 【v0.2ek】视觉改 B 方案（2026-11-07 鼎文选）：
///   * 底板：垂直渐变 (31,35,43) → (14,17,22)、6px 圆角、1px 冷灰细边（烘进运行时贴图）
///     —— 旧的 2px 橙红 Outline 是"发光重影"廉价感的来源，已删
///   * 标题：金色 #E8C474 + 下方 40×3（屏上 26×2）金短线
///   * 层数：4 格方块（实心金 = 已叠），比 "Lv.N" 更快扫
///   * 整卡：alpha 0.35 → 0.92，scale 0.5 → 0.65（+30%）
///   * 字号在单位空间里**超采样**（÷0.65）后再被 scale 缩小 —— 否则字体图集按小字号栅格化，
///     缩完必然糊：现在 28 单位字缩到屏上 18px，等于用 28px 的图集画 18px 的字
/// </summary>
public class EnemyBuffBoardUI : MonoBehaviour
{
    public static EnemyBuffBoardUI instance;

    /// <summary>展开/收起。Tab 已全局确认未被任何系统占用。</summary>
    public KeyCode toggleKey = KeyCode.Tab;

    const int RowCount = 3;

    // 单位空间尺寸（×0.65 后才是屏幕像素：404→262、198→129）
    const float WidthCompact = 404f;
    const float WidthDetail = 430f;
    const float TitleH = 26f;
    const float RowHCompact = 26f;
    const float DetailNameH = 26f;
    const float DetailLineH = 22f;
    const float NameColW = 66f;
    const float PadTop = 9f;
    const float PadBottom = 9f;
    const float RadiusPx = 9f;          // 屏上 ≈ 6px

    const float PipW = 6f;
    const float PipGap = 4f;

    // 字号（单位空间；屏上 = ×0.65）
    const int TitlePx = 22;
    const int NamePx = 18;
    const int BodyPx = 14;
    const int HintPx = 13;

    static readonly Color ColTitle = new Color(0.910f, 0.769f, 0.451f);
    static readonly Color ColName = new Color(0.941f, 0.910f, 0.847f);
    static readonly Color ColBody = new Color(0.573f, 0.604f, 0.651f);
    static readonly Color ColBodyDim = new Color(0.400f, 0.420f, 0.460f);
    static readonly Color ColHint = new Color(0.431f, 0.463f, 0.510f);
    static readonly Color ColFlash = new Color(1f, 0.92f, 0.55f);
    static readonly Color ColPipOn = new Color(0.910f, 0.769f, 0.451f, 0.95f);
    static readonly Color ColPipOff = new Color(1f, 1f, 1f, 0.10f);

    static readonly EnemyKind[] Kinds =
    {
        EnemyKind.Bunny, EnemyKind.Bear, EnemyKind.Elephant
    };

    GameObject root;
    Image panel;
    Text title;
    Text hint;
    Text[] nameTexts = new Text[RowCount];
    Text[] bodyTexts = new Text[RowCount];
    readonly Image[,] pips = new Image[RowCount, 4];

    Font font;
    Sprite white;
    Sprite panelSprite;
    Texture2D panelTex;
    bool built;
    bool bannerTested;
    bool detailed;

    readonly int[] lastLayers = new int[RowCount];
    readonly float[] flashUntil = new float[RowCount];
    readonly int[] layoutCounts = new int[RowCount];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
    }

    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("EnemyBuffBoardUI");
        instance = go.AddComponent<EnemyBuffBoardUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        for (int i = 0; i < RowCount; i++)
        {
            lastLayers[i] = -1;
            layoutCounts[i] = -1;
        }
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
        if (panelTex != null)
            Destroy(panelTex);
    }

    void Update()
    {
        if (!built)
            TryBuild();
        if (!built || root == null)
            return;

        // 封面 / 选枪 / 合成面板打开时先藏起来（它们的 sortingOrder 更高，没必要叠着看）
        if (MenuCovered())
        {
            if (root.activeSelf)
                root.SetActive(false);
            return;
        }
        if (!root.activeSelf)
            root.SetActive(true);

        if (!bannerTested && System.Environment.GetEnvironmentVariable("GB_BANNERTEST") == "1")
        {
            bannerTested = true;
            LevelBannerUI.Show(2, 5, "弩廊", "换层提示 · 版面验收", new Color(0.9f, 0.6f, 0.3f));
        }

        // 【v0.2en】Tab 键 + 鼠标点击都能展开（此前只有按键，且卡片没有点击热区）
        bool tabDown = Input.GetKeyDown(toggleKey);
        bool clicked = Input.GetMouseButtonDown(0) && HitCard();
        if (tabDown || clicked)
        {
            Debug.Log("[敌进板] 触发展开：" + (tabDown ? "Tab 键" : "鼠标点击")
                + " → " + (detailed ? "收起" : "展开"));
            detailed = !detailed;
            for (int i = 0; i < RowCount; i++)
                layoutCounts[i] = -1;   // 强制重排
            Layout();
        }

        Refresh();
    }

    /// <summary>鼠标是否落在卡面内（Screen Space Overlay：camera 传 null）。</summary>
    bool HitCard()
    {
        if (root == null) return false;
        var rt = root.GetComponent<RectTransform>();
        return RectTransformUtility.RectangleContainsScreenPoint(rt, Input.mousePosition, null);
    }

    static bool MenuCovered()
    {
        if (CoverUI.IsShowing || GunSelectUI.IsShowing)
            return true;

        UpgradeManager um = UpgradeManager.instance;
        if (um == null)
            return false;

        if (um.chooseGunPanel != null && um.chooseGunPanel.activeInHierarchy)
            return true;
        if (um.secondSelectPanel != null && um.secondSelectPanel.activeInHierarchy)
            return true;

        return false;
    }

    void TryBuild()
    {
        Canvas canvas = UiScaler.Main();
        if (canvas == null)
            return;

        font = CjkFont.Get();
        white = MakeWhiteSprite();

        root = new GameObject("EnemyBuffBoardRoot", typeof(RectTransform));
        root.layer = 5;
        root.transform.SetParent(canvas.transform, false);

        var rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(16f, -16f);

        var nested = root.AddComponent<Canvas>();
        nested.overrideSorting = true;
        nested.sortingOrder = 100;

        // 底板：贴图在 Layout() 里按实际尺寸重建（渐变 + 圆角 + 1px 冷边都在图里）
        panel = root.AddComponent<Image>();
        panel.sprite = white;
        panel.color = Color.white;
        panel.raycastTarget = false;

        // 透明点击热区：让鼠标点卡面能展开，同时挡住“点卡面时开枪”
        var hitGo = new GameObject("Hit", typeof(RectTransform));
        hitGo.layer = 5;
        hitGo.transform.SetParent(root.transform, false);
        var hitRt = hitGo.GetComponent<RectTransform>();
        hitRt.anchorMin = Vector2.zero;
        hitRt.anchorMax = Vector2.one;
        hitRt.offsetMin = Vector2.zero;
        hitRt.offsetMax = Vector2.zero;
        var hitImg = hitGo.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);
        hitImg.raycastTarget = true;

        title = CreateLabel(root.transform, "Title", "", TitlePx, FontStyle.Bold,
            ColTitle, TextAnchor.MiddleLeft);
        hint = CreateLabel(root.transform, "Hint", "", HintPx, FontStyle.Normal,
            ColHint, TextAnchor.MiddleRight);
        hint.horizontalOverflow = HorizontalWrapMode.Overflow;


        // 【v0.2en】删除标题金短线（旧版位置压在字底，且只盖住前两个字）
        for (int i = 0; i < RowCount; i++)
        {
            nameTexts[i] = CreateLabel(root.transform, "N" + i, "", NamePx, FontStyle.Bold,
                ColName, TextAnchor.UpperLeft);
            bodyTexts[i] = CreateLabel(root.transform, "B" + i, "", BodyPx, FontStyle.Normal,
                ColBody, TextAnchor.UpperLeft);

            for (int k = 0; k < 4; k++)
            {
                var pGo = new GameObject("Pip" + i + "_" + k, typeof(RectTransform));
                pGo.layer = 5;
                pGo.transform.SetParent(root.transform, false);
                var pi = pGo.AddComponent<Image>();
                pi.sprite = white;
                pi.color = ColPipOff;
                pi.raycastTarget = false;
                pips[i, k] = pi;
            }

        }

        detailed = false;
        Layout();

        var cg = root.GetComponent<CanvasGroup>();
        if (cg == null) cg = root.AddComponent<CanvasGroup>();
        cg.alpha = 0.92f;
        // 【v0.2ek】整卡 0.5 → 0.65（+30%），pivot 在左上，位置不动
        root.transform.localScale = Vector3.one * 0.65f;
        built = true;
    }

    /// <summary>重排。两种模式的行高差别很大（收起 49 / 展开**按实际项数**），
    ///   而且展开态行数会变（最多 7 项）—— 行高写死会直接压到下一行，必须显式重算。</summary>
    void Layout()
    {
        var rt = root.GetComponent<RectTransform>();
        float w = detailed ? WidthDetail : WidthCompact;

        SetTopLeft(title.rectTransform, 12f, -PadTop, w - 76f, TitleH);
        if (hint != null)
            SetTopLeft(hint.rectTransform, w - 96f, -PadTop + 4f, 84f, 18f);

        float y = -(PadTop + TitleH + 6f);

        for (int i = 0; i < RowCount; i++)
        {
            float rowTop = y;
            float rowH;

            float pipBlock = 4f * PipW + 3f * PipGap;
            float textRight = w - 24f - pipBlock - 6f;

            if (!detailed)
            {
                // 【v0.2el】单行：名字 | 摘要 | 方块。摘要是 bestFit，
                //   强化变多时自动缩字而不是换行压到下一行。
                SetTopLeft(nameTexts[i].rectTransform, 12f, rowTop, NameColW, 22f);
                SetTopLeft(bodyTexts[i].rectTransform, 12f + NameColW + 6f, rowTop + 1f,
                           Mathf.Max(24f, textRight - (12f + NameColW + 6f)), 20f);
                bodyTexts[i].resizeTextForBestFit = true;
                bodyTexts[i].resizeTextMinSize = 11;
                bodyTexts[i].resizeTextMaxSize = BodyPx;
                bodyTexts[i].alignment = TextAnchor.MiddleLeft;
                bodyTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                bodyTexts[i].verticalOverflow = VerticalWrapMode.Truncate;
                rowH = RowHCompact;
            }
            else
            {
                int n = Mathf.Max(1, BuffRuntime.EnemyBuffLineCount(Kinds[i]));
                SetTopLeft(nameTexts[i].rectTransform, 12f, rowTop, textRight - 12f, DetailNameH);
                SetTopLeft(bodyTexts[i].rectTransform, 12f, rowTop - DetailNameH,
                           w - 24f, n * DetailLineH);
                bodyTexts[i].resizeTextForBestFit = false;
                bodyTexts[i].alignment = TextAnchor.UpperLeft;
                bodyTexts[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                bodyTexts[i].verticalOverflow = VerticalWrapMode.Overflow;
                rowH = DetailNameH + n * DetailLineH;
            }
            for (int k = 0; k < 4; k++)
                SetTopLeft(pips[i, k].rectTransform,
                    12f + (w - 24f) - pipBlock + k * (PipW + PipGap),
                    rowTop + (detailed ? 7f : 8f), PipW, PipW);

            y -= rowH;
            if (detailed) y -= 4f;
        }

        float h = -y + PadBottom - 4f;
        rt.sizeDelta = new Vector2(w, h);
        RebuildPanel(w, h);
    }

    void Refresh()
    {
        int buffedKinds = 0;
        int totalLayers = 0;
        for (int i = 0; i < RowCount; i++)
        {
            int l = BuffRuntime.Get(Kinds[i]).buffLayers;
            totalLayers += l;
            if (l > 0)
                buffedKinds++;
        }

        if (detailed && DetailLayoutChanged())
            Layout();

        title.text = "敌人进化　共 " + totalLayers + " 层 · " + buffedKinds + "/3";
        if (hint != null)
            hint.text = (detailed ? "Tab 收起" : "Tab 展开");

        for (int i = 0; i < RowCount; i++)
        {
            EnemyKind k = Kinds[i];
            var s = BuffRuntime.Get(k);

            if (lastLayers[i] >= 0 && s.buffLayers > lastLayers[i])
                flashUntil[i] = Time.unscaledTime + 0.9f;
            lastLayers[i] = s.buffLayers;

            bool flash = Time.unscaledTime < flashUntil[i];

            nameTexts[i].color = flash ? Color.Lerp(ColName, ColFlash, 0.85f) : ColName;
            nameTexts[i].text = BuffRuntime.KindShortName(k);

            for (int p = 0; p < 4; p++)
                pips[i, p].color = p < s.buffLayers ? ColPipOn : ColPipOff;

            if (detailed)
            {
                string[] lines = BuffRuntime.EnemyBuffLines(k);
                bodyTexts[i].text = lines.Length == 0
                    ? "尚未被强化"
                    : string.Join("\n", lines);
            }
            else
            {
                bodyTexts[i].text = s.buffLayers <= 0
                    ? "未被强化"
                    : BuffRuntime.EnemyBuffSummary(k);
            }

            bodyTexts[i].color = s.buffLayers <= 0
                ? ColBodyDim
                : (flash ? ColFlash : ColBody);
        }
    }

    /// <summary>某一类的项数变了 → 需要重排（**不分配数组**，可每帧调）。</summary>
    bool DetailLayoutChanged()
    {
        bool changed = false;
        for (int i = 0; i < RowCount; i++)
        {
            int n = BuffRuntime.EnemyBuffLineCount(Kinds[i]);
            if (n != layoutCounts[i])
            {
                layoutCounts[i] = n;
                changed = true;
            }
        }
        return changed;
    }

    // ---------- 小工具（与工程其它运行时 UI 同一套写法） ----------

    /// <summary>【v0.2ek】底板贴图：垂直渐变 + 圆角 + 1px 冷灰细边。
    /// 尺寸随重排变化，旧贴图必须销毁，否则每次切展开态都会漏一张。</summary>
    void RebuildPanel(float w, float h)
    {
        int tw = Mathf.Clamp(Mathf.RoundToInt(w), 8, 1024);
        int th = Mathf.Clamp(Mathf.RoundToInt(h), 8, 1024);

        // 【v0.2em】改藏青蓝：与黑色的关卡提示卡区分开
        Color top = new Color(0.149f, 0.212f, 0.310f, 0.95f);   // #26364F
        Color bot = new Color(0.067f, 0.102f, 0.157f, 0.96f);   // #111A28
        Color edge = new Color(0.470f, 0.627f, 0.824f, 0.35f);  // 冷蓝

        // 行间分隔线：v0.2em 起全部删除，靠行距与方块分行

        var px = new Color32[tw * th];
        for (int y = 0; y < th; y++)
        {
            float t = th > 1 ? y / (float)(th - 1) : 1f;
            Color fill = Color.Lerp(bot, top, t);
            for (int x = 0; x < tw; x++)
            {
                float cx = x + 0.5f, cy = y + 0.5f;
                float distIn;

                bool cornerX = cx < RadiusPx || cx > tw - RadiusPx;
                bool cornerY = cy < RadiusPx || cy > th - RadiusPx;
                if (cornerX && cornerY)
                {
                    float ox = cx < RadiusPx ? RadiusPx : tw - RadiusPx;
                    float oy = cy < RadiusPx ? RadiusPx : th - RadiusPx;
                    float dx = cx - ox, dy = cy - oy;
                    distIn = RadiusPx - Mathf.Sqrt(dx * dx + dy * dy);
                }
                else
                {
                    distIn = Mathf.Min(Mathf.Min(cx, tw - cx), Mathf.Min(cy, th - cy));
                }

                float alpha = Mathf.Clamp01(distIn + 0.5f);
                if (alpha <= 0.002f)
                {
                    px[y * tw + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                bool ring = distIn < 1.2f;
                Color col = ring ? edge : fill;
                float a = ring ? Mathf.Max(edge.a, fill.a * 0.9f) : fill.a;
                px[y * tw + x] = new Color32(
                    (byte)Mathf.RoundToInt(col.r * 255f),
                    (byte)Mathf.RoundToInt(col.g * 255f),
                    (byte)Mathf.RoundToInt(col.b * 255f),
                    (byte)Mathf.RoundToInt(a * alpha * 255f));
            }
        }

        if (panelTex != null)
            Destroy(panelTex);
        if (panelSprite != null)
            Destroy(panelSprite);

        panelTex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
        panelTex.name = "T_BuffBoardPanel";
        panelTex.SetPixels32(px);
        panelTex.Apply();
        panelTex.wrapMode = TextureWrapMode.Clamp;
        panelSprite = Sprite.Create(panelTex, new Rect(0, 0, tw, th),
            new Vector2(0.5f, 0.5f), 100f);
        panel.sprite = panelSprite;
    }

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>左上角锚定：x/y 是相对面板左上角的内缩量（向下为负），w/h 是**宽高**。</summary>
    /// <remarks>
    /// 【P2-C2 事故】本方法把锚点设成 (0,1)（**非拉伸**），所以 sizeDelta 直接就是宽高。
    /// 如果按"拉伸锚点"的习惯传负数（-20 = 左右各内缩 10），宽度就真变成 -20：
    /// Text 在 Wrap 模式下会**每个字折一行**，整块文字竖着铺下来，看起来像整个 UI 崩了。
    /// 这里直接拦下并报错 —— 宁可留一行红日志，也不让负宽矩形落到屏幕上。
    /// </remarks>
    void SetTopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        if (w <= 0f || h <= 0f)
        {
            Debug.LogError("[EnemyBuffBoardUI] 非法尺寸 " + w + "x" + h
                + "（锚点非拉伸时 sizeDelta 就是宽高，不能传负数）");
            w = Mathf.Max(1f, w);
            h = Mathf.Max(1f, h);
        }
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    Text CreateLabel(Transform parent, string name, string content, int size,
                     FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<GradText>();
        text.text = content;
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = align;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }
}
