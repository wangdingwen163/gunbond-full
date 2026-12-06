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

    /// <summary>【v0.2fl】给全局提示带用：现在是不是「操作说明」页（它不在 PadFocus 表里）。</summary>
    public static bool TutorialOpen
    {
        get { return instance != null && instance.tutorialPanel != null && instance.tutorialPanel.activeInHierarchy; }
    }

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

    // 【v0.2fc】封面手柄导航：4 个主按钮之间的焦点环。
    //   背景：v0.2fb 只做了「A = 直接开始游戏」，鼎文按 RB 自然毫无反应 ——
    //   封面上根本没有「选择」这个概念。现在补成真正的焦点环。
    readonly System.Collections.Generic.List<Button> padMenuBtns =
        new System.Collections.Generic.List<Button>();
    readonly System.Collections.Generic.List<Color> padMenuBaseColors =
        new System.Collections.Generic.List<Color>();
    int padMenuSel = -1;

    // 【S3 · 语言 A】封面语言芯片：语言入口原来只在暂停面板里，
    //   英文玩家第一次启动看到全中文封面，得先进游戏按 Esc 才找得到 —— 等于没有入口。
    Button langZhChip, langEnChip;
    Text langZhChipText, langEnChipText;

    void RegisterPadMenu(Button b, Color c)
    {
        if (b == null) return;
        padMenuBtns.Add(b);
        padMenuBaseColors.Add(c);
    }

    /// <summary>焦点环高亮：放大 1.07 + 往白提亮 45%（按钮底色偏暗，提亮后一眼能看出选的是哪个）。</summary>
    void ApplyPadMenuHighlight()
    {
        for (int i = 0; i < padMenuBtns.Count; i++)
        {
            Button b = padMenuBtns[i];
            if (b == null) continue;
            bool on = (i == padMenuSel);
            b.transform.localScale = on ? new Vector3(1.07f, 1.07f, 1f) : Vector3.one;
            var img = b.GetComponent<Image>();
            if (img != null && i < padMenuBaseColors.Count)
                img.color = on
                    ? Color.Lerp(padMenuBaseColors[i], Color.white, 0.45f)
                    : padMenuBaseColors[i];
        }
    }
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

        // 【2026-11-14 · 甲案】封面出现的这一刻就要有菜单曲（不依赖 BgmDirector 的 Update 时序）
        BgmDirector.Ensure();
        BgmDirector.PlayMenuNow();

        bool skip = skipToGunSelect;
        skipToGunSelect = false;
        hideTutorial = skip;
        isOpen = !skip;
        // 【v0.2gh 修复】"再战一局"跳过封面时绝不能占 cover：
        //   旧代码无条件 Acquire → 选枪面板关掉后 cover 还捏着 → timeScale 永远 0
        //   → 看门狗 3 秒后把封面放回来（实机日志：
        //       [PAUSE] -gunselect → 1 个持有者 ｜ cover
        //       [CoverUI] 看门狗：时间已冻结但屏幕上没有任何可选 UI → 把封面放回来）
        if (!skip)
        {
            PauseHub.Acquire("cover");
        }
        else
        {
            PauseHub.Release("cover");   // 幂等：万一上一轮漏放
            Debug.Log("[PAUSE] 跳过封面（再战直进选枪）→ 不占用 cover");
        }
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

        // 【v0.2fh】操作说明页：A = 开始游戏，B = 返回封面（这页原来只能鼠标点）
        if (tutorialPanel != null && tutorialPanel.activeSelf)
        {
            if (InputHub.PadDown(InputHub.PadA))
            {
                StartGameSkipTutorial();
                return;
            }
            if (InputHub.PadDown(InputHub.PadB))
            {
                CloseTutorial();
                return;
            }
            return;
        }

        // 【v0.2fc】封面手柄焦点环：LB/RB 切按钮 + A 确认（v0.2fb 只有「A 直接开始」，按 RB 必然没反应）
        bool padCanDrive = isOpen && panel != null && panel.activeSelf
            && PadFocus.Can("cover");

        if (padCanDrive && padMenuBtns.Count > 0)
        {
            int n = padMenuBtns.Count;
            bool moved = false;
            if (InputHub.PadDown(InputHub.PadLB))
            {
                padMenuSel = (padMenuSel < 0) ? n - 1 : (padMenuSel + n - 1) % n;
                moved = true;
            }
            if (InputHub.PadDown(InputHub.PadRB))
            {
                padMenuSel = (padMenuSel < 0) ? 0 : (padMenuSel + 1) % n;
                moved = true;
            }
            if (moved)
            {
                ApplyPadMenuHighlight();
                UiSfx.Click();
            }
            else if (padMenuSel < 0 && InputHub.UsingGamepad)
            {
                // 手柄玩家一进封面就先给焦点，不用先按 RB
                padMenuSel = 0;
                ApplyPadMenuHighlight();
            }

            if (padMenuSel >= 0 && InputHub.PadDown(InputHub.PadA))
            {
                Button b = padMenuBtns[padMenuSel];
                if (b != null && b.interactable)
                {
                    b.onClick.Invoke();
                }
            }
        }
    }

    void RefreshArmoryBadge()
    {
        if (armoryBtnText == null) return;
        var d = SaveSystem.Data;
        int e = d != null ? d.echo : 0;
        if (e == lastEchoShown) return;
        lastEchoShown = e;
        armoryBtnText.text = L.T("军械库") + "  ·  " + e;   // 【S2-b】中文 key → 英文 Armory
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

    /// <summary>屏幕上是否已有别的可选 UI（选枪 / 暂停 / 强化三选一 / 结算）。</summary>
    static bool OtherChoiceUiUp()
    {
        if (GunSelectUI.IsShowing) return true;   // 含合成面板
        if (PauseMenu.isOpen) return true;        // 含叠在暂停上的融合图鉴
        if (BuffRuntime.uiOpen) return true;      // 强化三选一
        // 【2026-11-15 修 · 漏项】结算屏没列进来 → 阵亡后 Time.timeScale 冻结、封面被隐藏，
        //   看门狗判定「屏幕上没有任何可选 UI」，3 秒后把封面强行放回来（日志：
        //   [CoverUI] 看门狗：时间已冻结但屏幕上没有任何可选 UI → 把封面放回来（防卡死）），
        //   叠在结算页上。鼎文实测：结算页 Y 进图鉴 → B → 直接回到开始游戏界面。
        //   同类还有军械库：它从结算页弹出，结算页开着就等于它在。
        if (ResultScreenUI.isOpen) return true;   // 结算屏（军械库/图鉴是它的子面板）
        if (CreditsUI.IsOpen) return true;        // 【gh23】致谢页：别让看门狗把封面叠回来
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
        // 【2026-11-14 · 甲案】结算/暂停回封面也要立刻回到菜单曲（以前要等 Update 状态机切轨）
        BgmDirector.Ensure();
        BgmDirector.PlayMenuNow();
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
        // 【v0.2gh】同 Awake：skip 路径 isOpen=false，这里再 Acquire 就会把 cover 又捏回来
        if (isOpen)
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
        if (!Dbg.On) return;   // Release 包里不打布局诊断（GB_VERBOSE=1 可开）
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

        // 【P4-13】标题改亮金 + 从左往右扫过的高光（UIGoldSweep 逐顶点着色，不增加 Draw Call）
        var title = CreateLabel(panel.transform, "Title", "GUNBOND", 96, FontStyle.Bold,
            UITheme.Gold, TextAnchor.MiddleCenter);
        title.gameObject.AddComponent<UIGoldSweep>();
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
        // 【v0.2fc】顺序 = 手柄焦点环顺序（开始 → 图鉴 → 军械库 → 退出）
        Color cStart = new Color(0.72f, 0.28f, 0.08f, 0.95f);
        Color cCodex = new Color(0.26f, 0.34f, 0.40f, 0.95f);
        Color cArmory = new Color(0.72f, 0.55f, 0.16f, 0.95f);
        Color cQuit = new Color(0.34f, 0.16f, 0.16f, 0.95f);

        Button padStart = CreateMenuButton(panel.transform, "开始游戏", new Vector2(0f, -132f),
            cStart, StartPressed, center, 60f);
        Button padCodex = CreateMenuButton(panel.transform, "图鉴", new Vector2(0f, -204f),
            cCodex, OpenCodex, center, 60f);
        Button armoryBtn = CreateMenuButton(panel.transform, "军械库", new Vector2(0f, -276f),
            cArmory, OpenArmory, center, 60f);
        armoryBtnText = armoryBtn.GetComponentInChildren<Text>();
        LTexts.Exclude(armoryBtnText);   // 【S2-b】"军械库 · 123" 带数值，自己按语言重拼
        Button padQuit = CreateMenuButton(panel.transform, "退出游戏", new Vector2(0f, -348f),
            cQuit, QuitGame, center, 60f);

        padMenuBtns.Clear();
        padMenuBaseColors.Clear();
        padMenuSel = -1;
        RegisterPadMenu(padStart, cStart);
        RegisterPadMenu(padCodex, cCodex);
        RegisterPadMenu(armoryBtn, cArmory);
        RegisterPadMenu(padQuit, cQuit);

        // 【A 包·2】教程入口挪到右下角小按钮：一次性需求不该占主按钮位，
        //   但回头复习的人得有一条路（第一次点「开始游戏」仍会自动给教程）。
        // 【v0.2fk · 鼎文实测】手柄进不去操作说明 —— 这个按钮原来**没有注册进焦点环**，
        //   圆环只在 4 个主按钮里转。现在注册成第 5 项（LB/RB 能转到它、A 能进）。
        Color cHelp = new Color(0.20f, 0.20f, 0.23f, 0.85f);
        Button padHelp = CreateMenuButton(panel.transform, "操作说明", new Vector2(-120f, 40f),
            cHelp, EnterTutorial, new Vector2(1f, 0f), 44f, 170f);
        RegisterPadMenu(padHelp, cHelp);

        // 【2026-11-14 · A1/G4】致谢页入口：排在「操作说明」左侧。LuckiestGuy 是 Apache 2.0，**必须暂名**。
        Color cCredits = new Color(0.20f, 0.20f, 0.23f, 0.85f);
        Button padCredits = CreateMenuButton(panel.transform, "致谢", new Vector2(-300f, 40f),
            cCredits, CreditsUI.OpenCredits, new Vector2(1f, 0f), 44f, 170f);
        RegisterPadMenu(padCredits, cCredits);

        // 【P4-13 · 鼎文】五个框统一：小圆弧角 8px + 整体收一圈 + 冷蓝灰底 + 金细边。
        //   角色：开始=Primary（金）/ 图鉴·军械库=Secondary / 操作说明=Quiet / 退出=Danger（左侧暗红记号）
        for (int mi = 0; mi < padMenuBtns.Count; mi++)
        {
            Button mb = padMenuBtns[mi];
            if (mb == null) continue;

            var mrt = mb.GetComponent<RectTransform>();
            if (mrt != null)
                mrt.sizeDelta = new Vector2(mrt.sizeDelta.x - 24f, mrt.sizeDelta.y - 10f);

            string lbl = mb.name;
            UITheme.Kind kind = UITheme.Kind.Secondary;
            if (lbl.Contains("开始")) kind = UITheme.Kind.Primary;
            else if (lbl.Contains("操作") || lbl.Contains("致谢")) kind = UITheme.Kind.Quiet;
            else if (lbl.Contains("退出")) kind = UITheme.Kind.Danger;

            var mimg = mb.GetComponent<Image>();
            if (mimg != null)
            {
                mimg.sprite = UITheme.Rounded(64, 64, UITheme.RadiusBtn);
                mimg.type = Image.Type.Sliced;
                Color mbg = kind == UITheme.Kind.Primary
                    ? new Color(UITheme.GoldDeep.r * 0.92f, UITheme.GoldDeep.g * 0.92f, UITheme.GoldDeep.b * 0.92f, 0.98f)
                    : (kind == UITheme.Kind.Secondary ? UITheme.BgButton : UITheme.BgQuiet);
                mimg.color = mbg;
                if (mi < padMenuBaseColors.Count) padMenuBaseColors[mi] = mbg;

                var mol = mb.GetComponent<Outline>();
                if (mol == null) mol = mb.gameObject.AddComponent<Outline>();
                mol.effectColor = kind == UITheme.Kind.Primary
                    ? new Color(1f, 0.90f, 0.60f, 0.85f)
                    : UITheme.Edge;
                mol.effectDistance = new Vector2(UITheme.EdgeWidth, -UITheme.EdgeWidth);

                UITheme.TopHighline(mb.transform, kind == UITheme.Kind.Primary ? 0.22f : 0.10f);
                if (kind == UITheme.Kind.Danger) UISelBar.Attach(mb.gameObject, UITheme.DangerTick);
            }

            var mtx = mb.GetComponentInChildren<Text>();
            if (mtx != null)
            {
                mtx.color = kind == UITheme.Kind.Primary ? UITheme.TextOnGold
                          : (kind == UITheme.Kind.Secondary ? UITheme.TextPrimary : UITheme.TextSecondary);
                mtx.fontSize = kind == UITheme.Kind.Quiet ? 22 : UITheme.FontH1;
            }
        }

        // 【S3 · 语言 A】右上角两颗芯片（样式循环之后建，免得被主按钮那套放大/提亮规则改样）
        BuildLangChips(panel.transform);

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

        // 【S2-b · 2026-11-25】封面整棵树（含设置 / 操作说明）自动登记中英文案：
        //   以后新加界面只要 Build 末尾加这一行，不用逐处调 L.T。
        LTexts.ApplyAll(panel.transform);
        LTexts.ReportOverflow(panel.transform, "Cover");   // 【S2-b3】定宽文案体检
        L.OnChanged -= OnLangChanged;
        L.OnChanged += OnLangChanged;
    }

    /// <summary>【S2-b】语言切换：动态文案（带数值的那几条）需要自己重拼。</summary>
    void OnLangChanged()
    {
        lastEchoShown = int.MinValue;   // 强制重算"军械库 · N"
        RefreshArmoryBadge();
        RefreshLangChips();             // 【S3·语言 A】
    }

    // ==================== 【S3 · 语言 A+B】封面语言芯片 ====================

    void BuildLangChips(Transform parent)
    {
        // 位置：右上角。中文 96 宽、English 112 宽（18px 下 "English" ≈ 62px，留足内边距）
        langZhChip = CreateLangChip(parent, "中文", new Vector2(-220f, -42f), 96f, L.Lang.ZH);
        langEnChip = CreateLangChip(parent, "English", new Vector2(-100f, -42f), 112f, L.Lang.EN);
        RefreshLangChips();

        Debug.Log("[L] 封面语言芯片 中文(" + ChipRect(langZhChip) + ") English(" + ChipRect(langEnChip) + ") 屏 "
            + Screen.width + "x" + Screen.height);
    }

    Button CreateLangChip(Transform parent, string label, Vector2 anchored, float width, L.Lang target)
    {
        var go = CreateUI("Lang_" + target, parent, new Vector2(1f, 1f), new Vector2(1f, 1f),
            anchored, new Vector2(width, 34f));
        var img = go.AddComponent<Image>();
        img.sprite = UITheme.Rounded(64, 64, UITheme.RadiusBtn);
        img.type = Image.Type.Sliced;
        img.color = new Color(0.20f, 0.20f, 0.23f, 0.85f);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => SwitchLang(target));

        var txt = CreateLabel(go.transform, "T", label, 18, FontStyle.Normal,
            UITheme.TextSecondary, TextAnchor.MiddleCenter);
        Stretch(txt.rectTransform, 0f, 0f, 0f, 0f);
        // 「中文」这两个字本身就是中文，不能被自动翻译表改写成 "Chinese"
        LTexts.Exclude(txt);
        if (target == L.Lang.ZH) langZhChipText = txt; else langEnChipText = txt;

        // 放进手柄焦点环（排在最后，LB/RB 能转到）；鼠标直接点也行
        RegisterPadMenu(btn, new Color(0.20f, 0.20f, 0.23f, 0.85f));
        return btn;
    }

    /// <summary>【S3·语言 A 取证】外部（截图探针）触发一次切换，等价于点一下另一颗芯片。</summary>
    public void DebugToggleLanguage()
    {
        SwitchLang(L.Current == L.Lang.EN ? L.Lang.ZH : L.Lang.EN);
    }

    void SwitchLang(L.Lang target)
    {
        if (L.Current != target) L.SetLang(target);   // 广播 → LTexts.Refresh（整封面重刷）+ OnLangChanged
        else RefreshLangChips();
    }

    static string ChipRect(Button b)
    {
        if (b == null) return "null";
        var rt = b.GetComponent<RectTransform>();
        if (rt == null) return "nort";
        // 角落换算：x 从右沿往左、y 从上沿往下（负数 = 在屏外）
        float rightGap = -rt.anchoredPosition.x - rt.sizeDelta.x * 0.5f;
        float topGap = -rt.anchoredPosition.y - rt.sizeDelta.y * 0.5f;
        return rt.sizeDelta.x.ToString("0") + "x" + rt.sizeDelta.y.ToString("0")
             + " 右距 " + rightGap.ToString("0") + " 上距 " + topGap.ToString("0");
    }

    void RefreshLangChips()
    {
        StyleLangChip(langZhChip, langZhChipText, L.Current == L.Lang.ZH);
        StyleLangChip(langEnChip, langEnChipText, L.Current == L.Lang.EN);
    }

    void StyleLangChip(Button b, Text t, bool on)
    {
        if (b == null) return;
        var img = b.GetComponent<Image>();
        if (img != null)
            img.color = on ? new Color(0.42f, 0.31f, 0.12f, 0.95f) : new Color(0.20f, 0.20f, 0.23f, 0.85f);
        if (t != null) t.color = on ? UITheme.Gold : UITheme.TextSecondary;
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

        var head = CreateLabel(card.transform, "ArmoryTitle", L.T("军械库"), 34, FontStyle.Bold,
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

    // 【P4-13 · A3 定稿 3】左「键盘/手柄」双列键位对照 + 右「四条要点」
    //   版式规则：卡片宽度 = 内容宽 + 内边距×2，内边距 = 190 × 0.7 = 133（比首版收 30%）
    //   右侧文字左端始终距中缝竖线 10px（A2）
    void BuildTutorial(Transform parent)
    {
        tutorialPanel = CreateUI("TutorialPanel", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var dim = tutorialPanel.AddComponent<Image>();
        dim.sprite = whiteSprite;
        dim.color = new Color(0.05f, 0.05f, 0.06f, 0.985f);
        dim.raycastTarget = true;

        var card = CreateUI("TutorialCard", tutorialPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(850f, 540f));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = UITheme.Rounded(64, 64, UITheme.RadiusL);
        cardImg.type = Image.Type.Sliced;
        cardImg.color = new Color(0.098f, 0.110f, 0.129f, 0.985f);
        var ol = card.AddComponent<Outline>();
        ol.effectColor = UITheme.Edge;
        ol.effectDistance = new Vector2(UITheme.EdgeWidth, -UITheme.EdgeWidth);

        TutText(card.transform, "TTitle", "操作说明", 34, UITheme.TextPrimary,
            new Vector2(0f, -42f), 700f, TextAnchor.MiddleCenter, FontStyle.Bold);
        TutRule(card.transform, "TitleBar", -72f, 200f, new Color(0.980f, 0.800f, 0.420f, 0.70f));
        TutText(card.transform, "Goal", "打穿 5 关，击杀首领；血归零即失败", 18, UITheme.Gold,
            new Vector2(0f, -104f), 760f, TextAnchor.MiddleCenter, FontStyle.Bold);
        TutRule(card.transform, "HeadRule", -128f, 720f, new Color(1f, 1f, 1f, 0.08f));

        // ---- 右侧四行（先建，量最长行宽）----
        // 【S2-b3 · 关键】这里用 tips 的**实际宽度**反推整张卡片的版式（maxW → contentW → cardW），
        //   而旧写法是中文进来、英文靠 ApplyAll 事后换 —— 量到的是中文宽（约 247），
        //   英文（最长 407）上去后整块卡就被撑破。所以**建前先翻**。
        // 【2026-11-28 · gh22】原文与"量宽用文本"分开：
        //   LTexts.ApplyAll 只登记**含中文**的 Text。以前这里直接写 L.T(...)，英文模式下
        //   拿到的是纯英文 → 没被登记 → 之后切回中文时这 4 行永远停在英文（鼎文试玩截图）。
        //   现在：先用 L.T 得到"当前语言"文本去量宽（英文最长，量宽仍然准），
        //   量完立刻把**中文原文**放回 Text，交给 ApplyAll 登记 + 按当前语言翻。
        string[] tipsZh = {
            "料是子弹：每次开枪都扣料，打怪回料",
            "开局 50 料，每波开局自动补",
            "合成第二把枪要 50 料（E 键）",   // 【B5 · 2026-11-27】EconomyTuning.FusionCost=50（重档）
            "每关结束三选一：强化 / 补给 / 修补",
        };
        var tips = new string[tipsZh.Length];
        for (int i = 0; i < tipsZh.Length; i++) tips[i] = L.T(tipsZh[i]);
        var tipTexts = new Text[tips.Length];
        for (int i = 0; i < tips.Length; i++)
            tipTexts[i] = TutText(card.transform, "Tip" + i, tips[i], 16, UITheme.TextSecondary,
                new Vector2(0f, -198f - i * 52f), 320f, TextAnchor.MiddleLeft, FontStyle.Normal);

        // 【2026-11-14】第一条「料是子弹」是唯一必须先懂的规则 → 用金色，别和其它三条同灰
        if (tipTexts[0] != null) tipTexts[0].color = UITheme.Gold;

        float maxW = 0f;
        for (int i = 0; i < tipTexts.Length; i++)
            if (tipTexts[i] != null && tipTexts[i].preferredWidth > maxW) maxW = tipTexts[i].preferredWidth;
        if (maxW <= 1f) maxW = 247f;                    // 字体未就绪兜底（上版实测 247）

        // 【gh22】量完宽就把原文放回去 —— 下一步 LTexts.ApplyAll 才能登记这 4 行并按当前语言翻。
        for (int i = 0; i < tipTexts.Length; i++)
            if (tipTexts[i] != null) tipTexts[i].text = tipsZh[i];

        // ---- 版式计算（左侧内容宽 + 右侧文字宽 = 内容宽）----
        const float actW = 110f;        // 动作列框宽
        const float capW = 92f;         // 键帽框宽
        const float actToKb = 89f;      // 动作框左端 → 键盘框左端
        const float kbToPad = 38f;      // 键盘框右端 → 手柄框右端间隙
        const float padToSep = 16f;     // 手柄框右端 → 中缝竖线
        const float sepToText = 10f;    // 中缝竖线 → 文字左端（A2）
        const float padIn = 133f;       // 左右内边距（190 × 0.7）

        float kbLeft = actToKb;
        float padLeft = kbLeft + capW + kbToPad;
        float padRight = padLeft + capW;
        float sepX = padRight + padToSep;
        float textLeft = sepX + sepToText;
        float contentW = textLeft + maxW;
        float cardW = contentW + padIn * 2f;
        float mid = contentW * 0.5f;                    // 内容中心（=卡片中心）

        var cardRect = card.GetComponent<RectTransform>();
        cardRect.sizeDelta = new Vector2(cardW, 540f);

        // ---- 左：键盘 / 手柄 双列对照 ----
        TutText(card.transform, "KbH", "键盘", 15, UITheme.TextMuted,
            new Vector2(kbLeft + capW * 0.5f - mid, -154f), 120f, TextAnchor.MiddleCenter, FontStyle.Bold);
        TutText(card.transform, "PadH", "手柄", 15, UITheme.TextMuted,
            new Vector2(padLeft + capW * 0.5f - mid, -154f), 120f, TextAnchor.MiddleCenter, FontStyle.Bold);

        string[] act = { "移动", "瞄准", "射击", "合成", "暂停" };
        string[] kb = { "WASD", "鼠标", "左键", "E", "Esc" };
        string[] pad = { "左摇杆", "右摇杆", "RT", "Y", "Start" };
        for (int i = 0; i < 5; i++)
        {
            float y = -198f - i * 46f;
            TutText(card.transform, "Act" + i, act[i], 17, UITheme.TextPrimary,
                new Vector2(actW * 0.5f - mid, y), actW, TextAnchor.MiddleLeft, FontStyle.Normal);
            TutCap(card.transform, "KbCap" + i, kb[i], new Vector2(kbLeft + capW * 0.5f - mid, y), capW);
            TutCap(card.transform, "PadCap" + i, pad[i], new Vector2(padLeft + capW * 0.5f - mid, y), capW);
        }

        // ---- 中缝竖发丝线 ----
        var sep = CreateUI("MidSep", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(sepX - mid, -270f), new Vector2(1f, 250f));
        var sepImg = sep.AddComponent<Image>();
        sepImg.sprite = whiteSprite;
        sepImg.color = new Color(1f, 1f, 1f, 0.07f);
        sepImg.raycastTarget = false;

        // ---- 右侧四行落位 ----
        float blockW = maxW + 10f;
        float tipCx = textLeft + blockW * 0.5f - mid;
        for (int i = 0; i < tipTexts.Length; i++)
        {
            if (tipTexts[i] == null) continue;
            var rt = tipTexts[i].rectTransform;
            rt.anchoredPosition = new Vector2(tipCx, rt.anchoredPosition.y);
            rt.sizeDelta = new Vector2(blockW, rt.sizeDelta.y);
        }

        // ---- 底部按钮（240 宽，中心 ±160 → 间隙 80）----
        CreateMenuButton(card.transform, "开始游戏", new Vector2(-160f, 54f),
            new Color(0.72f, 0.28f, 0.08f, 0.95f), StartGameSkipTutorial,
            new Vector2(0.5f, 0f), 64f, 240f);
        CreateMenuButton(card.transform, "返回封面", new Vector2(160f, 54f),
            new Color(0.28f, 0.28f, 0.3f, 0.95f), CloseTutorial,
            new Vector2(0.5f, 0f), 64f, 240f);

        string geo = "内容宽 " + contentW.ToString("0") + " | 卡宽 " + cardW.ToString("0")
            + " | 内边距 " + padIn.ToString("0")
            + " | 动作左 " + (actW * 0f - mid).ToString("0")
            + " | 键盘框 " + (kbLeft - mid).ToString("0") + "~" + (kbLeft + capW - mid).ToString("0")
            + " | 手柄框 " + (padLeft - mid).ToString("0") + "~" + (padRight - mid).ToString("0")
            + " | 竖线 " + (sepX - mid).ToString("0")
            + " | 文字 " + (textLeft - mid).ToString("0") + "~" + (textLeft + maxW - mid).ToString("0")
            + " | 最长行 " + maxW.ToString("0");
        Dbg.Log("[TUTGEO] " + geo);

        tutorialPanel.SetActive(false);
    }

    Text TutText(Transform p, string name, string txt, int sz, Color c, Vector2 pos, float w,
        TextAnchor a, FontStyle fs)
    {
        var t = CreateLabel(p, name, txt, sz, fs, c, a);
        SetRect(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(w, 30f));
        return t;
    }

    void TutCap(Transform p, string name, string key, Vector2 pos, float w)
    {
        var cap = CreateUI(name, p, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(w, 30f));
        var img = cap.AddComponent<Image>();
        img.sprite = UITheme.Rounded(24, 24, 6f);
        img.type = Image.Type.Sliced;
        img.color = new Color(1f, 1f, 1f, 0.10f);
        img.raycastTarget = false;
        var k = CreateLabel(cap.transform, "K", key, 15, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleCenter);
        SetRect(k.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    void TutRule(Transform p, string name, float y, float w, Color c)
    {
        var ln = CreateUI(name, p, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, y), new Vector2(w, 1f));
        var li = ln.AddComponent<Image>();
        li.sprite = whiteSprite;
        li.color = c;
        li.raycastTarget = false;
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

        // 【S3·#2 · 2026-11-27】开局先把镜头贴到位，别让首帧从封面的机位滑过来（点「开始」的抖动）
        var cf = UnityEngine.Object.FindObjectOfType<CameraFollow>();
        if (cf != null) cf.SnapToTarget();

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
        // 【S3·B18】原来只有 CloseTutorial() 会 Release("tutorial")，而「教程 → 开始游戏」
        //   走的是 HideTutorial()（StartGameSkipTutorial → HideTutorial）⇒ tutorial 这个持有者
        //   永远留在集合里，选完枪 gunselect 一放 ⇒ timeScale 永久 0。
        //   症状被 CoverUI 看门狗掩盖成「游戏自己跳回封面」。Release 是幂等的，多调无害。
        PauseHub.Release("tutorial");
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
        var btn = go.AddComponent<Button>();
        // 【P4-13】唯一工厂：只认 label，不认面板 —— 封面与操作说明页的「开始游戏」从此同款
        UIButtons.Style(btn, img, label);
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
        // 【S3·B18】兜底
        PauseHub.Release("cover");
        PauseHub.Release("tutorial");
        L.OnChanged -= OnLangChanged;
        if (instance == this)
        {
            instance = null;
            isOpen = false;
        }
    }
}
