using System;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-200)]
public class CoverUI : MonoBehaviour
{
    public static CoverUI instance;
    Text armoryBtnText;      // 【A 包】封面按钮上的残响数字
    int lastEchoShown = -1;
    public static bool isOpen;
    public static bool skipToGunSelect;
    public static bool hideTutorial;

    public static bool IsShowing
    {
        get { return instance != null && instance.panel != null && instance.panel.activeInHierarchy; }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
        isOpen = false;
        skipToGunSelect = false;
        hideTutorial = false;
    }

    GameObject panel;
    Canvas parentCanvas;   // 【P2-C2e】诊断用：封面到底挂到了哪个画布上
    GameObject settingsPanel;
    GameObject tutorialPanel;
    GameObject[] hiddenForTutorial;
    GameObject oldStartPanel;
    Text volumeValueText;
    Font uiFont;
    Sprite whiteSprite;
    bool built;

    public static void EnsureExists()
    {
        if (instance != null)
            return;

        var go = new GameObject("CoverUI");
        instance = go.AddComponent<CoverUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
        bool skip = skipToGunSelect;
        skipToGunSelect = false;
        hideTutorial = skip;
        isOpen = !skip;
        PauseHub.Acquire("cover");
        TryBuild();
        if (skip)
        {
            // 【P2-C2b 修复】跳过封面（重开一局）时，必须把场景里那套**遗留 start 按钮**
            //   （“进入教程” / “开始”）一并收掉。
            //   否则它会浮在选枪卡片上面 → 玩家不知道该点哪个。
            //   以前它恰好被挤出屏幕（y707..749 > 屏高 669）所以看不出来，
            //   补上 CanvasScaler 之后就会露出来。
            HideTutorial();
            if (panel != null)
                panel.SetActive(false);
        }
    }

    void Update()
    {
        if (!built)
            TryBuild();
        if (!built)
            return;

        // 【P2-C2e】建好后下一帧打一次布局诊断（那时 rect 才是真的）
        if (!diagDone && Time.frameCount > diagFrame)
            LogLayoutDiag();

        Watchdog();
        RefreshArmoryBadge();   // 【A 包】「军械库 · 320」
    }

    void RefreshArmoryBadge()
    {
        if (armoryBtnText == null) return;
        var d = SaveSystem.Data;
        int e = d != null ? d.echo : 0;
        if (e == lastEchoShown) return;
        lastEchoShown = e;
        armoryBtnText.text = "军械库  ·  " + e;
    }

    float watchdogAt = -1f;

    /// <summary>
    /// 【P2-C2c 防死锁】封面被隐藏了、时间又是冻结的，而屏幕上**没有任何已知的可选 UI**
    /// —— 那玩家就卡死了（顶文实测："点击玩的界面也没有任何反应"）。
    /// 这时把封面放回来，至少给一条出路。
    /// 只在 `timeScale <= 0` 时判断 → 正常游玩（timeScale=1）永远不会误触发。
    /// </summary>
    void Watchdog()
    {
        bool hidden = panel != null && !panel.activeSelf;
        if (!hidden || Time.timeScale > 0f || OtherChoiceUiUp())
        {
            watchdogAt = -1f;
            return;
        }

        if (watchdogAt < 0f)
        {
            watchdogAt = Time.unscaledTime;
            return;
        }
        if (Time.unscaledTime - watchdogAt < 3f)
            return;

        watchdogAt = -1f;
        Debug.LogWarning("[CoverUI] 看门狗：时间已冻结但屏幕上没有任何可选 UI → 把封面放回来（防卡死）");
        ShowCover();
    }

    /// <summary>屏幕上是否已有别的可选 UI（选枪 / 暂停 / 强化三选一）。</summary>
    static bool OtherChoiceUiUp()
    {
        if (GunSelectUI.IsShowing) return true;   // 含合成面板
        if (PauseMenu.isOpen) return true;        // 含叠在暂停上的融合图鉴
        if (BuffRuntime.uiOpen) return true;      // 强化三选一
        return false;
    }

    /// <summary>把封面重新显示出来（看门狗用）。</summary>
    public void ShowCover()
    {
        isOpen = true;
        if (panel != null)
            panel.SetActive(true);
        PauseHub.Acquire("cover");
        watchdogAt = -1f;
    }

