using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>【P2.5-82 · P3-02】结算屏：一局打完（胜利 / 阵亡）后的成绩单。
///
/// 为什么新写一个：原来死亡走的是**旧教程面板** GameOverManager(gameOverPanel = Paneldie)，
/// 上面只有一行 "score : N"，既没有用时、强化、融合，也没有「再战一局」以外的选择。
///
/// 现在：
///   * 胜利（打完 3 波 + 首领）和失败（阵亡）**用同一块面板**，只有标题/副标题不同
///   * 5 项成绩：击杀 / 用时 / 强化次数 / 新发现融合 / 材料峰值
///   * 两个出口：再战一局 / 返回初始界面
/// </summary>
public class ResultScreenUI : MonoBehaviour
{
    public static ResultScreenUI instance;
    public static bool isOpen;

    public class RunStats
    {
        public bool win;
        public bool bossTimeout;   // 【v0.2do】首领超时判负 —— 玩家还活着，不能写「阵亡」
        public string subtitle = "";
        public int kills;
        public float seconds;
        public int upgrades;
        public int newFusions;
        public int fusionsThisRun;   // 【4a】本局实际融合次数（鼎文一局合 3 次，旧口径显示 0）
        public int codexFound;
        public int codexTotal;
        public int peakMaterial;
        // 【P4-5a】本局残响（结算屏展示用；P4-5c 再排版）
        public int echo;
        // 【2026-11-13 · A】本局难度档（0 保守 / 1 中 / 2 激进）→ 结算屏显示「难度加成」
        public int tier;
        // 【M12 · 2026-11-27】本局新解锁的成就（最多 3 条索引）+ 累计已解锁数
        public int[] achNew = new int[0];
        public int achTotal;
    }

    GameObject panel;
    Text titleText;
    Text subText;
    Text[] rowValues = new Text[6];
    Text echoNote, unlockText, codexLink;   // 【B 包】
    // 【M12】结算页成就块：小标题 + 最多 3 行（名字）+ 累计行
    Text achTitle;
    Text[] achRows = new Text[3];
    Text achFoot;
    Button unlockBtn;
    static readonly string[] RowNames = new string[]
    { "击杀数", "存活用时", "强化次数", "新发现融合", "材料峰值", "本局残响" };

    Font uiFont;
    Sprite whiteSprite;
    bool built;

