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
///   * 收起态（默认）：3 行，每行「敌人名 + Lv.层数 + 各项累计」—— 一眼扫完
///   * 展开态（Tab）：每类敌人逐项列出被加强过的副作用 + 各自层数 + 累计数值
///   * 层数刚变化的那一行会闪一下（纯视觉，不弹窗、不打断）
///
/// 设计约束（沿用本工程已有约定）：
///   * 只读展示：所有 Text `raycastTarget = false`，不碰任何 CanvasGroup / GraphicRaycaster
///   * 嵌套 Canvas sortingOrder = 100：压在主 HUD(0) 之上，选卡(200)/弹窗(900)/暂停(5000) 之下
///   * 布局全用显式 anchoredPosition（本工程吃过 LayoutGroup 在"未完成布局时读到 0"的亏），
///     并自动纳入 DebugPanel 的「UI 出界自查」（它是 FindObjectsOfType&lt;RectTransform&gt; 动态扫的）
/// </summary>
public class EnemyBuffBoardUI : MonoBehaviour
{
    public static EnemyBuffBoardUI instance;

    /// <summary>展开/收起。Tab 已全局确认未被任何系统占用。</summary>
    public KeyCode toggleKey = KeyCode.Tab;

    const int RowCount = 3;
    // 【B 包】缩版：框变小 + 行高压低（字号在上面的 Build 里同步降），整体透明度 0.6
    const float WidthCompact = 404f;
    const float WidthDetail = 430f;
    const float TitleH = 26f;
    const float RowHCompact = 24f;
    const float DetailNameH = 24f;   // 展开态的"名字行"高
    const float DetailLineH = 26f;   // 展开态每项占一行
    const float PadTop = 8f;
    const float PadBottom = 8f;
    const float NameColW = 124f;     // 「兔子　Lv.12」实测 112px，留 12px 余量

    static readonly EnemyKind[] Kinds =
    {
        EnemyKind.Bunny, EnemyKind.Bear, EnemyKind.Elephant
    };

    GameObject root;
    Text title;
    Text hint;                        // 右上角的「Tab 展开」（标题拆两截 —— "敌人进化 共 27 层 被强化 3/3（Tab 收起）" 实测 433px 超宽）
    Text[] nameTexts = new Text[RowCount];
    Text[] bodyTexts = new Text[RowCount];

    Font font;
    Sprite white;
    bool built;
    bool detailed;

    readonly int[] lastLayers = new int[RowCount];
    readonly float[] flashUntil = new float[RowCount];
    readonly int[] layoutCounts = new int[RowCount];   // 【P2-C2】上次重排时各类敌人的项数（变了才重排）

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

        if (Input.GetKeyDown(toggleKey))
        {
            detailed = !detailed;
            for (int i = 0; i < RowCount; i++)
                layoutCounts[i] = -1;   // 强制重排
            Layout();
        }

        Refresh();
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

        var bg = root.AddComponent<Image>();
        bg.sprite = white;
        bg.color = new Color(0.04f, 0.05f, 0.07f, 0.66f);
        bg.raycastTarget = false;