    void TryBuild()
    {
        Canvas canvas = UiScaler.Main();
        if (canvas == null)
            return;

        parentCanvas = canvas;
        uiFont = LoadChineseFont();
        whiteSprite = MakeWhiteSprite();
        Build(canvas.transform);
        built = true;
        diagFrame = Time.frameCount;
        PauseHub.Acquire("cover");
        if (!isOpen && panel != null)
            panel.SetActive(false);
    }

    int diagFrame;
    bool diagDone;

    /// <summary>
    /// 【P2-C2e】一次性布局诊断：把封面挂到哪个画布、画布多大/缩放多少/位置多少、
    /// 封面 panel 的实际尺寸与屏幕坐标全打出来。
    /// 为什么需要：出界自查只能告诉你"谁出界了"，不能告诉你"画布到底发生了什么" ——
    ///   已经为这个坑来回折腾了好几轮，这次要一次看穿。
    /// </summary>
    void LogLayoutDiag()
    {
        diagDone = true;
        var sb = new System.Text.StringBuilder();

        sb.Append("[CoverUI] 布局诊断\n    父画布: ")
          .Append(parentCanvas != null ? parentCanvas.gameObject.name : "(null)");
        if (parentCanvas != null)
        {
            RectTransform crt = parentCanvas.GetComponent<RectTransform>();
            sb.Append("  isRoot=").Append(parentCanvas.isRootCanvas)
              .Append("  renderMode=").Append((int)parentCanvas.renderMode)
              .Append("  scaleFactor=").Append(parentCanvas.scaleFactor.ToString("0.###"));
            if (crt != null)
                sb.Append("\n    画布 rect ")
                  .Append(crt.rect.width.ToString("0")).Append('x').Append(crt.rect.height.ToString("0"))
                  .Append("  sizeDelta ").Append(crt.sizeDelta.ToString("0"))
                  .Append("  anchoredPos ").Append(crt.anchoredPosition.ToString("0"))
                  .Append("  pivot ").Append(crt.pivot.ToString("0.##"))
                  .Append("  localScale ").Append(crt.localScale.ToString("0.###"));
        }

        if (panel != null)
        {
            RectTransform prt = panel.GetComponent<RectTransform>();
            if (prt != null)
            {
                Vector3[] cs = new Vector3[4];
                prt.GetWorldCorners(cs);
                sb.Append("\n    封面 panel rect ")
                  .Append(prt.rect.width.ToString("0")).Append('x').Append(prt.rect.height.ToString("0"))
                  .Append("  屏幕角 x").Append(cs[0].x.ToString("0")).Append("..").Append(cs[2].x.ToString("0"))
                  .Append(" y").Append(cs[0].y.ToString("0")).Append("..").Append(cs[2].y.ToString("0"));
            }
        }

        sb.Append("\n    屏 ").Append(Screen.width).Append('x').Append(Screen.height);
        Debug.Log(sb.ToString());
    }

    void Build(Transform canvas)
    {
        panel = CreateUI("GunbondCover", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        panel.transform.SetAsLastSibling();

        var nested = panel.AddComponent<Canvas>();
        nested.overrideSorting = true;
        nested.sortingOrder = 400;
        panel.AddComponent<GraphicRaycaster>();

        var bg = panel.AddComponent<Image>();
        bg.sprite = whiteSprite;
        bg.color = new Color(0.07f, 0.07f, 0.08f, 1f);
        bg.raycastTarget = true;

        var accent = CreateUI("Accent", panel.transform, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f),
            new Vector2(0f, -52f), new Vector2(280f, 4f));
        var accentImg = accent.AddComponent<Image>();
        accentImg.sprite = whiteSprite;
        accentImg.color = new Color(0.85f, 0.42f, 0.12f, 1f);
        accentImg.raycastTarget = false;

        var title = CreateLabel(panel.transform, "Title", "GUNBOND", 96, FontStyle.Bold,
            new Color(0.95f, 0.9f, 0.82f), TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f),
            Vector2.zero, new Vector2(1100f, 140f));

        // 【P2.5-S7】副标题原为 "SURVIVAL SHOOTER" —— 那是 **Unity 官方教程**（Survival Shooter / Unite 2014）
        //   的项目名，不是本作的名字。留着它 = 自报「用了教程资产」（教程资产不能随商业作品分发），
        //   且玩家搜它会直接搜到教程页。→ 换成 GUNBOND 自己的口号。
        //   宽度核算：旧文案 15 拉丁字 ≈ 248px；新文案 "GUN × BOND · 融合" ≈ 243px → 不变宽，零溢出风险（容器 800px）
        var sub = CreateLabel(panel.transform, "Subtitle", "GUN × BOND · 融合", 26, FontStyle.Normal,
            new Color(0.62f, 0.6f, 0.56f), TextAnchor.MiddleCenter);
        SetRect(sub.rectTransform, new Vector2(0.5f, 0.52f), new Vector2(0.5f, 0.52f),
            Vector2.zero, new Vector2(800f, 40f));

