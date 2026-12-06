using System;
using UnityEngine;
using UnityEngine.UI;

public class BuffChoiceUI : MonoBehaviour
{
    public static BuffChoiceUI instance;

    /// <summary>【v0.2fg】面板是否开着（焦点仲裁用；比查 panel.activeSelf 更直白）。</summary>
    public static bool isOpen;

    /// <summary>【P4-5d】面板真的在屏上（不只是门闩）。</summary>
    public static bool IsLive
    {
        get
        {
            BuffChoiceUI i = instance;
            return i != null && i.panel != null && i.panel.activeInHierarchy;
        }
    }

    GameObject panel;
    GameObject[] cards = new GameObject[3];
    Image[] cardImgs = new Image[3];    // 【P2-C5b】锁定期间卡片变暗，解锁后变亮

    // 【v0.2dj】v2 卡面：类型徽记 + 稀有度丝带 + 大数值
    Text[] cardMetas = new Text[3];
    Text[] cardValues = new Text[3];
    Image[] cardRibbons = new Image[3];
    Image[] cardEmblems = new Image[3];
    Image[] cardHalos = new Image[3];
    Image[] cardGlows = new Image[3];   // 【v0.2dn】选中外发光

    // 【v0.2de】手柄选卡：LB/RB 移动，A 确认，B 跳过
    int padSel = -1;
    int hoverIdx = -1;                  // 【v0.2dn】鼠标悬停的卡片
    Outline[] cardOutlines = new Outline[3];
    Text[] playerTitles = new Text[3];
    Text[] playerDescs = new Text[3];
    Text[] enemyNames = new Text[3];   // 【P2-C2】敌人名 + Lv.当前 → Lv.本次
    Text[] enemyTexts = new Text[3];
    Text[] enemyStacks = new Text[3];  // 【P2-C2】这类敌人已经攒下的强化明细
    BuffOffer[] currentOffers;
    int offerNo;
    string lastOfferDump = "";
    static string Tile(BuffOffer o) { return o.playerTitle + "<" + o.enemyKind + ">"; }
    Text hintText;      // 【P2-C5】刚弹出时显示「稍等…」
    Text panelTitle;    // 【S2-c】标题（切语言要重写）
    Text skipLabel;     // 【S2-c】跳过按钮字（带材料数，不能进 ApplyAll 快照）
    Image overlayImg;   // 【P2-C5】刚弹出时呼吸闪烁

    [Header("Skip / 跳过（P2-A5-③ · 2026-10-02）")]
    [Tooltip("跳过一次强化能换到的材料数（原来什么都不给，是死按钮）")]
    public int skipMaterialReward = 10;
    Font uiFont;
    Sprite whiteSprite;
    bool built;
    bool autoShown;   // 【自测】GB_BUFFTEST=1 时的自动弹出标记
    // ---- 输入护栏（刻意不碰 GraphicRaycaster / CanvasGroup）----
    // 【P2-C5 修复】鼎文反馈：「面板弹出时我还在打，容易误触，等发现已经过去了」。
    //   三道防线：
    //     ① 只认「面板打开之后新起的一次按压」（lastPressAt > openedAt）
    //     ② 刚弹出的 ArmDelay 秒内**完全不接受任何选择**（点击和快捷键都不认）
    //     ③ 这段时间遮罩呼吸闪烁 + 提示改为「稍等…」→ 足够显眼让他注意到
    float openedAt = -999f;
    float lastPressAt = -999f;
    const float ArmDelay = 0.8f;   // 【P2-C5b】1.2 → 0.8（鼎文反馈等太久；配合卡片变亮提示）

    void ArmPanel()
    {
        openedAt = Time.unscaledTime;
    }

    bool CanClick()
    {
        return lastPressAt > openedAt && ArmedNow();
    }

    /// <summary>【v0.2fb】手柄专用：不该要求「鼠标按过一次」。
    ///   旧逻辑 CanClick 要求 lastPressAt > openedAt，纯手柄玩家 lastPressAt 永远是 -999，
    ///   于是 buff 卡的 A 键永远点不动。手柄只用防误触延迟。</summary>
    bool CanPadClick()
    {
        // 【v0.2fc】0.8s 的保护期是为「按住鼠标开火时弹卡」防误触的；
        //   手柄是 RB 开火、A 确认，不存在同一个键的误触，
        //   而且这局「卡片 108.4s 弹出、109.2s 就死了」，0.8s 保护期把整个面板寿命吃掉了。
        return Time.unscaledTime > openedAt + PadArmDelay;
    }

    const float PadArmDelay = 0.25f;

    bool ArmedNow()
    {
        return Time.unscaledTime > openedAt + ArmDelay;
    }

    /// <summary>【P2-C5b】鼠标点击闸门：要求「这次按压的**按下时刻**」本身就在解锁之后。
    ///   既能挡住「面板刚弹还在连点射击」，又不会因为同帧抢跑而漏掉正常点击。</summary>
    bool ClickOk(GameObject go)
    {
        if (!ArmedNow())
            return false;
        ClickStamp cs = go != null ? go.GetComponent<ClickStamp>() : null;
        if (cs == null)
            return CanClick();      // 兜底（没有 ClickStamp 时退回旧逻辑）
        return cs.downAt > openedAt + ArmDelay;
    }