    // 【S2-b · 2026-11-25】最近一次结算数据：语言切换时要拿它把文案重写一遍
    RunStats last;
    Text footText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; isOpen = false; }

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("ResultScreenUI");
        instance = go.AddComponent<ResultScreenUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        isOpen = false;
        TryBuild();
        if (panel != null) panel.SetActive(false);
    }

    void TryBuild()
    {
        if (built) return;
        uiFont = CjkFont.Get();
        whiteSprite = MakeWhiteSprite();
        SetupCanvas();
        Build();
        built = true;
    }

    void SetupCanvas()
    {
        Canvas canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 6000;      // 压过暂停菜单(5000)
        canvas.pixelPerfect = false;

        CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (gameObject.GetComponent<GraphicRaycaster>() == null)
            gameObject.AddComponent<GraphicRaycaster>();
    }

    struct RPalette
    {
        public Color bg, accent, text, dim;
        public bool cells;      // true = 三个小格；false = 三行
    }
    RPalette pal;
    Text[] heroLabels = new Text[3];
    RectTransform[] heroDivs = new RectTransform[2];

    void InitPalette()
    {
        int n = 1;
        string s = System.Environment.GetEnvironmentVariable("GB_RESULT_STYLE");
        if (!string.IsNullOrEmpty(s)) int.TryParse(s, out n);
        if (n < 1 || n > 6) n = 3;   // 【P4-13】默认 R3 深青（鼎文选定）

        RPalette p = new RPalette();
        p.cells = true;
        switch (n)
        {
            case 1:   // 冰蓝
                p.bg = new Color(0.055f, 0.082f, 0.120f, 0.96f);
                p.accent = new Color(0.612f, 0.769f, 0.894f, 1f);
                p.text = new Color(0.902f, 0.933f, 0.965f, 1f);
                p.dim = new Color(0.431f, 0.553f, 0.659f, 1f);
                break;
            case 2:   // 石墨
                p.bg = new Color(0.078f, 0.086f, 0.102f, 0.96f);
                p.accent = new Color(0.784f, 0.804f, 0.831f, 1f);
                p.text = new Color(0.941f, 0.945f, 0.953f, 1f);
                p.dim = new Color(0.478f, 0.502f, 0.537f, 1f);
                p.cells = false;
                break;
            case 3:   // 深青
                p.bg = new Color(0.043f, 0.102f, 0.110f, 0.96f);
                p.accent = new Color(0.435f, 0.839f, 0.784f, 1f);
                p.text = new Color(0.894f, 0.957f, 0.945f, 1f);
                p.dim = new Color(0.361f, 0.588f, 0.557f, 1f);
                break;
            case 4:   // 暗紫
                p.bg = new Color(0.078f, 0.063f, 0.129f, 0.96f);
                p.accent = new Color(0.706f, 0.612f, 0.910f, 1f);
                p.text = new Color(0.929f, 0.910f, 0.973f, 1f);
                p.dim = new Color(0.494f, 0.447f, 0.616f, 1f);
                p.cells = false;
                break;
            case 5:   // 冷绿
                p.bg = new Color(0.055f, 0.098f, 0.075f, 0.96f);
                p.accent = new Color(0.525f, 0.851f, 0.643f, 1f);
                p.text = new Color(0.902f, 0.961f, 0.918f, 1f);
                p.dim = new Color(0.396f, 0.588f, 0.463f, 1f);
                break;
            default:  // 6 极简黑白
                p.bg = new Color(0.043f, 0.043f, 0.047f, 0.97f);
                p.accent = new Color(0.960f, 0.960f, 0.960f, 1f);
                p.text = new Color(0.930f, 0.930f, 0.930f, 1f);
                p.dim = new Color(0.545f, 0.545f, 0.545f, 1f);
                p.cells = false;
                break;
        }
        pal = p;
        Debug.Log("[结算] 风格 " + n + (p.cells ? " · 三格" : " · 三行") + " · 主色 " + p.accent.ToString("F2"));
    }

    void Build()
    {
        InitPalette();

        panel = CreateUI("ResultPanel", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image dim = panel.AddComponent<Image>();
        dim.sprite = whiteSprite;
        dim.color = new Color(0f, 0f, 0f, 0.99f);
        dim.raycastTarget = true;

        var card = CreateUI("ResultCard", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 58f), new Vector2(640f, 850f));   // 【M12】760→850；【11-27】上移 40→58：40 时卡片下沿 998 与提示条上框 1002 只差 4px，视觉贴住
        Image cardImg = card.AddComponent<Image>();
        cardImg.sprite = UITheme.Rounded(64, 64, UITheme.RadiusL);
        cardImg.type = Image.Type.Sliced;
        cardImg.color = pal.bg;
        Outline outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.35f);
        outline.effectDistance = new Vector2(1f, -1f);

        titleText = CreateLabel(card.transform, "Title", L.T("胜利"), 40, FontStyle.Bold,
            pal.text, TextAnchor.MiddleCenter);
        SetRect(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -64f), new Vector2(560f, 52f));

        subText = CreateLabel(card.transform, "Sub", "", 16, FontStyle.Normal,
            pal.dim, TextAnchor.MiddleCenter);
        SetRect(subText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -106f), new Vector2(560f, 26f));

        var rule = CreateUI("TitleRule", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -130f), new Vector2(420f, 1f));
        var ruleImg = rule.AddComponent<Image>();
        ruleImg.sprite = whiteSprite;
        ruleImg.color = new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.45f);
        ruleImg.raycastTarget = false;

        int[] heroIdx = { 0, 1, 5 };
        int[] smallIdx = { 2, 3, 4 };

        for (int k = 0; k < heroIdx.Length; k++)
        {
            int i = heroIdx[k];
            float x = (k - 1) * 190f;

            heroLabels[k] = CreateLabel(card.transform, "Row" + i, RowNames[i], 13, FontStyle.Normal,
                pal.dim, TextAnchor.MiddleCenter);
            SetRect(heroLabels[k].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 182f), new Vector2(180f, 20f));

            rowValues[i] = CreateLabel(card.transform, "Val" + i, "-", UITheme.FontHero, FontStyle.Bold,
                pal.text, TextAnchor.MiddleCenter);
            SetRect(rowValues[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 132f), new Vector2(180f, 54f));
        }

        for (int k = 0; k < 2; k++)
        {
            float x = k == 0 ? -95f : 95f;
            var vln = CreateUI("VDiv" + k, card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 156f), new Vector2(1f, 64f));
            var vli = vln.AddComponent<Image>();
            vli.sprite = whiteSprite;
            vli.color = new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.18f);
            vli.raycastTarget = false;
            heroDivs[k] = vln.GetComponent<RectTransform>();
        }

        if (pal.cells)
        {
            for (int k = 0; k < smallIdx.Length; k++)
            {
                int i = smallIdx[k];
                float x = (k - 1) * 200f;

                var box = CreateUI("Cell" + i, card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(x, 44f), new Vector2(188f, 58f));
                var bimg = box.AddComponent<Image>();
                bimg.sprite = UITheme.Rounded(32, 32, UITheme.RadiusS);
                bimg.type = Image.Type.Sliced;
                bimg.color = new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.07f);
                bimg.raycastTarget = false;

                var lab = CreateLabel(box.transform, "L", RowNames[i], 12, FontStyle.Normal,
                    pal.dim, TextAnchor.MiddleCenter);
                SetRect(lab.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(0f, -15f), new Vector2(0f, 18f));

                rowValues[i] = CreateLabel(box.transform, "V", "-", 22, FontStyle.Bold,
                    pal.text, TextAnchor.MiddleCenter);
                SetRect(rowValues[i].rectTransform, new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(0f, 17f), new Vector2(0f, 28f));
            }
        }
        else
        {
            for (int k = 0; k < smallIdx.Length; k++)
            {
                int i = smallIdx[k];
                float y = 60f - k * 40f;   // 【M12】上移并压间距，给下面的成就块留位

                var lab = CreateLabel(card.transform, "Row" + i, RowNames[i], 18, FontStyle.Normal,
                    pal.dim, TextAnchor.MiddleLeft);
                SetRect(lab.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(-150f, y), new Vector2(260f, 28f));

                rowValues[i] = CreateLabel(card.transform, "Val" + i, "-", 20, FontStyle.Bold,
                    pal.text, TextAnchor.MiddleRight);
                SetRect(rowValues[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(150f, y), new Vector2(260f, 28f));
            }
        }

        echoNote = CreateLabel(card.transform, "EchoNote",
            "残响 = 每局按进度折算，只能用来解锁（不会消失）", 14, FontStyle.Normal,
            pal.dim, TextAnchor.MiddleCenter);
        SetRect(echoNote.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 374f), new Vector2(560f, 22f));   // 【M12】改底部锚点，避免和成就块撞

        unlockText = CreateLabel(card.transform, "Unlock", "", 17, FontStyle.Bold,
            pal.accent, TextAnchor.MiddleCenter);
        SetRect(unlockText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 346f), new Vector2(580f, 30f));   // 【M12】
        unlockText.raycastTarget = true;
        unlockBtn = unlockText.gameObject.AddComponent<Button>();
        unlockBtn.targetGraphic = null;
        unlockBtn.transition = Selectable.Transition.None;
        unlockBtn.onClick.AddListener(OpenArmory);

        // ==================== 【M12】本局成就 ====================
        // 位置在「残响/军械库提示」下方、卡片底边之上（卡高 760，底边 -380，这里最低 -262，留 118 余量）
        achTitle = CreateLabel(card.transform, "AchTitle", "", 15, FontStyle.Bold,
            pal.dim, TextAnchor.MiddleLeft);
        SetRect(achTitle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-104f, 316f), new Vector2(240f, 22f));   // 【11-27】内收：原来距卡边仅 1px
        for (int k = 0; k < 3; k++)
        {
            achRows[k] = CreateLabel(card.transform, "Ach" + k, "", 20, FontStyle.Bold,
                pal.accent, TextAnchor.MiddleLeft);
            SetRect(achRows[k].rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(26f, 288f - k * 26f), new Vector2(500f, 24f));   // 【11-27】左端与标题对齐（起点 -224）
            achRows[k].gameObject.SetActive(false);
        }
        achFoot = CreateLabel(card.transform, "AchFoot", "", 14, FontStyle.Normal,
            pal.dim, TextAnchor.MiddleRight);
        SetRect(achFoot.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(116f, 316f), new Vector2(240f, 22f));   // 【11-27】内收：原来距卡边 12px

        ResultButton(card.transform, "再战一局", new Vector2(0f, 190f), 360f, 56f,
            new Color(0.72f, 0.28f, 0.08f, 0.95f), Restart);
        ResultButton(card.transform, "返回封面", new Vector2(0f, 120f), 280f, 48f,
            new Color(0.22f, 0.22f, 0.24f, 0.95f), ReturnToCover);

        codexLink = CreateLabel(card.transform, "CodexLink", "打不过？看看它怎么打 → 图鉴",
            15, FontStyle.Normal, new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.75f),
            TextAnchor.MiddleCenter);
        SetRect(codexLink.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 44f), new Vector2(520f, 22f));
        codexLink.raycastTarget = true;
        var cbtn = codexLink.gameObject.AddComponent<Button>();
        cbtn.targetGraphic = null;
        cbtn.transition = Selectable.Transition.None;
        cbtn.onClick.AddListener(OpenCodex);

        // 【2026-11-15 · D】底部自证行：版本 + 当前关键平衡参数。
        //   看着像版本标识，实际是"改完到底生效没"的凭证 —— 守卫长秒数直接读运行时值，
        //   若哪天又被序列化/metadata 覆盖，这一行会立刻露馅（上一轮 28s 就是这么漏的）。
        float capT = LevelDirector.instance != null ? LevelDirector.instance.captainWaveTimeout : 32f;
        footText = CreateLabel(card.transform, "Foot", FootLine(capT), 12, FontStyle.Normal,
            new Color(pal.dim.r, pal.dim.g, pal.dim.b, 0.55f), TextAnchor.MiddleCenter);
        SetRect(footText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 18f), new Vector2(560f, 18f));
        footText.raycastTarget = false;
        LTexts.Exclude(footText);

        LayoutHero();   // 首次按内容排一次（Show 之后每次也会重排）

        // 【S2-b】带数值的文案自己按语言重拼，不进自动快照（快照会变成"建面板那一刻的数字"）
        LTexts.Exclude(titleText);
        LTexts.Exclude(subText);
        LTexts.Exclude(unlockText);
        LTexts.Exclude(achTitle);        // 【M12】带状态，自己按语言重拼
        for (int k = 0; k < achRows.Length; k++) LTexts.Exclude(achRows[k]);
        LTexts.Exclude(achFoot);
        for (int i = 0; i < rowValues.Length; i++) LTexts.Exclude(rowValues[i]);
        LTexts.ApplyAll(panel.transform);
        LTexts.ReportOverflow(panel.transform, "Result");   // 【S2-b3】定宽文案体检
        L.OnChanged -= OnLangChanged;
        L.OnChanged += OnLangChanged;
    }

    /// <summary>【P4-13】三段大数字按「内容实测宽度」分配，竖杠落在相邻列中点：
    ///   击杀 3 位、用时 10:00+ 5 字符、残响 4 位都能放下；总宽超 560 时按比例压，不换行。</summary>
    /// <summary>【M12】结算页成就块：最多 3 条「本局新解锁」+ 累计 N/20。没有新成就时只留累计行。</summary>
    void RefreshAchievements(RunStats st)
    {
        if (achTitle == null) return;
        int[] idx = st.achNew ?? new int[0];
        for (int k = 0; k < 3; k++)
        {
            bool on = k < idx.Length;
            achRows[k].gameObject.SetActive(on);
            if (!on) continue;
            int ai = idx[k];
            string nm = (ai >= 0 && ai < Achievements.NamesZh.Length) ? L.T(Achievements.NamesZh[ai]) : "?";
            achRows[k].text = "☑  " + nm;
        }
        achTitle.text = idx.Length > 0 ? L.T("本局成就") : L.T("本局无新成就");
        achFoot.text = L.T("累计 {0} / {1}", st.achTotal, Achievements.Count);
    }

    void LayoutHero()
    {
        int[] idx = { 0, 1, 5 };
        float[] minW = { 120f, 210f, 130f };
        float gap = 24f;

        Canvas.ForceUpdateCanvases();

        float[] w = new float[3];
        for (int k = 0; k < 3; k++)
        {
            Text t = rowValues[idx[k]];
            float pw = t != null ? t.preferredWidth + 30f : minW[k];
            w[k] = Mathf.Max(minW[k], pw);
        }

        float total = w[0] + w[1] + w[2] + gap * 2f;
        if (total > 560f)
        {
            float sc = 560f / total;
            for (int k = 0; k < 3; k++) w[k] *= sc;
            total = 560f;
        }

        float left = -total * 0.5f;
        float cur = left;
        float[] cx = new float[3];
        for (int k = 0; k < 3; k++)
        {
            cx[k] = cur + w[k] * 0.5f;
            cur += w[k] + gap;
        }

        for (int k = 0; k < 3; k++)
        {
            if (heroLabels[k] != null)
            {
                heroLabels[k].rectTransform.anchoredPosition = new Vector2(cx[k], 182f);
                heroLabels[k].rectTransform.sizeDelta = new Vector2(w[k], 20f);
            }
            Text v = rowValues[idx[k]];
            if (v != null)
            {
                v.rectTransform.anchoredPosition = new Vector2(cx[k], 132f);
                v.rectTransform.sizeDelta = new Vector2(w[k], 54f);
            }
        }

        if (heroDivs[0] != null)
            heroDivs[0].anchoredPosition = new Vector2(left + w[0] + gap * 0.5f, 156f);
        if (heroDivs[1] != null)
            heroDivs[1].anchoredPosition = new Vector2(left + w[0] + gap + w[1] + gap * 0.5f, 156f);
    }

    Button ResultButton(Transform parent, string label, Vector2 anchored, float w, float h, Color color,
        UnityEngine.Events.UnityAction onClick)
    {
        var go = CreateUI(label, parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), anchored, new Vector2(w, h));
        Image img = go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        // 【P4-13 · B5】主按钮金底深字 / 次按钮深底金边 —— 一眼看出该按哪个
        UIButtons.Style(btn, img, label);
        btn.onClick.AddListener(onClick);
        UITheme.Kind rk = UITheme.KindOf(label);
        var t = CreateLabel(go.transform, "T", label,
            rk == UITheme.Kind.Primary ? UITheme.FontH1 : UITheme.FontH2, FontStyle.Bold,
            UIButtons.TextColor(rk), TextAnchor.MiddleCenter);
        SetRect(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return btn;
    }

    void OpenArmory()
    {
        ArmoryUI.EnsureExists();
        if (ArmoryUI.instance != null) ArmoryUI.instance.Show();
    }

    void OpenCodex()
    {
        CodexUI.EnsureExists();
        if (CodexUI.instance != null) CodexUI.instance.Show();
    }

    public void Show(RunStats st)
    {
        if (!built) TryBuild();
        if (st == null) return;

        // 【v0.2do】阵亡 / 超时分开：玩家有血有弹被写「阵亡」是误导
        // 【v0.2fl · 鼎文定稿】三种结局各说各的，不再用「阵亡」一概而论
        // 【S2-b】文案写入抽成 ApplyRuntimeTexts：Show 与“切换语言”走同一条，不会两套口径
        last = st;
        ApplyRuntimeTexts();

        rowValues[3].fontSize = 24;

        isOpen = true;
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        PanelFade.In(panel);   // 【C3】0.15s 淡入 + 上浮 12px
        UiSfx.Open();
        PauseHub.Acquire("result");
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    /// <summary>【S2-b】把 last 这套数据写成界面文案 —— Show 与“切换语言”共用这一条，口径不会分家。</summary>
    void ApplyRuntimeTexts()
    {
        RunStats st = last;
        if (st == null) return;

        if (st.win)
        {
            titleText.text = L.T("胜   利");
            titleText.color = pal.accent;
            // 【i18n-2】st.subtitle 由 LevelDirector 端本地化好（含胜利/失败/倒在首领战三种），这里直接用
        // 【i18n-2】上游可能已本地化（LevelDirector），也可能是原始中文（探针/其它调用方）
        //   → T1：还是中文就查表，已是英文原样用
        subText.text = string.IsNullOrEmpty(st.subtitle) ? L.T("首领已被击杀") : L.T1(st.subtitle);
            subText.color = new Color(0.85f, 0.83f, 0.8f);
        }
        else if (st.bossTimeout)
        {
            titleText.text = L.T("未  通  关");
            titleText.color = new Color(0.95f, 0.75f, 0.35f);
            subText.text = string.IsNullOrEmpty(st.subtitle) ? L.T("首领未被击杀 · 时间耗尽") : L.T1(st.subtitle);
            subText.color = new Color(0.86f, 0.78f, 0.62f);
        }
        else
        {
            titleText.text = L.T("阵   亡");
            titleText.color = new Color(0.95f, 0.35f, 0.3f);
            subText.text = string.IsNullOrEmpty(st.subtitle) ? L.T("你倒下了 · 首领未被击杀") : L.T1(st.subtitle);
            subText.color = new Color(0.86f, 0.62f, 0.58f);
        }

        rowValues[0].text = st.kills + "";
        rowValues[1].text = FmtTime(st.seconds);
        rowValues[2].text = L.T("{0} 次", st.upgrades);
        // 【P4-13】值改短格式：长句会向左溢出，看起来「全跑到左边框」
        // 【4a】旧口径只数"新发现"，全部图鉴解锁后永远显示 0（实测：一局合 3 次仍显示 0 种）
        rowValues[3].text = L.T("{0} 次 · 新 {1} 种", st.fusionsThisRun, st.newFusions);
        rowValues[4].text = st.peakMaterial + "";
        // 【P4-5c】残响：本局 +N（累计 M）
        // 【2026-11-13 · A】难度 > 保守时追加「难度加成 ×1.25 / ×1.55」，让玩家知道升级难度是有回报的
        rowValues[5].text = st.tier > 0
            ? L.T("+{0}（难度 ×{1}）", st.echo, MetaProgress.MulOf(st.tier).ToString("F2"))
            : "+" + st.echo;
        rowValues[5].color = pal.accent;

        RefreshAchievements(st);   // 【M12】

        LayoutHero();   // 数字变了就重排（10 分钟以上也放得下）

        // 【B 包】「还差 N」只在差值 <= 150（约 2 局收益）时才喊 —— 差 400 是打击不是激励
        if (unlockText != null)
        {
            bool has = false;
            MetaUnlock.NodeInfo best = default(MetaUnlock.NodeInfo);
            for (int i = 0; i < MetaUnlock.Nodes.Length; i++)
            {
                if (MetaUnlock.IsUnlocked(MetaUnlock.Nodes[i].node)) continue;
                if (!has || MetaUnlock.Nodes[i].cost < best.cost) { best = MetaUnlock.Nodes[i]; has = true; }
            }
            // 【v0.2di】入口常驻。原来的 else 分支直接 SetActive(false)：
            //   全部解锁后，这行文字连同点击区一起消失 —— 全解锁的玩家反而点不进
            //   结算屏上唯一的军械库入口。现在四种状态都保留这行，只是文案不同。
            unlockText.gameObject.SetActive(true);
            if (!has)
            {
                unlockText.text = L.T("▸ 军械库：已全部解锁　点这里去看看");
            }
            else
            {
                int diff = best.cost - SaveSystem.Data.echo;
                if (diff <= 0)
                    unlockText.text = L.T("▸ 可解锁：{0}（现在就能买）　点这里去军械库", best.title);
                else if (diff <= 150)
                    unlockText.text = L.T("▸ 可解锁：{0}（还差 {1}）　点这里去军械库", best.title, diff);
                else
                    unlockText.text = L.T("▸ 下一个解锁项：{0}（还差 {1}）　点这里去军械库", best.title, diff);
            }
        }

        if (footText != null)
        {
            float capT2 = LevelDirector.instance != null ? LevelDirector.instance.captainWaveTimeout : 32f;
            footText.text = FootLine(capT2);
        }

        Debug.Log("[RESULT] 解锁行：" + (unlockText != null ? unlockText.text : "(空)"));
    }

    static string FootLine(float capT)
    {
        return L.T("v{0} · 守卫长 {1}s · 骨甲 −35%", LevelDirector.RunVersion, capT.ToString("0"));
    }

    /// <summary>【S2-b】语言切换：本屏有数据就整套重写。</summary>
    void OnLangChanged()
    {
        if (isOpen || last != null) ApplyRuntimeTexts();
    }

    static string FmtTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
        return L.T("{0} 分 {1} 秒", s / 60, (s % 60).ToString("00"));
    }

    void Update()
    {
        if (!isOpen || !PadFocus.Can("result")) return;
        // 【v0.2fb】结算手柄（这个界面原来一行手柄代码都没有）
        if (InputHub.PadDown(InputHub.PadA))
        {
            Restart();
        }
        else if (InputHub.PadDown(InputHub.PadB))
        {
            ReturnToCover();
        }
        // 【v0.2fh】结算屏两个文字链接也接手柄：X = 军械库，Y = 图鉴
        else if (InputHub.PadDown(InputHub.PadX))
        {
            OpenArmory();
        }
        else if (InputHub.PadDown(InputHub.PadY))
        {
            OpenCodex();
        }

        // 【2026-11-15】处理过的按键本帧不再传给下层（防同帧双吃）
        PadFocus.Consume();
    }

    void Restart()
    {
        // 【B 包】真的"再战"：跳过封面，直接进选枪（旧版和「返回封面」行为完全一样）
        GameAudio.Save();
        isOpen = false;
        CoverUI.skipToGunSelect = true;
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        BuffRuntime.Reset();
        PauseHub.Release("result");   // 【S3·B18】先按归属还，再兜底清
        PauseHub.ForceResume("结算·再战");
        SceneManager.LoadScene(0);
    }

    void ReturnToCover()
    {
        GameAudio.Save();
        isOpen = false;
        CoverUI.skipToGunSelect = false;
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        BuffRuntime.Reset();
        PauseHub.Release("result");   // 【S3·B18】同上
        PauseHub.ForceResume("结算·回封面");
        AmbientDirector.StopAll();   // 【2026-11-01】回封面停环境音（同 PauseMenu 那条）
        SceneManager.LoadScene(0);
    }

    // ---- 小工具（抄 PauseMenu 的排版手法，保证同一套观感）----
    Button CreateMenuButton(Transform parent, string label, Vector2 anchored, Color color,
        UnityEngine.Events.UnityAction onClick)
    {
        var go = CreateUI(label, parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            anchored, new Vector2(360f, 64f));
        Image img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.95f, 0.72f, 0.28f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.9f, 0.85f, 1f);
        colors.pressedColor = new Color(0.7f, 0.68f, 0.64f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);

        Text text = CreateLabel(go.transform, "Text", label, 28, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        return btn;
    }

    static Sprite MakeWhiteSprite()
    {
        Texture2D tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    GameObject CreateUI(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 anchored, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = amin;
        rt.anchorMax = amax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
        return go;
    }

    static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 anchored, Vector2 size)
    {
        rt.anchorMin = amin;
        rt.anchorMax = amax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
    }

    Text CreateLabel(Transform parent, string name, string content, int size, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.text = content;
        t.font = uiFont;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    void OnDestroy()
    {
        PauseHub.Release("result");   // 【S3·B18】兜底
        L.OnChanged -= OnLangChanged;
        if (instance == this) { instance = null; isOpen = false; }
    }
}