        // 【P2-C2e】三个主按钮改为**锚定画布中心**（原来是 anchor(0.5,0) + 距底部固定像素）。
        //   固定像素的写法在画布尺寸/定位异常时会把按钮整体推出屏幕 ——
        //   实测「开始」落在 y724..782，而屏高只有 727 → 完全在屏幕外、点不到。
        //   改成中心锚定后，无论画布多大/被怎么推，按钮都在屏幕中央附近，点得到。
        var center = new Vector2(0.5f, 0.5f);
        // 【A 包】6 -> 5 个按钮：进入教程并入「开始」；档案并进图鉴；去掉并排挤压
        //   行距 72、按钮高 56 ⇒ 最后一个落在 -380~-436，面板底是 -450，留 14px 余量
        //   （旧版「退出」中心 -470、按钮 -436~-504，只有 14px 在屏内）
        // 【A 包·2】4 个按钮：删掉「设置」（它只有音量，且暂停菜单已有；分辨率/全屏/语言
        //   还没做进面板）。行距 72、高 60 ⇒ 最后一个下沿距屏底 72px。
        CreateMenuButton(panel.transform, "开始游戏", new Vector2(0f, -132f),
            new Color(0.72f, 0.28f, 0.08f, 0.95f), StartPressed, center, 60f);
        CreateMenuButton(panel.transform, "图鉴", new Vector2(0f, -204f),
            new Color(0.26f, 0.34f, 0.40f, 0.95f), OpenCodex, center, 60f);
        Button armoryBtn = CreateMenuButton(panel.transform, "军械库", new Vector2(0f, -276f),
            new Color(0.72f, 0.55f, 0.16f, 0.95f), OpenArmory, center, 60f);
        armoryBtnText = armoryBtn.GetComponentInChildren<Text>();
        CreateMenuButton(panel.transform, "退出游戏", new Vector2(0f, -348f),
            new Color(0.34f, 0.16f, 0.16f, 0.95f), QuitGame, center, 60f);

        // 【A 包·2】教程入口挪到右下角小按钮：一次性需求不该占主按钮位，
        //   但回头复习的人得有一条路（第一次点「开始游戏」仍会自动给教程）。
        CreateMenuButton(panel.transform, "操作说明", new Vector2(-120f, 40f),
            new Color(0.20f, 0.20f, 0.23f, 0.85f), EnterTutorial,
            new Vector2(1f, 0f), 44f, 170f);