    void HandleKeys()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            Choose(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            Choose(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            Choose(2);
        else if (Input.GetKeyDown(KeyCode.Space))
            Skip();

        // 【v0.2fg】焦点仲裁：只有本面板在最上层时才吃手柄键
        if (!PadFocus.Can("buff"))
            return;

        // 【v0.2de】手柄：LB/RB 换选、A 确认、B 跳过
        bool changed = false;
        if (InputHub.PadDown(InputHub.PadLB)) { padSel = (padSel < 0) ? 2 : (padSel + 2) % 3; changed = true; }
        if (InputHub.PadDown(InputHub.PadRB)) { padSel = (padSel < 0) ? 0 : (padSel + 1) % 3; changed = true; }
        if (changed) { ApplyPadHighlight(); UiSfx.Click(); }

        if (padSel >= 0 && InputHub.PadDown(InputHub.PadA))
        {
            if (CanPadClick()) { Debug.Log("[BUFF·来源] 手柄 A → " + padSel); Choose(padSel); }
            else UiSfx.Error();
        }
        if (InputHub.PadDown(InputHub.PadB)) Skip();
    }

    void ApplyPadHighlight()
    {
        // 【v0.2fg】选中源按「最后使用的设备」决定。
        //   旧版写死「鼠标悬停优先」，鼎文用鼠标点过卡后光标停在某张上，
        //   手柄怎么切 LB/RB 都被鼠标压住 → 表现成「手柄控制不了」。
        int sel = InputHub.UsingGamepad
            ? (padSel >= 0 ? padSel : hoverIdx)
            : (hoverIdx >= 0 ? hoverIdx : padSel);

        for (int i = 0; i < 3; i++)
        {
            bool on = (i == sel);

            if (cards[i] != null)
            {
                var rt = cards[i].GetComponent<RectTransform>();
                rt.anchoredPosition = new Vector2((i - 1) * (CardW + CardGap), 40f + (on ? 7f : 0f));
                cards[i].transform.localScale = on ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
            }

            if (cardGlows[i] != null) cardGlows[i].enabled = on;

            if (cardOutlines[i] != null)
            {
                cardOutlines[i].effectColor = on
                    ? new Color(1f, 0.89f, 0.55f, 1f)
                    : new Color(1f, 1f, 1f, 0.18f);
                cardOutlines[i].effectDistance = on ? new Vector2(4f, -4f) : new Vector2(2f, -2f);
            }
        }
    }


    public static void EnsureExists()
    {
        if (instance != null)
            return;

        var go = new GameObject("BuffChoiceUI");
        instance = go.AddComponent<BuffChoiceUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        L.OnChanged -= OnLangChanged;
        L.OnChanged += OnLangChanged;
    }

    /// <summary>【S2-c】语言变了：静态标题/提示/按钮重写 + 当前三张卡整套重建（面板是建一次常驻的）。</summary>
    void OnLangChanged()
    {
        if (!built || panel == null) return;
        if (panelTitle != null) panelTitle.text = L.T("选择一项增益");
        if (skipLabel != null) skipLabel.text = L.T("跳过（+{0} 材料）", skipMaterialReward);
        for (int i = 0; i < 3; i++)
            if (playerTitles[i] != null) playerTitles[i].text = L.T("玩家增益");
        if (currentOffers != null) ReapplyOffers();
        if (panel.activeInHierarchy)
            for (int i = 0; i < 3; i++) FitDesc(i);   // 英文比中文长，行数要重新量
    }

    bool padSeeded;

    void Update()
    {
        if (!built)
            TryBuild();

        if (!built || panel == null)
            return;

        // 【自测】GB_BUFFTEST=1：开局 2 秒自动弹出增益卡，配合 GB_SHOTTEST 截图验收版式
        if (!autoShown && System.Environment.GetEnvironmentVariable("GB_BUFFTEST") == "1"
            && Time.unscaledTime > 2f)
        {
            autoShown = true;
            ShowOffers();
            Debug.Log("[BUFF] 自测：自动弹出增益卡");
            return;
        }

        if (panel.activeSelf)
        {
            // 【v0.2fc】面板刚打开：默认选中第 1 张（手柄玩家不用先按 LB 才有焦点）
            if (!padSeeded)
            {
                padSeeded = true;
                if (padSel < 0) padSel = 0;
                ApplyPadHighlight();
            }
            if (Input.GetMouseButtonDown(0))
                lastPressAt = Time.unscaledTime;

            // 【P2-C5b】刚弹出：遮罩呼吸 + 卡片压暗 + 提示「稍等」
            bool armed = ArmedNow();
            if (overlayImg != null)
            {
                float a = armed
                    ? 0.84f
                    : Mathf.Lerp(0.76f, 0.90f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f));
                overlayImg.color = new Color(0f, 0f, 0f, a);
            }
            // 锁定期间卡片明显压暗，解锁后恢复 → 一眼能看出「现在能不能点」
            for (int i = 0; i < cardImgs.Length; i++)
            {
                if (cardImgs[i] == null)
                    continue;
                Color c = cardImgs[i].color;
                c.a = armed ? 0.96f : 0.45f;
                cardImgs[i].color = c;
            }
            if (hintText != null)
                // 【v0.2fm · 鼎文】手柄提示统一走底部提示带，这行只留键鼠路径，不再重复。
                hintText.text = armed
                    ? L.T("鼠标点卡片　·　键盘 1 / 2 / 3 也可以")
                    : L.T("稍等…（防止误触）　　马上就能点了");

            if (armed)
                HandleKeys();
            return;
        }

        // 面板已关：下次打开重新 seed
        padSeeded = false;

        // 【v0.2ez】先把到点的延时卡收进队列
        BuffRuntime.PollDelayedOffers();

        if (BuffRuntime.pendingOffers <= 0)
            return;

        // 【v0.2ez · 方案 1】最小间隔 25s：不到点就继续打，到点再弹
        if (!BuffRuntime.CanOpenOffer)
            return;

        if (OtherMenuOpen())
            return;

        var player = FindObjectOfType<PlayerHealth>();
        if (player != null && player.ispd)
            return;

        ShowOffers();
    }

    bool OtherMenuOpen()
    {
        // 【B3 同批】关间休整面板开着时不要叠一层增益三选一（鼎文：两个面板同时弹）
        if (IntermissionUI.IsLive)
            return true;

        if (CoverUI.IsShowing || PauseMenu.isOpen || GunSelectUI.IsShowing)
            return true;

        if (UpgradeManager.instance == null)
            return false;

        if (UpgradeManager.instance.chooseGunPanel != null &&
            UpgradeManager.instance.chooseGunPanel.activeInHierarchy)
            return true;

        if (UpgradeManager.instance.secondSelectPanel != null &&
            UpgradeManager.instance.secondSelectPanel.activeInHierarchy)
            return true;

        return false;
    }

    void TryBuild()
    {
        Canvas canvas = UiScaler.Main();
        if (canvas == null)
            return;

        uiFont = LoadChineseFont();
        whiteSprite = MakeWhiteSprite();
        Build(canvas.transform);
        built = true;
    }