        var outline = root.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.45f, 0.3f, 0.45f);
        outline.effectDistance = new Vector2(2f, -2f);

        title = CreateLabel(root.transform, "Title", "", 19, FontStyle.Bold,
            new Color(0.95f, 0.72f, 0.35f), TextAnchor.MiddleLeft);
        hint = CreateLabel(root.transform, "Hint", "", 16, FontStyle.Normal,
            new Color(0.62f, 0.66f, 0.72f), TextAnchor.UpperRight);

        for (int i = 0; i < RowCount; i++)
        {
            nameTexts[i] = CreateLabel(root.transform, "N" + i, "", 19, FontStyle.Bold,
                Color.white, TextAnchor.UpperLeft);
            bodyTexts[i] = CreateLabel(root.transform, "B" + i, "", 18, FontStyle.Normal,
                new Color(0.86f, 0.88f, 0.92f), TextAnchor.UpperLeft);
        }

        detailed = false;
        Layout();

        // 【修3】★ 原来把 CanvasGroup 挂在本组件所在对象（EnemyBuffBoardUI）上，
        //   可见的画布根却是 root（EnemyBuffBoardRoot）⇒ 透明度一点没生效。
        //   缩小的做法也错了：只改宽度常量，字号没动 ⇒ 看起来"没变化"。
        //   现在：整体等比缩放 0.5（pivot 在左上角，缩完仍贴左上）+ alpha 0.35。
        var cg = root.GetComponent<CanvasGroup>();
        if (cg == null) cg = root.AddComponent<CanvasGroup>();
        cg.alpha = 0.35f;
        root.transform.localScale = Vector3.one * 0.5f;
        built = true;
    }

    /// <summary>重排。两种模式的行高差别很大（收起 28 / 展开**按实际项数**），
    ///   而且展开态行数会变（最多 7 项）—— 行高写死会直接压到下一行，必须显式重算。</summary>
    void Layout()
    {
        var rt = root.GetComponent<RectTransform>();
        float w = detailed ? WidthDetail : WidthCompact;

        // 标题 + 右上角提示：同一行、两个 label（合一个会超宽）。
        //   ⚠️ 【P2-C2 事故修复】锚点是 (0,1) 即**非拉伸** → sizeDelta 就是宽高，**必须为正**。
        //   第一版照搬"拉伸锚点"的写法传了 -20（本意左右各内缩 10）→
        //   宽度变成 -20 → Text(Wrap) 每字折一行 → 文字竖着糊在屏幕左侧（鼎文实测到）。
        SetTopLeft(title.rectTransform, 10f, -PadTop, w - 130f, TitleH);
        if (hint != null)
            SetTopLeft(hint.rectTransform, w - 120f, -PadTop, 110f, TitleH);

        if (!detailed)
        {
            float rowH = RowHCompact;
            rt.sizeDelta = new Vector2(w, PadTop + TitleH + RowCount * rowH + PadBottom);
            for (int i = 0; i < RowCount; i++)
            {
                float y = -(PadTop + TitleH + i * rowH);
                SetTopLeft(nameTexts[i].rectTransform, 10f, y, NameColW, rowH);
                SetTopLeft(bodyTexts[i].rectTransform, 10f + NameColW, y,
                           w - NameColW - 20f, rowH);
            }
            return;
        }

        float yy = -(PadTop + TitleH);
        for (int i = 0; i < RowCount; i++)
        {
            int n = Mathf.Max(1, BuffRuntime.EnemyBuffLineCount(Kinds[i]));
            float bodyH = n * DetailLineH;
            SetTopLeft(nameTexts[i].rectTransform, 10f, yy, w - 20f, DetailNameH);
            SetTopLeft(bodyTexts[i].rectTransform, 10f, yy - DetailNameH, w - 20f, bodyH);
            yy -= DetailNameH + bodyH;
        }
        rt.sizeDelta = new Vector2(w, -yy + PadBottom);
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
            Layout();   // 【P2-C2】展开态行高随项数变（最多 7 项）—— 不重排会压到下一行

        title.text = "敌人进化　共 " + totalLayers + " 层　被强化 " + buffedKinds + "/3";
        if (hint != null)
            hint.text = toggleKey + (detailed ? " 收起" : " 展开");

        for (int i = 0; i < RowCount; i++)
        {
            EnemyKind k = Kinds[i];
            var s = BuffRuntime.Get(k);

            // 层数刚变化 → 这一行闪 0.9 秒（不弹窗、不打断）
            if (lastLayers[i] >= 0 && s.buffLayers > lastLayers[i])
                flashUntil[i] = Time.unscaledTime + 0.9f;
            lastLayers[i] = s.buffLayers;

            bool flash = Time.unscaledTime < flashUntil[i];

            Color tint = BuffRuntime.EnemyTint(k);
            nameTexts[i].color = flash
                ? Color.Lerp(tint, new Color(1f, 0.95f, 0.5f), 0.7f)
                : tint;

            nameTexts[i].text = BuffRuntime.KindShortName(k) + "　Lv." + s.buffLayers;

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
                ? new Color(0.52f, 0.55f, 0.6f)
                : (flash ? new Color(1f, 0.92f, 0.55f) : new Color(0.86f, 0.88f, 0.92f));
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
        var text = go.AddComponent<Text>();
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