        BuildSettings(panel.transform);
        BuildTutorial(panel.transform);
        // 【A 包】军械库已拆成独立面板 ArmoryUI（封面关了也能开）——这里不再建旧版
        // BuildArmory(panel.transform);
        // 【自测】GB_ARMORY=1 开机直接打开军械库（验收面板用）
        if (System.Environment.GetEnvironmentVariable("GB_ARMORY") == "1") OpenArmory();
        // 【自测】GB_STATS=1 开机直接打开档案（验收统计页用）
        if (System.Environment.GetEnvironmentVariable("GB_STATS") == "1") OpenStats();
        // 【自测】GB_CODEX=1 开机直接打开图鉴（验收三 tab 用）
        if (System.Environment.GetEnvironmentVariable("GB_CODEX") == "1")
        {
            CodexUI.EnsureExists();
            if (CodexUI.instance != null) CodexUI.instance.Show();
        }
    }


    // ==================== 【P4-5b】军械库（残响消费入口）====================
    GameObject armoryPanel;
    Text armoryEchoText;
    Text armoryTierText;
    Text[] armoryRowText;
    Button[] armoryRowBtn;
    Text[] armoryRowBtnText;

    void BuildArmory(Transform parent)
    {
        armoryPanel = CreateUI("ArmoryPanel", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var dim = armoryPanel.AddComponent<Image>();
        dim.sprite = whiteSprite;
        dim.color = new Color(0f, 0f, 0f, 0.78f);
        dim.raycastTarget = true;

        var card = CreateUI("ArmoryCard", armoryPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(980f, 640f));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = whiteSprite;
        cardImg.color = new Color(0.13f, 0.13f, 0.15f, 0.98f);
        var outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.42f, 0.12f, 0.7f);
        outline.effectDistance = new Vector2(2f, -2f);

        var head = CreateLabel(card.transform, "ArmoryTitle", "军械库", 34, FontStyle.Bold,
            Color.white, TextAnchor.MiddleCenter);
        SetRect(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -44f), new Vector2(400f, 44f));

        armoryEchoText = CreateLabel(card.transform, "ArmoryEcho", "", 24, FontStyle.Bold,
            new Color(0.95f, 0.78f, 0.35f), TextAnchor.MiddleCenter);
        SetRect(armoryEchoText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -88f), new Vector2(700f, 32f));

        // 【P4-5b】难度选择行（只列出已解锁的档位）
        var tRow = CreateUI("TierRow", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -130f), new Vector2(900f, 48f));
        var tImg = tRow.AddComponent<Image>();
        tImg.sprite = whiteSprite;
        tImg.color = new Color(0.22f, 0.20f, 0.16f, 0.95f);
        armoryTierText = CreateLabel(tRow.transform, "T", "", 21, FontStyle.Normal,
            new Color(0.95f, 0.85f, 0.6f), TextAnchor.MiddleLeft);
        SetRect(armoryTierText.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
            new Vector2(20f, 0f), new Vector2(-200f, 0f));
        CreateSmallButton(tRow.transform, "切换", new Vector2(-70f, 0f),
            new Color(0.36f, 0.30f, 0.14f, 0.95f), OnArmoryTier);

        int n = MetaUnlock.Nodes.Length;
        armoryRowText = new Text[n];
        armoryRowBtn = new Button[n];
        armoryRowBtnText = new Text[n];
        float top = -190f, step = 62f;

        for (int i = 0; i < n; i++)
        {
            var info = MetaUnlock.Nodes[i];
            var row = CreateUI("Row" + i, card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, top - i * step), new Vector2(900f, 54f));
            var rowImg = row.AddComponent<Image>();
            rowImg.sprite = whiteSprite;
            rowImg.color = new Color(0.19f, 0.19f, 0.22f, 0.9f);

            var txt = CreateLabel(row.transform, "T", "", 21, FontStyle.Normal,
                new Color(0.92f, 0.92f, 0.9f), TextAnchor.MiddleLeft);
            SetRect(txt.rectTransform, new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(20f, 0f), new Vector2(-200f, 0f));
            armoryRowText[i] = txt;

            var node = info.node;
            var btn = CreateSmallButton(row.transform, "解锁", new Vector2(-70f, 0f),
                new Color(0.72f, 0.28f, 0.08f, 0.95f), () => OnArmoryBuy(node));
            armoryRowBtn[i] = btn;
            armoryRowBtnText[i] = btn.GetComponentInChildren<Text>();
        }

        CreateMenuButton(card.transform, "返回", new Vector2(0f, 40f),
            new Color(0.28f, 0.28f, 0.3f, 0.95f), CloseArmory);

        armoryPanel.SetActive(false);
    }

    Button CreateSmallButton(Transform parent, string label, Vector2 anchored, Color color,
        UnityEngine.Events.UnityAction onClick)
    {
        var go = CreateUI("Btn_" + label, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            anchored, new Vector2(150f, 42f));
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);
        var t = CreateLabel(go.transform, "T", label, 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return btn;
    }

    void OnArmoryTier()
    {
        MetaUnlock.CycleTier();
        RefreshArmory();
    }

    void OnArmoryBuy(UnlockNode node)
    {
        string msg;
        bool ok = MetaUnlock.TryUnlock(node, out msg);
        Debug.Log("[军械库] " + node + " -> " + msg);
        if (!ok) UiSfx.Click();
        RefreshArmory();
    }

    public void OpenStats()
    {
        StatsUI.EnsureExists();
        if (StatsUI.instance != null) StatsUI.instance.Show();
    }

    public void OpenArmory()
    {
        ArmoryUI.EnsureExists();
        if (ArmoryUI.instance != null) ArmoryUI.instance.Show();
    }

    /// <summary>【A 包】封面「图鉴」：局外也能看图鉴（含战绩 tab）。</summary>
    public void OpenCodex()
    {
        CodexUI.EnsureExists();
        if (CodexUI.instance != null) CodexUI.instance.Show();
    }

    /// <summary>【A 包】「开始游戏」：第一次点开教程，之后直接进选枪。</summary>
    public void StartPressed()
    {
        var d = SaveSystem.Data;
        SaveSystem.EnsureMetaDefaults(d);
        if (d != null && d.seenTutorial == 0)
        {
            d.seenTutorial = 1;
            SaveSystem.MarkDirty();
            Debug.Log("[RUN] 首次开始 → 先给教程");
            EnterTutorial();
            return;
        }
        StartGameSkipTutorial();
    }

    void CloseArmory()
    {
        if (armoryPanel != null) armoryPanel.SetActive(false);
    }

    void RefreshArmory()
    {
        if (armoryEchoText == null) return;
        var d = SaveSystem.Data;
        armoryEchoText.text = "残响 " + d.echo + "　·　每局结算获得（层数×40 + 击杀×0.5 + 通关 120）";
        if (armoryTierText != null)
        {
            int eff = MetaUnlock.EffectiveTier, max = MetaUnlock.MaxTier;
            armoryTierText.text = "难度　" + MetaUnlock.TierName(eff)
                + "　（可切到：" + MetaUnlock.TierName(max) + " 上限 · 解锁更高档后才能选）";
        }
        for (int i = 0; i < MetaUnlock.Nodes.Length; i++)
        {
            var info = MetaUnlock.Nodes[i];
            bool has = MetaUnlock.IsUnlocked(info.node);
            if (armoryRowText[i] != null)
                armoryRowText[i].text = info.title + "　<color=#9a9a9a>" + info.desc + "</color>　·　残响 " + info.cost;
            if (armoryRowBtn[i] != null)
            {
                armoryRowBtn[i].interactable = !has && d.echo >= info.cost;
                if (armoryRowBtnText[i] != null) armoryRowBtnText[i].text = has ? "已解锁" : "解锁";
            }
        }
    }

    /// <summary>【P2.5-78】封面「退出游戏」：编辑器里停播放，打包后 Application.Quit。</summary>
    void QuitGame()
    {
        Debug.Log("[RUN] quit");
        GameAudio.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void BuildSettings(Transform parent)
    {
        settingsPanel = CreateUI("SettingsPanel", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var dim = settingsPanel.AddComponent<Image>();
        dim.sprite = whiteSprite;
        dim.color = new Color(0f, 0f, 0f, 0.72f);
        dim.raycastTarget = true;

        var card = CreateUI("SettingsCard", settingsPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(640f, 360f));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = whiteSprite;
        cardImg.color = new Color(0.14f, 0.14f, 0.16f, 0.98f);

        var cardOutline = card.AddComponent<Outline>();
        cardOutline.effectColor = new Color(0.85f, 0.42f, 0.12f, 0.7f);
        cardOutline.effectDistance = new Vector2(2f, -2f);

        var head = CreateLabel(card.transform, "SettingsTitle", "设置", 36, FontStyle.Bold,
            Color.white, TextAnchor.MiddleCenter);
        SetRect(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -48f), new Vector2(500f, 48f));

        var volLabel = CreateLabel(card.transform, "VolumeLabel", "音量", 24, FontStyle.Normal,
            new Color(0.9f, 0.9f, 0.9f), TextAnchor.MiddleLeft);
        SetRect(volLabel.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(150f, 24f), new Vector2(120f, 40f));

        volumeValueText = CreateLabel(card.transform, "VolumeValue", "100%", 24, FontStyle.Bold,
            new Color(0.95f, 0.72f, 0.35f), TextAnchor.MiddleRight);
        SetRect(volumeValueText.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(-70f, 24f), new Vector2(100f, 40f));

        CreateVolumeSlider(card.transform);

        CreateMenuButton(card.transform, "返回", new Vector2(0f, 36f),
            new Color(0.28f, 0.28f, 0.3f, 0.95f), CloseSettings);

        RefreshVolumeLabel(GameAudio.Volume);
        settingsPanel.SetActive(false);
    }

    void BuildTutorial(Transform parent)
    {
        tutorialPanel = CreateUI("TutorialPanel", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var dim = tutorialPanel.AddComponent<Image>();
        dim.sprite = whiteSprite;
        // 【R18】0.92 -> 0.985：底下主菜单的按钮/描边会透出来，和说明面板的边框撞在一起看着很乱
        dim.color = new Color(0.05f, 0.05f, 0.06f, 0.985f);
        dim.raycastTarget = true;

        // 【R17 2026-10-23】700 -> 560：原来底部空了 268px，三个块悬在上半部分、
        //   下沿还压住按钮（实测块 y[-116,256] vs 按钮 y[14,82]），看着很散。
        var card = CreateUI("TutorialCard", tutorialPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1080f, 500f));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = whiteSprite;
        cardImg.color = new Color(0.13f, 0.13f, 0.15f, 0.98f);
        var outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.42f, 0.12f, 0.7f);
        outline.effectDistance = new Vector2(2f, -2f);

        var head = CreateLabel(card.transform, "TTitle", "操作说明", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(head.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(900f, 48f));

        var bar = CreateUI("Bar", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -72f), new Vector2(220f, 4f));
        var barImg = bar.AddComponent<Image>();
        barImg.sprite = whiteSprite;
        barImg.color = new Color(0.85f, 0.42f, 0.12f, 1f);
        barImg.raycastTarget = false;

        // 【R13 2026-10-23】鼎文：操作说明里各项要用颜色分开，不然一坨字看不清。
        //   淡蓝 = 移动 / 淡绿 = 瞄准 / 淡橙 = 射击 / 金 = 合成 / 灰 = 暂停退出。
        //   （调色板与 HUD 的金色合成提示保持同一族，认一次就够）
        // 【R15 2026-10-23】鼎文：合成那行要排成一行（缩字号 / 加宽），
        //   并且「材料」「成长」照「操作」的模板走 —— 每项一行、每行各自配色、同字号行距。
        // 【R20 2026-10-23】按鼎文确认的方案 A 重构三列：一个事实只出现一次，
        //   操作列只放按键，材料列只讲资源循环，第三列只讲关间与生存。
        //   数值全部对齐代码真值：50 开局 / 50 解锁 / 35 消耗 / 6 结果 / 20 补料 / 25 修补 / 15 折算 / 150 超血。
        CreateHelpBlock(card.transform, new Vector2(-330f, 24f), "操作",
            "<color=#86C9FF>WASD 移动</color>\n"
            + "<color=#8FE39A>鼠标瞄准</color>\n"
            + "<color=#FFC178>左键射击（耗料）</color>\n"
            + "<color=#FFD166>" + Bindings.LabelOf(GameAction.Fusion) + " 键 合成第二类枪（50 料解锁）</color>\n"
            + "<color=#A8A49C>" + Bindings.LabelOf(GameAction.Pause) + " 暂停 / 继续</color>");
        CreateHelpBlock(card.transform, new Vector2(0f, 24f), "材料=子弹",
            "<color=#FFD166>材料 = 子弹，开枪就耗</color>\n"
            + "<color=#FFD166>开局 50，击杀掉落</color>\n"
            + "<color=#86C9FF>每波开局自动补料</color>\n"
            + "<color=#FF8A7A>见底：4 杀 / " + Bindings.LabelOf(GameAction.BloodSwap) + " 20 血换 15 料</color>\n"
            + "<color=#FFD166>合成一次扣 35 料，6 种结果</color>");
        CreateHelpBlock(card.transform, new Vector2(330f, 24f), "关间与生存",
            "<color=#FFD166>每关结束：强化/补给/修补</color>\n"
            + "<color=#FF8A7A>强化：10 种增益 + 敌人变强</color>\n"
            + "<color=#8FE39A>补给 +20 料 / 修补 +25 血</color>\n"
            + "<color=#A8A49C>满血修补折 15 料</color>\n"
            + "<color=#8FE39A>红心 +5，满血 +10</color>\n"
            + "<color=#86C9FF>超血 150，8 秒后衰减</color>");

        CreateMenuButton(card.transform, "开始游戏", new Vector2(-240f, 60f),
            new Color(0.72f, 0.28f, 0.08f, 0.95f), StartGameSkipTutorial);
        CreateMenuButton(card.transform, "返回封面", new Vector2(240f, 60f),
            new Color(0.28f, 0.28f, 0.3f, 0.95f), CloseTutorial);

        tutorialPanel.SetActive(false);
    }

    void CreateHelpBlock(Transform parent, Vector2 pos, string title, string body)
    {
        var box = CreateUI(title, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(300f, 240f));
        var img = box.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = new Color(0.1f, 0.1f, 0.12f, 1f);
        img.raycastTarget = false;

        // 【R18 2026-10-23】上一版标题与正文叠在一起了 —— 根因是 SetRect 强制 pivot=(0.5,0.5)，
        //   而这里锚点是「顶部」→ anchoredPosition.y 指的是**中心**：
        //   正文 y=-58、高 150 → 上边缘跑到 +17px，盖住标题并溢出块外。
        //   改用 SetRectTop：y 就是上边缘，元素往下长，物理上不可能再叠。
        var t = CreateLabel(box.transform, "H", title, 26, FontStyle.Bold,
            new Color(0.95f, 0.72f, 0.35f), TextAnchor.MiddleCenter);
        SetRectTop(t.rectTransform, 0f, -18f, 260f, 36f);

        // 正文：标题下沿往下 62px 起，宽 276（300 - 12×2），17px 最长行 236px 仍是一行
        var d = CreateLabel(box.transform, "B", body, 17, FontStyle.Normal,
            new Color(0.88f, 0.86f, 0.8f), TextAnchor.UpperCenter);
        SetRectTop(d.rectTransform, 0f, -62f, 276f, 158f);
        d.horizontalOverflow = HorizontalWrapMode.Wrap;
        d.verticalOverflow = VerticalWrapMode.Overflow;
        d.lineSpacing = 1.15f;
    }

    void CreateVolumeSlider(Transform parent)
    {
        var root = CreateUI("VolumeSlider", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -20f), new Vector2(480f, 28f));

        var bg = CreateUI("Background", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(bg.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        var bgImg = bg.AddComponent<Image>();
        bgImg.sprite = whiteSprite;
        bgImg.color = new Color(0.08f, 0.08f, 0.09f, 1f);

        var fillArea = CreateUI("Fill Area", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(fillArea.GetComponent<RectTransform>(), 8f, 8f, 6f, 6f);
        var fill = CreateUI("Fill", fillArea.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(fill.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
        var fillImg = fill.AddComponent<Image>();
        fillImg.sprite = whiteSprite;
        fillImg.color = new Color(0.85f, 0.42f, 0.12f, 1f);

        var handleArea = CreateUI("Handle Slide Area", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Stretch(handleArea.GetComponent<RectTransform>(), 8f, 8f, 0f, 0f);
        var handle = CreateUI("Handle", handleArea.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(22f, 36f));
        var handleImg = handle.AddComponent<Image>();
        handleImg.sprite = whiteSprite;
        handleImg.color = new Color(0.96f, 0.9f, 0.82f, 1f);

        var slider = root.AddComponent<Slider>();
        slider.fillRect = fill.GetComponent<RectTransform>();
        slider.handleRect = handle.GetComponent<RectTransform>();
        slider.targetGraphic = handleImg;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = GameAudio.Volume;
        slider.onValueChanged.AddListener(OnVolumeChanged);
    }

    void OnVolumeChanged(float value)
    {
        GameAudio.SetVolume(value);
        RefreshVolumeLabel(GameAudio.Volume);
    }

    void RefreshVolumeLabel(float value)
    {
        if (volumeValueText != null)
            volumeValueText.text = Mathf.RoundToInt(value * 100f) + "%";
    }

    void OpenSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(true);
    }

    void CloseSettings()
    {
        GameAudio.Save();
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    public void BindTutorialPanel(GameObject go)
    {
        oldStartPanel = go;
        if (oldStartPanel != null)
            oldStartPanel.SetActive(false);
    }

    public void StartGameSkipTutorial()
    {
        bool fromPanel = tutorialPanel != null && tutorialPanel.activeSelf;
        Debug.Log("[RUN] tutorial " + (fromPanel ? "skip_from_panel" : "skip_from_cover"));
        GameAudio.Save();
        HideCover();
        HideTutorial();

        PauseHub.Acquire("gunselect");
        GunSelectUI.EnsureExists();
        GunSelectUI.instance?.ShowFirst();
    }

    public void EnterTutorial()
    {
        Debug.Log("[RUN] tutorial open");
        GameAudio.Save();
        HideOldStart();
        PauseHub.Acquire("tutorial");
        if (tutorialPanel != null)
        {
            // 【R18】之前"设置/退出游戏"透在说明面板底下，光靠遮罩和 z 序压不干净 ——
            //   直接把封面主菜单这一批兄弟节点收起来，关面板时再还原。
            var hidden = new System.Collections.Generic.List<GameObject>();
            // ① panel 的兄弟（封面上还有一层同名容器，主菜单按钮挂在那一层）
            var pn = panel.transform.parent;
            if (pn != null)
            {
                for (int i = 0; i < pn.childCount; i++)
                {
                    var c = pn.GetChild(i).gameObject;
                    if (c == panel || !c.activeSelf) continue;
                    c.SetActive(false);
                    hidden.Add(c);
                }
            }
            // ② panel 自己的孩子，除说明面板外全收
            for (int i = 0; i < panel.transform.childCount; i++)
            {
                var c = panel.transform.GetChild(i).gameObject;
                if (c == tutorialPanel || !c.activeSelf) continue;
                c.SetActive(false);
                hidden.Add(c);
            }
            hiddenForTutorial = hidden.ToArray();

            tutorialPanel.transform.SetAsLastSibling();
            tutorialPanel.SetActive(true);
        }
    }

    void CloseTutorial()
    {
        if (tutorialPanel != null)
            tutorialPanel.SetActive(false);
        RestoreHiddenForTutorial();
        PauseHub.Release("tutorial");
        PauseHub.Acquire("cover");
    }

    void HideCover()
    {
        isOpen = false;
        if (panel != null)
            panel.SetActive(false);
        PauseHub.Release("cover");
    }

    void HideTutorial()
    {
        if (tutorialPanel != null)
            tutorialPanel.SetActive(false);
        HideOldStart();
        // 【P4-5d · 2026-11-01 真凶】EnterTutorial 把主画布下**所有**兄弟都关了
        //   （含 IntermissionCanvas / Hud / GunSelectUI 根），但以前只有 CloseTutorial 还原。
        //   走「跳过教程直接开局」这条路 → 那批对象**永远回不来** ⇒ 第一次关间休整
        //   日志说"打开了"、屏幕却空、鼠标点不动、Esc 也不出暂停菜单（关不了游戏）。
        RestoreHiddenForTutorial();
    }

    /// <summary>把 EnterTutorial 收起来的那批主画布子节点放回来（幂等）。</summary>
    void RestoreHiddenForTutorial()
    {
        if (hiddenForTutorial == null)
            return;
        int n = 0;
        for (int i = 0; i < hiddenForTutorial.Length; i++)
        {
            if (hiddenForTutorial[i] == null)
                continue;
            hiddenForTutorial[i].SetActive(true);
            n++;
        }
        hiddenForTutorial = null;
        Debug.Log("[CoverUI] 教程期间隐藏的 " + n + " 个主画布子节点已还原");
    }

    void HideOldStart()
    {
        if (oldStartPanel == null)
            oldStartPanel = GameObject.Find("start");
        if (oldStartPanel != null)
            oldStartPanel.SetActive(false);
    }

    /// <summary>兼容旧调用：锚点 (0.5, 0)（距**底部**固定像素）。</summary>
    Button CreateMenuButton(Transform parent, string label, Vector2 anchored, Color color, UnityEngine.Events.UnityAction onClick)
    {
        return CreateMenuButton(parent, label, anchored, color, onClick, new Vector2(0.5f, 0f));
    }

    /// <summary>【P2-C2e】可指定锚点 —— 封面主菜单用 (0.5,0.5)，不再用"距底部固定像素"。</summary>
    Button CreateMenuButton(Transform parent, string label, Vector2 anchored, Color color,
        UnityEngine.Events.UnityAction onClick, Vector2 anchor)
    {
        return CreateMenuButton(parent, label, anchored, color, onClick, anchor, 68f);
    }

    Button CreateMenuButton(Transform parent, string label, Vector2 anchored, Color color,
        UnityEngine.Events.UnityAction onClick, Vector2 anchor, float h)
    {
        return CreateMenuButton(parent, label, anchored, color, onClick, anchor, h, 360f);
    }

    Button CreateMenuButton(Transform parent, string label, Vector2 anchored, Color color,
        UnityEngine.Events.UnityAction onClick, Vector2 anchor, float h, float w)
    {
        var go = CreateUI(label, parent, anchor, anchor,
            anchored, new Vector2(w, h));
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;

        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.95f, 0.72f, 0.28f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.9f, 0.85f, 1f);
        colors.pressedColor = new Color(0.7f, 0.68f, 0.64f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);   // 【P2.5-80】UI 点击音

        var text = CreateLabel(go.transform, "Text", label, 30, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        return btn;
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

    static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    /// <summary>顶部对齐：y = 上边缘，元素从该点往下长（居中 pivot 会让文字往上溢出，别再用错）。</summary>
    void SetRectTop(RectTransform rt, float x, float yTop, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(x, yTop);
        rt.sizeDelta = new Vector2(w, h);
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
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.supportRichText = true;   // 【R13】操作说明用 <color> 给各项上色，必须开
        return text;
    }

    void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            isOpen = false;
        }
    }
}