    Font LoadChineseFont()
    {
        return CjkFont.Get();
    }

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    void Build(Transform canvas)
    {
        panel = CreateUI("BuffChoicePanel", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var overlay = panel.AddComponent<Image>();
        overlay.sprite = whiteSprite;
        overlay.color = new Color(0f, 0f, 0f, 0.84f);
        overlay.raycastTarget = true;
        overlayImg = overlay;   // 【P2-C5】给「刚弹出时呼吸闪烁」用

        var nestedCanvas = panel.AddComponent<Canvas>();
        nestedCanvas.overrideSorting = true;
        nestedCanvas.sortingOrder = 200;
        panel.AddComponent<GraphicRaycaster>();

        var title = CreateLabel(panel.transform, "Title", L.T("选择一项增益"), 36, FontStyle.Bold,
            new Color(0.97f, 0.93f, 0.84f), TextAnchor.MiddleCenter);
        panelTitle = title;
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(900f, 48f));

        // 【v0.2fm】标题下金发丝线（与结算/图鉴同一套语言）
        var tRule = CreateUI("TitleRule", panel.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -74f), new Vector2(180f, 1f));   // 【P4-13】3px → 1px 细线
        var tRuleImg = tRule.AddComponent<Image>();
        tRuleImg.sprite = whiteSprite;
        tRuleImg.color = new Color(1f, 0.80f, 0.38f, 0.75f);
        tRuleImg.raycastTarget = false;

        var hint = CreateLabel(panel.transform, "Hint", L.T("玩家增益会永久保留，同时会强化一种敌人"), 17, FontStyle.Normal, new Color(0.85f, 0.85f, 0.85f), TextAnchor.MiddleCenter);
        SetRect(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(1200f, 32f));
        hintText = hint;

        float[] xs = { -430f, 0f, 430f };
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            cards[i] = CreateCard(panel.transform, xs[i], out playerTitles[i], out playerDescs[i],
                                  out enemyNames[i], out enemyTexts[i], out enemyStacks[i]);
            DecorateCard(i);   // 【v0.2dj】重排成 v2 版式（绝对定位）
            cardImgs[i] = cards[i].GetComponent<Image>();
            cards[i].AddComponent<ClickStamp>();

            // 【v0.2dn】鼠标悬停 → 选中抬升
            var hv = cards[i].AddComponent<UICardHover>();
            hv.index = i;
            hv.onHover = OnHoverCard;
            var btn = cards[i].GetComponent<Button>();
            btn.onClick.AddListener(() => { if (ClickOk(cards[index])) Choose(index); else UiSfx.Error(); });   // 【P2.5-80】被挡=错误音
        }

        // 【v0.2fm · 鼎文】跳过是主按钮（10 料换一次不选）：保持居中、上移到 y=106（占 74~138），
        //   底部全局提示带（30~74）正好落在它下方。原来 y=70 会压住提示带。
        var skip = CreateButton(panel.transform, L.T("跳过（+{0} 材料）", skipMaterialReward), new Vector2(0f, 112f), new Vector2(288f, 52f), UITheme.BgButton);   // 【P4-13】缩 20% + 冷蓝灰
        skipLabel = skip.GetComponentInChildren<Text>();
        // 【P4-13】圆角必须换 sprite：九宫格 8px（只加 Outline 还是直角）
        UITheme.Card(skip.GetComponent<Image>(), UITheme.RadiusBtn, UITheme.BgButton);
        skip.gameObject.AddComponent<ClickStamp>();
        GameObject skipGo = skip.gameObject;
        skip.onClick.AddListener(() => { UiSfx.Click(); if (ClickOk(skipGo)) Skip(); else UiSfx.Error(); });   // 【P2.5-80】

        panel.SetActive(false);
        StartCoroutine(Warmup());   // 【v0.2dn】预热卡面贴图，避免首次弹出时卡顿
    }

    void OnHoverCard(int idx)
    {
        if (hoverIdx == idx) return;
        hoverIdx = idx;
        ApplyPadHighlight();
    }

    /// <summary>【v0.2dn】把 9 种增益的卡面/徽记/发光贴图分散到多帧预热。
    ///   上一版是第一次弹出时同一帧生三张 340×465 贴图 → 卡顿一帧，玩家看到背景透出来。</summary>
    System.Collections.IEnumerator Warmup()
    {
        foreach (PlayerBuffId id in System.Enum.GetValues(typeof(PlayerBuffId)))
        {
            string kind, emblem, rarity;
            Color kc, rc;
            Describe(id, out kind, out kc, out emblem, out rarity, out rc);
            CardFaceSprite(kc, rc);
            EmblemSprite(emblem);
            GlowSprite();
            yield return null;
        }
    }

    GameObject CreateCard(Transform parent, float x, out Text pTitle, out Text pDesc,
                          out Text enemyName, out Text enemyText, out Text enemyStack)
    {
        var card = CreateUI("BuffCard", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 10f), new Vector2(380f, 500f));
        var img = card.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = new Color(0.12f, 0.14f, 0.18f, 0.96f);

        var btn = card.AddComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.97f, 1f, 1f);
        colors.pressedColor = new Color(0.75f, 0.85f, 0.95f, 1f);
        colors.selectedColor = Color.white;
        btn.colors = colors;
        btn.targetGraphic = img;

        var outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.75f, 1f, 0.7f);
        outline.effectDistance = new Vector2(3f, -3f);

        var layout = card.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 22, 22);
        layout.spacing = 10;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        pTitle = CreateLabel(card.transform, "PTitle", L.T("玩家增益"), 26, FontStyle.Bold, new Color(0.45f, 0.95f, 0.7f), TextAnchor.MiddleCenter);
        AddLayout(pTitle.gameObject, 40);

        pDesc = CreateLabel(card.transform, "PDesc", "", 20, FontStyle.Normal, Color.white, TextAnchor.UpperCenter);
        AddLayout(pDesc.gameObject, 84);

        var line = CreateUI("Line", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 3f));
        var lineImg = line.AddComponent<Image>();
        lineImg.sprite = whiteSprite;
        lineImg.color = new Color(1f, 1f, 1f, 0.22f);
        lineImg.raycastTarget = false;
        AddLayout(line, 4);

        // 【P2-C2】敌人区改**三段式**（原来只有一句 “该敌人生命增加 35%”，
        //   玩家根本不知道这个代价已经叠了几层、自己上次是不是也强化过它）：
        //     ① 敌人名 + 层数——“兔子 (Bunny) 变强　Lv.2 → Lv.3”（颜色跟随场上染色）
        //     ② 本次强化项 ——“本次：该敌人生命增加 35%”
        //     ③ 已有累计  ——“已有：生命 +82% ×2 · 速度 +18% ×1”
        enemyName = CreateLabel(card.transform, "EName", "", 22, FontStyle.Bold, new Color(1f, 0.55f, 0.4f), TextAnchor.MiddleCenter);
        AddLayout(enemyName.gameObject, 30);

        enemyText = CreateLabel(card.transform, "EDesc", "", 20, FontStyle.Normal, new Color(1f, 0.82f, 0.78f), TextAnchor.UpperCenter);
        AddLayout(enemyText.gameObject, 92);

        enemyStack = CreateLabel(card.transform, "EStack", "", 17, FontStyle.Normal, new Color(0.74f, 0.76f, 0.82f), TextAnchor.UpperCenter);
        AddLayout(enemyStack.gameObject, 96);

        return card;
    }

    // 【v0.2dm】canvas 实测 1600×900、scaleFactor 1.2 —— 设计稿像素就是 canvas 单位，
    //   千万别再乘 1.2（上一版就是这样把卡放大到 547×749 屏幕像素）。
    // 【v0.2dn】卡整体缩到 340×465（设计 380×520 × 0.895），字号等比缩
    const float CardW = 340f;
    const float CardH = 465f;
    const float CardGap = 50f;

    /// <summary>【v0.2dm】把 CreateCard 建出来的竖排布局改成 v2 版式。
    ///   坐标全部按设计稿（1600×900 画布 / 卡 380×520 / 间距 56），游戏 1920×1080 → 一律 ×1.2。
    ///   定位改成「距卡顶多少像素」的 top 锚点，从卡顶往下累加；
    ///   上一版字叠在一起就是中心点算术错位（数值框 218..286 压住描述 252..348）。</summary>
    void DecorateCard(int i)
    {
        if (cards[i] == null) return;

        var layout = cards[i].GetComponent<VerticalLayoutGroup>();
        if (layout != null) layout.enabled = false;

        var crt = cards[i].GetComponent<RectTransform>();
        crt.sizeDelta = new Vector2(CardW, CardH);
        crt.anchoredPosition = new Vector2((i - 1) * (CardW + CardGap), 40f);

        // 卡面兜底（真正的脸在 ApplyCardMeta 里按类型/稀有度烘焙）
        var cimg = cards[i].GetComponent<Image>();
        if (cimg != null)
        {
            cimg.sprite = CardFaceSprite(new Color(0.91f, 0.42f, 0.20f), new Color(0.55f, 0.55f, 0.55f));
            cimg.color = Color.white;
            cimg.type = Image.Type.Simple;
        }

        // 轮廓只用于「选中发光」，不再充当稀有度边框（边框已烘进卡面）
        var ol = cards[i].GetComponent<Outline>();
        if (ol != null)
        {
            ol.effectDistance = new Vector2(2f, -2f);
            ol.effectColor = new Color(1f, 1f, 1f, 0.18f);
        }
        cardOutlines[i] = ol;

        // 徽记光晕（先建 → 落在徽记下面）；设计稿：距顶 108、直径 120
        var halo = CreateUI("EmblemHalo", cards[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 136f), new Vector2(107f, 107f));
        var haloImg = halo.AddComponent<Image>();
        haloImg.raycastTarget = false;
        haloImg.sprite = HaloSprite();
        haloImg.color = new Color(1f, 1f, 1f, 0.35f);
        cardHalos[i] = haloImg;

        // 徽记：设计稿 r=40 → 直径 80
        var emb = CreateUI("Emblem", cards[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 136f), new Vector2(72f, 72f));
        cardEmblems[i] = emb.AddComponent<Image>();
        cardEmblems[i].raycastTarget = false;
        cardEmblems[i].preserveAspect = true;

        // 顶部稀有度丝带：宽 w-48、高 7、距顶 16、两端渐隐
        var rib = CreateUI("Ribbon", cards[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 215f), new Vector2(297f, 6f));
        cardRibbons[i] = rib.AddComponent<Image>();
        cardRibbons[i].sprite = RibbonSprite();
        cardRibbons[i].raycastTarget = false;

        // 标题：font 32，中心距顶 176
        PlaceTop(playerTitles[i], 139f, 304f, 36f);
        playerTitles[i].fontSize = 29;
        playerTitles[i].alignment = TextAnchor.MiddleCenter;

        // 类型 · 稀有度：font 16，中心距顶 218
        cardMetas[i] = CreateLabel(cards[i].transform, "Meta", "", 14, FontStyle.Bold,
            new Color(0.62f, 0.66f, 0.72f), TextAnchor.MiddleCenter);
        PlaceTop(cardMetas[i], 184f, 304f, 22f);

        // 主数值：font 54，中心距顶 252
        cardValues[i] = CreateLabel(cards[i].transform, "Value", "", 48, FontStyle.Bold,
            new Color(0.498f, 0.878f, 0.541f), TextAnchor.MiddleCenter);
        PlaceTop(cardValues[i], 198f, 304f, 54f);

        // 描述：两行，设计稿 336 / 366、行高 30
        PlaceTop(playerDescs[i], 282f, 286f, 64f);
        playerDescs[i].fontSize = 17;
        playerDescs[i].lineSpacing = 1.13f;
        playerDescs[i].alignment = TextAnchor.MiddleCenter;
        playerDescs[i].color = new Color(0.808f, 0.816f, 0.824f);

        // 分隔线：已烘进卡面贴图，这个旧对象关掉（避免又出一根亮线）
        var lineT = cards[i].transform.Find("Line");
        if (lineT != null) lineT.gameObject.SetActive(false);

        // 代价单行：font 15，中心距顶 436
        PlaceTop(enemyNames[i], 379f, 340f, 22f);
        enemyNames[i].fontSize = 13;
        enemyNames[i].alignment = TextAnchor.MiddleCenter;

        // 层数：距顶 470
        PlaceTop(enemyStacks[i], 410f, 340f, 20f);
        enemyStacks[i].fontSize = 11;
        enemyStacks[i].alignment = TextAnchor.MiddleCenter;

        if (enemyTexts[i] != null) enemyTexts[i].gameObject.SetActive(false);

        // 【v0.2dn】选中外发光：环形柔光贴图，最后建 → 画在最上层（中间全透明，不遮字）
        var glow = CreateUI("Glow", cards[i].transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(CardW + 36f, CardH + 36f));
        var glowImg = glow.AddComponent<Image>();
        glowImg.raycastTarget = false;
        glowImg.enabled = false;
        cardGlows[i] = glowImg;
    }

    /// <summary>按「距卡片顶部多少像素」定位：top 锚点 + 上沿对齐。</summary>
    void PlaceTop(Text t, float yFromTop, float w, float h)
    {
        if (t == null) return;
        var rt = t.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -yFromTop);
        rt.sizeDelta = new Vector2(w, h);
    }

    // ---------- v2 卡片元数据 ----------

    static void Describe(PlayerBuffId id, out string kind, out Color kindColor,
        out string emblem, out string rarity, out Color rarityColor)
    {
        Color ATK = new Color(0.91f, 0.42f, 0.20f);
        Color MOV = new Color(0.25f, 0.71f, 0.60f);
        Color SUR = new Color(0.42f, 0.78f, 0.62f);
        Color ECO = new Color(0.85f, 0.66f, 0.23f);
        Color CTL = new Color(0.52f, 0.68f, 0.92f);

        Color COMMON = new Color(0.55f, 0.55f, 0.55f);
        Color RARE = new Color(0.31f, 0.64f, 0.91f);
        Color LEGEND = new Color(0.91f, 0.72f, 0.31f);

        switch (id)
        {
            case PlayerBuffId.FireRate: kind = "攻击"; kindColor = ATK; emblem = "chevron"; rarity = "普通"; rarityColor = COMMON; break;
            case PlayerBuffId.Projectile: kind = "攻击"; kindColor = ATK; emblem = "star"; rarity = "稀有"; rarityColor = RARE; break;
            case PlayerBuffId.MaxHp: kind = "生存"; kindColor = SUR; emblem = "shield"; rarity = "普通"; rarityColor = COMMON; break;
            case PlayerBuffId.Regen: kind = "生存"; kindColor = SUR; emblem = "coin"; rarity = "普通"; rarityColor = COMMON; break;
            case PlayerBuffId.Armor: kind = "生存"; kindColor = SUR; emblem = "shield"; rarity = "稀有"; rarityColor = RARE; break;
            case PlayerBuffId.Lifesteal: kind = "生存"; kindColor = SUR; emblem = "coin"; rarity = "传说"; rarityColor = LEGEND; break;
            case PlayerBuffId.Speed: kind = "机动"; kindColor = MOV; emblem = "chevron"; rarity = "普通"; rarityColor = COMMON; break;
            case PlayerBuffId.Cost: kind = "经济"; kindColor = ECO; emblem = "coin"; rarity = "普通"; rarityColor = COMMON; break;
            case PlayerBuffId.Freeze: kind = "控制"; kindColor = CTL; emblem = "star"; rarity = "稀有"; rarityColor = RARE; break;
            default: kind = "攻击"; kindColor = ATK; emblem = "star"; rarity = "普通"; rarityColor = COMMON; break;
        }
    }

    /// <summary>把描述里的第一个数字抽成大号数值（如「+18%」）。抽不到就不显示。</summary>
    static string ExtractValue(PlayerBuffId id, string desc)
    {
        if (string.IsNullOrEmpty(desc)) return "";
        var m = System.Text.RegularExpressions.Regex.Match(desc, @"[-+]?\d+(?:\.\d+)?%?");
        if (!m.Success) return "";

        string v = m.Value;
        bool negative = id == PlayerBuffId.Cost || v.StartsWith("-");
        if (v.StartsWith("-")) v = v.Substring(1);
        if (v.StartsWith("+")) v = v.Substring(1);
        return (negative ? "-" : "+") + v;
    }

    void ApplyCardMeta(int i, PlayerBuffId id, string desc)
    {
        string kind, emblem, rarity;
        Color kc, rc;
        Describe(id, out kind, out kc, out emblem, out rarity, out rc);

        if (cardMetas[i] != null) { cardMetas[i].text = L.T(kind) + " · " + L.T(rarity); cardMetas[i].color = rc; }
        if (cardRibbons[i] != null) cardRibbons[i].color = rc;
        if (cardHalos[i] != null) cardHalos[i].color = new Color(kc.r, kc.g, kc.b, 0.35f);
        if (cardEmblems[i] != null) { cardEmblems[i].sprite = EmblemSprite(emblem); cardEmblems[i].color = kc; }
        if (cardValues[i] != null) cardValues[i].text = ExtractValue(id, desc);

        // 【v0.2dm】卡面按「类型色内描边 + 稀有度外框」重新烘焙
        var cimg = cards[i].GetComponent<Image>();
        if (cimg != null) cimg.sprite = CardFaceSprite(kc, rc);

        var ol = cards[i].GetComponent<Outline>();
        if (ol != null) ol.effectColor = new Color(rc.r, rc.g, rc.b, 0.22f);

        // 【v0.2dn】选中发光按稀有度色
        if (cardGlows[i] != null)
        {
            cardGlows[i].sprite = GlowSprite();
            cardGlows[i].color = new Color(rc.r, rc.g, rc.b, 0.95f);
        }
    }

    // ---------- 程序化贴图（v0.2dm 重做） ----------

    static string ColorKey(Color c)
    {
        return ((int)(c.r * 255)).ToString("X2") + ((int)(c.g * 255)).ToString("X2") + ((int)(c.b * 255)).ToString("X2");
    }

    /// <summary>圆角矩形的有向距离：&gt;0 在内部（值=离边距离），&lt;0 在外部。</summary>
    static float RoundRectDist(float x, float y, float w, float h, float r)
    {
        float qx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r);
        float qy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        float d = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        return -d;
    }

    static readonly System.Collections.Generic.Dictionary<string, Sprite> faceCache =
        new System.Collections.Generic.Dictionary<string, Sprite>();

    /// <summary>卡面整张烘焙：真圆角 + 垂直渐变 + 稀有度外框 + 类型内描边。
    ///   一次画进贴图，替代「1px 精灵拉伸」（渐变失效）和「Outline 假边框」（四角毛边）。</summary>
    static Sprite CardFaceSprite(Color typeColor, Color rarityColor)
    {
        string key = ColorKey(typeColor) + "|" + ColorKey(rarityColor);
        Sprite cached;
        if (faceCache.TryGetValue(key, out cached) && cached != null) return cached;

        int W = (int)CardW, H = (int)CardH;
        Color top = new Color(0.149f, 0.176f, 0.227f);   // 设计稿 (38,45,58)
        Color bot = new Color(0.063f, 0.075f, 0.098f);   // 设计稿 (16,19,25)
        const float R = 16f;                             // 设计稿圆角 18 × 0.895
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            Color baseC = Color.Lerp(bot, top, (float)y / (H - 1));   // 贴图 y=0 是底部
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                float d = RoundRectDist(x + 0.5f, y + 0.5f, W, H, R);
                if (d <= -1.2f) { px[row + x] = new Color32(0, 0, 0, 0); continue; }
                Color c = baseC;
                if (d < 2.3f) c = Color.Lerp(c, rarityColor, 0.60f);
                else if (d < 4.7f) c = Color.Lerp(c, typeColor, 0.30f);

                // 【v0.2dm】分隔线直接烘进卡面：运行时 Image 的 alpha 混合结果不可控
                //   （设 0.16 实测渲染出 0.40），烘进贴图才能保证和设计稿一致。
                float dTop = (H - 1 - y);
                if (dTop >= 370f && dTop < 371f && x > 36 && x < W - 37)
                    c = Color.Lerp(c, Color.white, 0.10f);

                px[row + x] = new Color(c.r, c.g, c.b, Mathf.Clamp01(d + 0.6f));
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        var sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        faceCache[key] = sp;
        return sp;
    }

    static Sprite glowSprite;

    /// <summary>【v0.2dn】选中外发光：沿卡面圆角的环形柔光，中间透明（画在上层也不遮字）。
    ///   贴图只烘一张白图，颜色由 Image.color 按稀有度染。</summary>
    static Sprite GlowSprite()
    {
        if (glowSprite != null) return glowSprite;

        int W = (int)CardW + 36, H = (int)CardH + 36;
        float R = 26f;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                float d = RoundRectDist(x + 0.5f, y + 0.5f, W, H, R);
                float t = (d - 2f) / 11f;
                float a = Mathf.Exp(-t * t) - 0.18f;
                a = Mathf.Clamp01(a);
                px[row + x] = new Color(1f, 1f, 1f, a);
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        var sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        glowSprite = sp;
        return sp;
    }

    static Sprite ribbonSprite;
    /// <summary>丝带：圆角白条 + 两端 48px 渐隐，按稀有度色染色。</summary>
    static Sprite RibbonSprite()
    {
        if (ribbonSprite != null) return ribbonSprite;
        int W = 297, H = 6;
        const float R = 3f, Fade = 36f;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                float d = RoundRectDist(x + 0.5f, y + 0.5f, W, H, R);
                float a = Mathf.Clamp01(d + 0.5f);
                a *= Mathf.Clamp01(Mathf.Min(x / Fade, (W - 1 - x) / Fade));
                px[row + x] = new Color(1f, 1f, 1f, a);
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        ribbonSprite = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        return ribbonSprite;
    }

    static Sprite haloSprite;
    /// <summary>徽记背后的柔光（设计稿是高斯的圆），按类型色染色。</summary>
    static Sprite HaloSprite()
    {
        if (haloSprite != null) return haloSprite;
        const int N = 128;
        var px = new Color32[N * N];
        float c = (N - 1) * 0.5f;
        for (int y = 0; y < N; y++)
        {
            int row = y * N;
            for (int x = 0; x < N; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Exp(-(2.1f * r) * (2.1f * r));
                px[row + x] = new Color(1f, 1f, 1f, a);
            }
        }
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        haloSprite = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        return haloSprite;
    }

    static readonly System.Collections.Generic.Dictionary<string, Sprite> embCache =
        new System.Collections.Generic.Dictionary<string, Sprite>();

    /// <summary>点到线段距离（归一到 [-1,1] 坐标系），用于拼箭头类徽记。</summary>
    static float SegDist(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay;
        float wx = px - ax, wy = py - ay;
        float t = Mathf.Clamp01((wx * vx + wy * vy) / Mathf.Max(1e-6f, vx * vx + vy * vy));
        float dx = wx - vx * t, dy = wy - vy * t;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>徽记是否落在形状内（dx,dy ∈ [-1,1]，y 向上）。形状按设计稿重画。</summary>
    static bool EmblemHit(string kind, float dx, float dy)
    {
        if (kind == "chevron")
        {
            const float hw = 0.105f;   // 设计稿线宽 r*0.22 的一半
            return SegDist(dx, dy, -0.52f, 0.20f, 0f, -0.30f) < hw
                || SegDist(dx, dy, 0f, -0.30f, 0.52f, 0.20f) < hw
                || SegDist(dx, dy, -0.52f, -0.24f, 0f, -0.74f) < hw
                || SegDist(dx, dy, 0f, -0.74f, 0.52f, -0.24f) < hw;
        }

        float r = Mathf.Sqrt(dx * dx + dy * dy);

        if (kind == "shield")
        {
            if (dy > 0.55f || dy < -0.60f) return false;
            float wmax = dy < -0.12f ? 0.52f * (1f - (-0.12f - dy) / 0.48f) : 0.52f;
            return Mathf.Abs(dx) < wmax;
        }

        if (kind == "coin")
        {
            return Mathf.Abs(r - 0.80f) < 0.10f || r < 0.36f;
        }

        // star / burst：16 尖爆裂星，中心镂空
        if (r < 0.26f) return false;
        float ang = Mathf.Atan2(dy, dx) + Mathf.PI * 0.5f;
        const float seg = Mathf.PI / 8f;
        float t2 = Mathf.Repeat(ang, seg) / seg;
        return r < Mathf.Lerp(1f, 0.44f, t2);
    }

    /// <summary>徽记贴图：4× 超采样后盒式降采样，消除发丝笔画与锯齿（上一版看着糊的主因）。</summary>
    static Sprite EmblemSprite(string kind)
    {
        if (string.IsNullOrEmpty(kind)) kind = "star";
        Sprite s;
        if (embCache.TryGetValue(kind, out s) && s != null) return s;

        const int N = 96, SS = 4;
        int M = N * SS;
        var px = new Color32[N * N];
        float c = (M - 1) * 0.5f;

        for (int y = 0; y < N; y++)
        {
            int row = y * N;
            for (int x = 0; x < N; x++)
            {
                int hit = 0;
                for (int sy = 0; sy < SS; sy++)
                {
                    float py = (y * SS + sy - c) / c;
                    for (int sx = 0; sx < SS; sx++)
                    {
                        float pxx = (x * SS + sx - c) / c;
                        if (EmblemHit(kind, pxx, py)) hit++;
                    }
                }
                px[row + x] = new Color(1f, 1f, 1f, hit / (float)(SS * SS));
            }
        }

        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        s = Sprite.Create(tex, new Rect(0, 0, N, N), new Vector2(0.5f, 0.5f), 100f);
        embCache[kind] = s;
        return s;
    }

    /// <summary>【P2.5-78】按文字实际高度撑开标签框。
    ///   原来 Box 高度写死 + verticalOverflow=Overflow ⇒ 长文案会溢出到下一个元素上（「自动回复 15%」那张牌的字重叠）。</summary>
    static void FitLabel(Text t, float minH)
    {
        if (t == null)
            return;
        var le = t.GetComponent<LayoutElement>();
        if (le == null)
            return;
        float h = Mathf.Max(minH, t.preferredHeight);
        le.minHeight = h;
        le.preferredHeight = h;
    }

    void FitCard(int i)
    {
        // 【v0.2dn】v2 版式是绝对定位，不再按文字高度撑开卡片；保留方法名给旧调用点
    }

    /// <summary>【v0.2dn】描述最多两行：按「两行的高度」做容限，而不是拍一个固定值。
    ///   Unity 行高约 1.45 em，再乘 lineSpacing 1.13，两行约 55，旧阈值 44 把两行误判成三行，直接缩到 13px。</summary>
    void FitDesc(int i)
    {
        Text t = playerDescs[i];
        if (t == null) return;
        t.fontSize = 17;
        if (t.preferredHeight > 2f * 17f * 1.45f * 1.13f + 4f) t.fontSize = 15;
        if (t.preferredHeight > 2f * 15f * 1.45f * 1.13f + 4f) t.fontSize = 13;
    }

    static void AddLayout(GameObject go, float height)
    {
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0;
    }

    Button CreateButton(Transform parent, string label, Vector2 anchored, Vector2 size, Color color)
    {
        var go = CreateUI("SkipButton", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), anchored, size);
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.45f, 0.45f, 0.5f, 1f);
        colors.pressedColor = new Color(0.2f, 0.2f, 0.22f, 1f);
        btn.colors = colors;

        var text = CreateLabel(go.transform, "Text", label, 28, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;

        return btn;
    }

    GameObject CreateUI(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchored, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
        return go;
    }

    void SetRect(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchored, Vector2 size)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
    }

    Text CreateLabel(Transform parent, string name, string content, int size, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<Text>();
        text.text = content;
        text.font = uiFont;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = align;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>【S2-c · 2026-11-25】把三张卡的文案按**当前语言**重铺一遍。
    ///   为什么不是直接写 o.playerTitle：那句话里嵌着随机数值（「射速 +12%」），
    ///   翻好的句子无法再查表 —— 所以只存 id + 数值，渲染时现拼（见 BuffRuntime.PlayerDesc）。</summary>
    void ReapplyOffers()
    {
        if (currentOffers == null) return;
        for (int i = 0; i < 3; i++)
        {
            if (i >= currentOffers.Length || playerTitles[i] == null) continue;

            var o = currentOffers[i];
            int v1 = Mathf.RoundToInt(o.playerValue);
            int v2 = Mathf.RoundToInt(o.playerValue2);
            string desc = BuffRuntime.PlayerDesc(o.playerId, v1, v2);
            playerTitles[i].text = BuffRuntime.PlayerTitle(o.playerId);
            playerDescs[i].text = desc;
            ApplyCardMeta(i, o.playerId, desc);   // 【v0.2dj】徽记/稀有度/大数值
            // 描述行数适配不能在这里做：面板未激活时 preferredHeight 量不准（见 ShowOffers 里的注释）

            // 【P2-C2】敌人名 + 强化项 + 当前层数。层数**另起一行** ——
            //   实测「大象 (Elephant) 变强　Lv.27 → Lv.28」= 393px > 卡片可用 336px，
            //   硬塞在同一行会把卡面撑破。
            int nowLayers = BuffRuntime.Get(o.enemyKind).buffLayers;
            // 【2026-11-27】中文不再夹 Lv.：中文「0 级 → 1 级」，英文保留 Lv.N（鼎文反馈三选一混英文）
            string lv = nowLayers <= 0
                ? (L.IsEN ? "First upgrade (Lv.0 → Lv.1)" : "首次强化（0 级 → 1 级）")
                : (L.IsEN ? ("Lv." + nowLayers + " → Lv." + (nowLayers + 1))
                          : (nowLayers + " 级 → " + (nowLayers + 1) + " 级"));

            // 【v0.2dj】代价压成一行：图标 + 敌方名，层数另起一行小字
            enemyNames[i].text = "▲ " + L.T("敌方：") + BuffRuntime.EnemyTitle(o.enemyKind, o.enemyId);
            // 颜色跟场上染色一致；未被强化过时退成橙红，保住“这是代价”的提示
            enemyNames[i].color = nowLayers > 0 ? BuffRuntime.EnemyTint(o.enemyKind)
                                               : new Color(1f, 0.55f, 0.4f);

            enemyTexts[i].text = "";   // v2：本次明细不再单列，卡面只留一行代价 + 层数
            enemyStacks[i].text = lv;
        }
    }

    void ShowOffers()
    {
        BuffRuntime.MarkOfferOpened();   // 【v0.2ez】锁住下一个 25s
        currentOffers = BuffRuntime.RollThreeOffers();
        // 【v0.2ev · 诊断】每次弹卡都记一条：第几次 / 时间 / 候选三张（增益<代价怪>）
        //   用途：统计弹卡频率、重复率、是否同一张卡刚选过又出现
        offerNo++;
        lastOfferDump = "";
        if (currentOffers != null)
            for (int i = 0; i < currentOffers.Length; i++)
                lastOfferDump += (i > 0 ? " | " : "") + Tile(currentOffers[i]);
        Debug.Log("[卡] 第 " + offerNo + " 次 弹出 t=" + Time.time.ToString("F1")
            + " 已发卡=" + BuffRuntime.offersGiven
            + " 候选=" + lastOfferDump);
        ReapplyOffers();

        panel.transform.SetAsLastSibling();

        // 【v0.2dn】先定遮罩色再显示，避免第一帧用旧/淡的 alpha
        if (overlayImg != null) overlayImg.color = new Color(0f, 0f, 0f, 0.84f);
        hoverIdx = -1;
        panel.SetActive(true);
        PanelFade.In(panel);   // 【C3】0.15s 淡入 + 上浮 12px
        // 【P2.5-78】适配必须放在「面板激活之后」：面板 inactive 时布局不参与计算，
        //   量到的宽度是 RectTransform 默认的 100 ⇒ preferredHeight 全错（实测框高恒为 100）。
        for (int i = 0; i < 3; i++)
            FitCard(i);
        for (int i = 0; i < 3; i++)
            FitDesc(i);
        LTexts.ReportOverflow(panel.transform, "BuffChoice");   // 【S2-c】定宽文本体检（GB_FITAUDIT=1）
        ApplyPadHighlight();
        UiSfx.Open();   // 【P2.5-80】
        BuffRuntime.uiOpen = true;
        isOpen = true;
        PauseHub.Acquire("buff");
        ArmPanel();
        DumpCardGeo("show");
    }

    /// <summary>【v0.2dm 自测】GB_CARDLOG=1：把三张卡及每个子元素的实测坐标打进日志，
    ///   用来核对「设计稿坐标 → 屏幕像素」的换算是否准确（不再靠截图反推）。</summary>
    void DumpCardGeo(string tag)
    {
        if (System.Environment.GetEnvironmentVariable("GB_CARDLOG") != "1") return;

        Canvas cv = UiScaler.Main();
        if (cv != null)
        {
            var cvrt = cv.GetComponent<RectTransform>();
            Debug.Log("[CARDGEO] " + tag + " canvas=" + cvrt.rect.width + "x" + cvrt.rect.height + " scale=" + cv.scaleFactor);
        }

        for (int i = 0; i < 3; i++)
        {
            if (cards[i] == null) continue;
            var rt = cards[i].GetComponent<RectTransform>();
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            Debug.Log("[CARDGEO] card" + i + " size=" + rt.sizeDelta + " pos=" + rt.anchoredPosition
                      + " scale=" + rt.localScale + " 左下=" + c[0] + " 右上=" + c[2]);

            for (int k = 0; k < rt.childCount; k++)
            {
                var kid = rt.GetChild(k);
                var crt = kid as RectTransform;
                if (crt == null) continue;
                var img = kid.GetComponent<Image>();
                var txt = kid.GetComponent<Text>();
                string extra = "";
                if (img != null)
                    extra += " sprite=" + (img.sprite != null ? img.sprite.name + "(" + img.sprite.rect.width + "x" + img.sprite.rect.height + ")" : "NULL")
                           + " color=" + img.color + " type=" + img.type;
                if (txt != null)
                    extra += " font=" + txt.fontSize + " text='" + txt.text + "'";
                Debug.Log("[CARDGEO]   " + kid.name + " pos=" + crt.anchoredPosition + " size=" + crt.sizeDelta
                          + " anchor=" + crt.anchorMin + " pivot=" + crt.pivot + extra);
            }
        }
    }

    /// <summary>【P2.5-82】无头试玩专用：直接选第 index 张。
    ///   跳过"防误触"的解锁延迟（AutoDelay 是给人手的，机器不需要）。</summary>
    public void AutoChoose(int index)
    {
        if (panel == null || !panel.activeSelf)
            return;
        Choose(index);
    }

    void Choose(int index)
    {
        if (currentOffers == null || index < 0 || index >= currentOffers.Length)
            return;

        Debug.Log("[卡] 第 " + offerNo + " 次 选择 → " + Tile(currentOffers[index])
            + "（索引 " + index + "）· 候选 " + lastOfferDump);
        BuffRuntime.ApplyOffer(currentOffers[index]);
        SoundLibrary.Play("SFX_Upgrade_Choose");   // 【P2.5-80】
        Close();
    }

    void Skip()
    {
        // 【P2-A5-③ · 2026-10-02】「跳过」原来 = 白丢一次成长（不拿增益、也不吃敌人代价），
        // 在"代价本来就看不见"的前提下它严格劣于随便选一个 -> 玩家永远不该点。
        // 改成"用跳过换材料"：跳过得材料，是真正可权衡的第三个选项。
        MaterialWallet.mat += skipMaterialReward;
        Close();
    }

    /// <summary>【v0.2fm · 取证】只有 GB_UISHOT 截图探针会调，用来在任意时刻把增益卡摆到屏幕上。</summary>
    public void DebugShowOffers()
    {
        ShowOffers();
    }

    public void HideImmediate()
    {
        if (panel != null)
            panel.SetActive(false);
        BuffRuntime.uiOpen = false;
        currentOffers = null;
        // 【S3·B18】直关面板必须自己还暂停：原来这里不 Release，靠后面别处 ForceResume 兜
        //   （探针/死亡路径实测留下持有者 "buff"）。
        isOpen = false;
        PauseHub.Release("buff");
    }

    void Close()
    {
        if (BuffRuntime.pendingOffers > 0)
            BuffRuntime.pendingOffers--;

        hoverIdx = -1;
        if (panel != null)
            panel.SetActive(false);
        UiSfx.Close();   // 【P2.5-80】

        BuffRuntime.uiOpen = false;
        currentOffers = null;

        // 【v0.2ez】还有排队卡时不再立刻连弹：交给 Update 等满 25s 再开
        isOpen = false;
        PauseHub.Release("buff");
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
        L.OnChanged -= OnLangChanged;
        PauseHub.Release("buff");   // 【S3·B18】兜底
    }
}
