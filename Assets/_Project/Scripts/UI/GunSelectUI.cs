using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class GunSelectUI : MonoBehaviour
{
    public static GunSelectUI instance;

    /// <summary>【v0.2fb】选枪/融合面板此刻是否可见（封面用它避免 A 键双触发）。</summary>
    public bool AnyPanelVisible { get { return root != null && root.activeSelf; } }

    /// <summary>【v0.2fl】给全局提示带用：合成页是否在前台（决定要不要提示 B 暂不合成）。</summary>
    public static bool FusionOpen
    {
        get { return instance != null && instance.fusionPanel != null && instance.fusionPanel.activeInHierarchy; }
    }

    public static bool IsShowing
    {
        get
        {
            return instance != null && instance.root != null && instance.root.activeSelf;
        }
    }

    GameObject root;
    GameObject firstPanel;
    GameObject fusionPanel;
    Transform fusionRow;
    Text fCodex;   // 【P2-C3】合成面板上的图鉴进度
    Font uiFont;
    Sprite whiteSprite;
    bool built;

    /// <summary>【P2-C2b 修复】"欠一次 ShowFirst"标记。
    ///   重开一局时 CoverUI 跳过封面，由 UpgradeManager.Start() **同帧**调 ShowFirst()；
    ///   但那一刻 Database（要等 GunManager.Awake）还没就绪 → TryBuild 主动推迟
    ///   → ShowFirst 早退 → 之后没人再调 → 封面已隐藏 + timeScale=0 + 屏幕上没有任何可点的东西。
    ///   （顶文实测："找不到点开始的地方"）
    ///   所以请求必须**粘住**，等面板真的建好了在 Update 里补上。</summary>
    bool wantFirst;

    /// <summary>【P2-C1 修复】布局用「设计宽度」，与 CanvasScaler 参考分辨率同口径。</summary>
    const float DesignWidth = 1600f;
    float rowUsableWidth = 1520f;

    /// <summary>【P2-C1 修复 v2】整体缩放：画布比设计窄就等比缩小整块面板。
    ///   【P2-C2e】现在恒为 1 —— 不再拿不可信的 rect 实测值去驱动布局（详见 Build 里的注释）。</summary>
    float rowScale = 1f;

    // ---- 给调试面板读的诊断值（P2-C4）----
    public static float DebugCanvasWidth;
    public static float DebugRowScale;
    public static string DebugLayoutFirst = "(未构建)";
    public static string DebugLayoutFusion = "(未构建)";

    /// <summary>【P2-B · M4】武器总表（唯一数据源）。
    ///   【P2-C2b】改用 GunManager.DatabaseAny —— 不再依赖 GunManager.instance 已就绪，
    ///   否则重开一局时开局面板建不出来（“找不到点开始的地方”）。</summary>
    static WeaponDatabase Database
    {
        get { return GunManager.DatabaseAny; }
    }
    // ---- 输入护栏（刻意不碰 GraphicRaycaster / CanvasGroup）----
    // 【P2-C1 修复】旧规则有漏洞：按住开火时开面板 → 松手就被当成「点了卡片」。
    //   新规则：只认「面板打开之后新起的一次按压」。
    //   记录每次左键按下的时刻 lastPressAt，要求它晚于 openedAt；
    //   按住开火 → 开面板 → 松手，那次按压早于 openedAt，直接挡掉。
    float openedAt = -999f;
    float lastPressAt = -999f;
    // 【v0.2de】手柄选枪：LB/RB 换选（用 Unity Selectable 自带高亮），A 确认
    int padSel = -1;
    readonly System.Collections.Generic.List<Button> padBtns = new System.Collections.Generic.List<Button>();

    const float ClickDelay = 0.35f;   // 【P2-C5】0.15 → 0.35：开合成面板时也少一点误触（但它是玩家主动按 E 开的，不用等太久）

    void ArmPanel()
    {
        openedAt = Time.unscaledTime;
    }

    // 【v0.2fe】手柄确认通道：PickFirst / PickFusion 原本被 CanClick 的
    //   「lastPressAt > openedAt」（= 面板打开之后按过鼠标）挡死。
    //   纯手柄玩家 lastPressAt 永远是 -999 ⇒ A 键点了等于没点（鼎文实锤：
    //   RB 能抬起卡片、A 不开局，且 [RUN] gun first 一行都没有）。
    //   手柄不存在「按住开火误触卡片」这种场景，只保留一个很短的防误触延迟。
    const float PadArmDelay = 0.25f;
    bool padInvoking;

    bool CanClick()
    {
        if (padInvoking)
            return Time.unscaledTime > openedAt + PadArmDelay;
        return lastPressAt > openedAt && Time.unscaledTime > openedAt + ClickDelay;
    }

    void HandleKeys()
    {
        // 【P2-C1 修复】卡片数从 4 增到 5/6，数字键也扩到 1~6
        int n = -1;
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) n = 0;
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) n = 1;
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) n = 2;
        else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) n = 3;
        else if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) n = 4;
        else if (Input.GetKeyDown(KeyCode.Alpha6) || Input.GetKeyDown(KeyCode.Keypad6)) n = 5;

        // 【v0.2de】手柄换选/确认（与数字键并行，谁先动算谁）
        HandlePad();

        if (n < 0)
            return;

        if (fusionPanel != null && fusionPanel.activeSelf)
        {
            WeaponDatabase db = Database;
            if (db != null)
            {
                string baseId = UpgradeManager.instance != null ? UpgradeManager.instance.CurrentGunId : null;
                var options = db.OptionsFor(baseId);
                if (n < options.Count)
                    PickFusionDirect(options[n].id);
            }
        }
        else if (firstPanel != null && firstPanel.activeSelf)
        {
            PickFirstDirect(n);
        }
    }

    /// <summary>【v0.2de】手柄选卡：LB/RB 循环并把焦点交给 Unity 的高亮，A 直接确认。</summary>
    void HandlePad()
    {
        if (!PadFocus.Can("gunselect"))
            return;
        // 【v0.2fh2】合成页：B = 暂不合成。这页原来只有鼠标能点，手柄进去就出不来。
        if (fusionPanel != null && fusionPanel.activeSelf && InputHub.PadDown(InputHub.PadB))
        {
            UiSfx.Back();
            CancelFusion();
            return;
        }

        int pc = padBtns.Count;
        if (pc == 0) return;

        bool moved = false;
        if (InputHub.PadDown(InputHub.PadLB))
        {
            padSel = (padSel < 0) ? pc - 1 : (padSel + pc - 1) % pc;
            moved = true;
        }
        if (InputHub.PadDown(InputHub.PadRB))
        {
            padSel = (padSel < 0) ? 0 : (padSel + 1) % pc;
            moved = true;
        }
        if (moved)
        {
            Button b = padBtns[padSel];
            if (b != null && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(b.gameObject);
            // 【v0.2fb】手柄选中必须看得见：复用鼠标悬停那套（上浮 7 + 放大 1.04 + 柔光）。
            //   原来只靠 Button 的 highlightedColor=(0.94,0.93,0.90)，白卡面叠白高亮
            //   = 肉眼完全看不出来，玩家以为「按了没反应」。
            hoverCard = padSel;
            ApplyCardHighlight();
            UiSfx.Click();
        }

        if (padSel >= 0 && padSel < pc && InputHub.PadDown(InputHub.PadA))
        {
            Button b = padBtns[padSel];
            if (b != null && b.interactable)
            {
                Debug.Log("[GUN·手柄] A → 第 " + (padSel + 1) + " 张（" + b.gameObject.name + "）");
                padInvoking = true;
                b.onClick.Invoke();
                padInvoking = false;
            }
            else if (b != null)
            {
                Debug.Log("[GUN·手柄] A 被忽略：卡片 interactable=false（" + b.gameObject.name + "）");
            }
        }
    }


    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("GunSelectUI");
        instance = go.AddComponent<GunSelectUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        TryBuild();
    }

    void Update()
    {
        if (!built)
            TryBuild();

        // 【P2-C2b 修复】开局面板"欠一次显示"就补上（详见 wantFirst 注释）
        if (built && wantFirst)
        {
            wantFirst = false;
            ShowFirst();
            return;
        }

        if (root == null || !root.activeSelf)
            return;

        if (Input.GetMouseButtonDown(0))
            lastPressAt = Time.unscaledTime;

        HandleKeys();
    }

    void TryBuild()
    {
        Canvas canvas = UiScaler.Main();
        if (canvas == null)
            return;

        // 【M4 修复】武器数据表可能还没就绪：
        //   MaterialWallet.Awake() 会创建本 UI，而它比同一物体上的 GunManager.Awake() 更早执行
        //   → 此刻 GunManager.instance 还是 null → Database == null。
        // 绝不能在这一刻把 built 置真：否则开局面板一张卡都没有 → 玩家选不了枪 →
        // ShowFirst() 已经把 Time.timeScale 设成 0 → 整个游戏卡死。
        // （2026-10-04 实测踩到：画面彻底不动）
        // 什么都不做，等 Update() 下一帧再试。
        if (Database == null)
            return;

        uiFont = LoadChineseFont();
        whiteSprite = MakeWhiteSprite();
        Build(canvas.transform);
        built = true;
        if (root != null)
            root.SetActive(false);
        L.OnChanged -= OnLangChanged;
        L.OnChanged += OnLangChanged;
    }

    void Build(Transform canvas)
    {
        root = CreateUI("GunSelectRoot", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var nested = root.AddComponent<Canvas>();
        nested.overrideSorting = true;
        nested.sortingOrder = 320;
        root.AddComponent<GraphicRaycaster>();

        var dim = root.AddComponent<Image>();
        dim.sprite = whiteSprite;
        dim.color = new Color(0.05f, 0.05f, 0.06f, 0.82f);
        dim.raycastTarget = true;

        // 【P2-C1 修复 v2】布局一律按「设计宽度 1520」算，再整体缩放到画布实际宽度。
        //   v1 直接拿画布实测宽度当可用宽度 —— 画布尚未完成布局时读到 0 或旧值就会算错。
        //   现在两条保险：① 设计布局保证卡片总宽 ≤1520（16:9 的 1600 里留 40 边距）
        //                ② 整体缩放 rowScale ≤1，画布更窄就等比缩小，永远不会顶出画面。
        // 【P2-C2e】不再读画布宽来算缩放。
        //   实测：RectTransform.rect 在"刚建/刚加载那一帧"根本不可信 ——
        //   同一件事先后读到 1587（对）/ 1170 / 486 / 3174（全假）。
        //   而 CanvasScaler（参考 1600×900）已经把画布宽锁在 ~1600（常见比例下 1440~1800），
        //   设计宽 1520 一定放得下 → 直接用 1.0，不要把假值当依据。
        rowUsableWidth = DesignWidth - 80f;                 // 1520
        rowScale = 1f;

        firstPanel = CreateUI("FirstSelect", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        fusionPanel = CreateUI("FusionSelect", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);


        // 【P2-C1 修复】文案从 UpgradeManager 实时取，不再写死（之前写 50，与 fusionCost 35 混了）
        int fusionTh = 50, fusionCostV = EconomyTuning.FusionCost;
        if (UpgradeManager.instance != null)
        {
            fusionTh = UpgradeManager.instance.fusionThreshold;
            fusionCostV = UpgradeManager.instance.fusionCost;
        }
        // 【v0.2dw】标题改斜切带（方案 A）：从 y=-56 下移到卡片上方 24px
        int unlockedCount = 0;
        var sw0 = Database != null ? Database.starterWeapons : null;
        if (sw0 != null)
            for (int n0 = 0; n0 < sw0.Count; n0++)
            {
                WeaponDefinition d0 = sw0[n0];
                if (d0 != null && MetaUnlock.IsGunUnlocked(d0.id)) unlockedCount++;
            }
        BuildHairTitle(firstPanel.transform, 189f, L.T("选择初始枪械"),
            L.T("已解锁 {0} 把", unlockedCount), L.T("材料 {0} · 合成 {1}", fusionTh, fusionCostV));

        // 【P2-B · M4】开局四选一完全由数据表决定（starterWeapons 的顺序 = 从左到右）
        // 【P2-C1 修复】间距不再写死 410（那是按 4 张调的）；改按数量自适应
        var starters = Database != null ? Database.starterWeapons : null;
        if (starters != null)
        {
            // 【P4-5b】只显示已解锁的枪；id 仍用**原始下标**（PickFirst -> ChooseGun 用的是表下标）
            var shown = new System.Collections.Generic.List<int>();
            for (int i = 0; i < starters.Count; i++)
            {
                WeaponDefinition d0 = starters[i];
                if (d0 == null) continue;
                if (!MetaUnlock.IsGunUnlocked(d0.id)) continue;
                shown.Add(i);
            }
            // 【F】刚解锁的枪排最前（其余保持表内顺序）
            shown.Sort((a, b) =>
            {
                bool na = MetaUnlock.IsGunNew(starters[a].id);
                bool nb = MetaUnlock.IsGunNew(starters[b].id);
                if (na != nb) return na ? -1 : 1;
                return a.CompareTo(b);
            });

            int n = shown.Count;
            float step, cardW;
            ComputeRow(n, 270f, 220f, out step, out cardW);
            DebugLayoutFirst = n + " 张 · 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0");
            float left = -((n - 1) * step) * 0.5f;
            padBtns.Clear();   // 【v0.2de】重建卡阵时重置手柄索引
            cardObjs.Clear();
            cardGlows.Clear();
            cardBaseY.Clear();
            for (int i = 0; i < n; i++)
            {
                int orig = shown[i];
                WeaponDefinition d = starters[orig];
                int idx = orig;
                CreateGunCard(firstPanel.transform, new Vector2(left + step * i, 20f),
                    d, cardW, "", MetaUnlock.IsGunNew(d.id), () => PickFirst(idx));
            }
            Dbg.Log("[GunSelectUI] 开局卡片 " + n + " 张（已解锁；表内共 " + starters.Count + " 把）· 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0"));
        }
        else
        {
            Debug.LogError("[GunSelectUI] 数据表里没有 starterWeapons → 开局会没有可选的枪");
        }


        // 【v0.2dw】合成面板同款斜切带（卡片顶 345 → 带底 321）
        fusionSub = BuildHairTitle(fusionPanel.transform, 227f, L.T("合成第二把枪"),
            L.T("扣 {0} 料 · 只扣一次", fusionCostV),
            L.T("射速 {0}{1}%", (CombatUtil.fusionFireRateMul < 1f ? "-" : "+"),
                 Mathf.Abs(Mathf.RoundToInt((CombatUtil.fusionFireRateMul - 1f) * 100f))));

        // 【P2-C3】图鉴进度（D10）：正在选合成时就能看到“还有多少没见过”
        // 【P4-13】图鉴进度：小号金标签 + 数字提亮（原来是 22px 纯金一整行，抢标题）
        fCodex = CreateLabel(fusionPanel.transform, "FCodex", "", 18, FontStyle.Normal,
            new Color(0.74f, 0.72f, 0.66f), TextAnchor.MiddleCenter);
        fCodex.supportRichText = true;
        SetRect(fCodex.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(1100f, 32f));

        fusionRow = CreateUI("FusionRow", fusionPanel.transform, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f),
            Vector2.zero, new Vector2(1200f, 420f)).transform;

        // 【R6 2026-10-22】第一次自动弹出时必须给出口，否则玩家被锁在面板里
        // 【v0.2fm · 鼎文实测】原来 y=70（占 38~102），和底部全局提示带（30~74）压在一起。
        //   上移到 y=112（占 80~144），与提示带留 6px；顺手把「灰方块」做成次要按钮：
        //   细金边 + 悬停提亮 + 左侧小圆点，和全站按钮语言统一。
        var cancel = CreateUI("FCancel", fusionPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 112f), new Vector2(256f, 50f));   // 【P4-13】缩 20% + 小圆角
        // 【P4-13】真的圆角：换九宫格圆角图（原来只加 Outline，sprite 还是 1×1 白图 → 永远直角）
        var cancelImg = cancel.AddComponent<Image>();
        UITheme.Card(cancelImg, UITheme.RadiusBtn, UITheme.BgQuiet);
        var cancelBtn = cancel.AddComponent<Button>();
        cancelBtn.targetGraphic = cancelImg;
        var ccol = cancelBtn.colors;
        ccol.normalColor = Color.white;
        ccol.highlightedColor = new Color(0.92f, 0.90f, 0.85f, 1f);
        ccol.pressedColor = new Color(0.75f, 0.72f, 0.66f, 1f);
        cancelBtn.colors = ccol;
        cancelBtn.onClick.AddListener(CancelFusion);
        // 【P4-13】删掉上一版遗留的装饰黄点（无任何功能，鼎文问「它有什么用」= 没用）
        // 【S2-b3 · 2026-11-25】英文 "Not now (no scrap spent)" 24px 在 256px 按钮里放不下：
        //   ① 文案缩成 "Not now (free)"；② 仍走 TextFit 现算缩字号（先把译文算进去再量）。
        float cancelW = 256f;
        var cancelRt = cancel.transform as RectTransform;
        if (cancelRt != null && cancelRt.sizeDelta.x > 1f) cancelW = cancelRt.sizeDelta.x;
        var cancelTxt = CreateLabel(cancel.transform, "T", L.T("暂不合成（不扣料）"), 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(cancelTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        cancelTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
        float cancelFit = TextFit.Fit(cancelTxt, cancelW - 24f, 14);
        Dbg.Log("[CANCEL-BTN] 宽 " + cancelFit.ToString("0") + " / 可用 " + (cancelW - 24f).ToString("0")
            + " 字号 " + cancelTxt.fontSize + "｜" + cancelTxt.text);


        // 【P2-C1 修复 v2】整体缩放（标题/卡片一起），保证任何画布宽度下都不出界
        Vector3 rs = Vector3.one * rowScale;
        firstPanel.transform.localScale = rs;
        fusionPanel.transform.localScale = rs;

        DebugRowScale = rowScale;
        Dbg.Log("[GunSelectUI] 卡片按设计宽排版（缩放 " + rowScale.ToString("0.000")
                  + " · 设计宽 " + DesignWidth.ToString("0") + " · 可用 " + rowUsableWidth.ToString("0")
                  + "）· 画布宽下一帧自校正");

        fusionPanel.SetActive(false);

        // 【S2-b · 2026-11-25】静态文案自动登记（"每秒伤害（全中）"、"新"、"暂不合成（不扣料）"…）
        //   带数字的（已解锁 N 把 / 每发实耗 X 料）已在调用处显式 L.T。
        LTexts.ApplyAll(root.transform);
        LTexts.ReportOverflow(root.transform, "GunSelect");   // 【S2-b3】定宽文案体检
    }

    /// <summary>【S2-b】语言切换：本面板的卡片是建面板时一次性生成的，
    ///   逐张回写容易漏，干脆整只销毁 —— 下次 EnsureExists 会用新语言重建（调用方都是 EnsureExists + instance? 形式）。
    ///   面板正开着时不处理（改语言只可能发生在暂停菜单里，这屏不会同时开）。</summary>
    void OnLangChanged()
    {
        if (IsShowing) return;
        // 【S2-c】先注销本面板的条目：否则 LTexts.Refresh 会拿旧中文（含拼初稿）去查表报“缺译”，
        //   那些告警会把真正的缺译洗掉。
        if (root != null) LTexts.Forget(root.transform);
        instance = null;
        if (gameObject != null) Destroy(gameObject);
    }

    void OnDestroy()
    {
        PauseHub.Release("gunselect");   // 【S3·B18】兜底
        L.OnChanged -= OnLangChanged;
        if (instance == this) instance = null;
    }

    public void ShowFirst()
    {
        if (!built)
            TryBuild();

        // 【M4 修复】面板没建起来时绝不锁 timeScale —— 那会把游戏卡死。
        if (!built || root == null)
        {
            // 【P2-C2b】但也不能就这么把请求丢了（那就是"找不到点开始的地方"）。
            //   粘住请求，Update() 会在面板建好后自动补调。
            wantFirst = true;
            Debug.LogWarning("[GunSelectUI] 开局面板尚未就绪（武器数据表未就绪？）→ 已记住请求，等建好自动显示");
            return;
        }

        if (UpgradeManager.instance != null)
        {
            if (UpgradeManager.instance.chooseGunPanel != null)
                UpgradeManager.instance.chooseGunPanel.SetActive(false);
            if (UpgradeManager.instance.secondSelectPanel != null)
                UpgradeManager.instance.secondSelectPanel.SetActive(false);
        }

        root.SetActive(true);
        firstPanel.SetActive(true);
        fusionPanel.SetActive(false);
        PauseHub.Acquire("gunselect");
        ArmPanel();
        Dbg.Log("[GunSelectUI] ShowFirst ✔ 开局面板已显示（时间已冻结）");
    }

    public void ShowFusion()
    {
        if (!built)
            TryBuild();
        if (!built || root == null)
            return;

        RebuildFusion();

        // 【4a C】副标题动态化：说清「一次性扣多少 + 你现在有多少」——
        //   实测玩家会担心"合成了就没弹药了"所以直接取消（第一轮实机就是这么放弃的）。
        if (fusionSub != null)
        {
            int cst = UpgradeManager.instance != null ? UpgradeManager.instance.fusionCost : EconomyTuning.FusionCost;
            long have = (long)decimal.Truncate(MaterialWallet.mat);
            fusionSub.Set(L.T("你现在 {0} 料 → 合成后剩 {1} 料（枪的射速 -25%，伤害 +8%）",
                have, System.Math.Max(0, have - cst)));
        }

        // 【P2-C3】刷图鉴进度
        if (fCodex != null)
        {
            WeaponDatabase d2 = Database;
            // 数字用亮金 + 加粗（富文本），标签压暗 —— 一眼看到进度而不是被整行字挡住
            fCodex.text = d2 != null
                ? (L.T("图鉴 · 已发现") + "　<b><color=#F2D08A>" + FusionCodex.Count + "</color></b>"
                   + " <color=#6E7480>/ " + FusionCodex.Total(d2) + "</color>")
                : "";
        }

        root.SetActive(true);
        wantFirst = false;          // 【R6】别让「补弹开局面板」把融合面板顶掉
        firstPanel.SetActive(false);
        fusionPanel.SetActive(true);
        PauseHub.Acquire("gunselect");
        ArmPanel();
    }

    /// <summary>【R6】取消合成：关面板 + 恢复时间（第一次自动弹出时必须有出口）。</summary>
    public void CancelFusion()
    {
        Debug.Log("[FUSE] cancel");
        Hide();
    }

    public void Hide()
    {
        if (root != null)
            root.SetActive(false);
        PauseHub.Release("gunselect");
    }

    void PickFirst(int id)
    {
        if (!CanClick())
            return;
        PickFirstDirect(id);
    }

    void PickFirstDirect(int id)
    {
        Debug.Log("[RUN] gun first id=" + id);
        UiSfx.Select();   // 【P2.5-80】
        if (UpgradeManager.instance != null)
            UpgradeManager.instance.ChooseGun(id);
        Hide();
    }

    void PickFusion(string code)
    {
        if (!CanClick())
            return;
        PickFusionDirect(code);
    }

    void PickFusionDirect(string code)
    {
        Debug.Log("[RUN] gun fusion code=" + code);
        UiSfx.Select();   // 【P2.5-80】
        if (UpgradeManager.instance != null)
            UpgradeManager.instance.SecondSelect(code);
        Hide();
    }

    void RebuildFusion()
    {
        for (int i = fusionRow.childCount - 1; i >= 0; i--)
            Destroy(fusionRow.GetChild(i).gameObject);

        // 【P2-B · M4】选项 = 当前枪在融合表里能配出的结果，卡片文案也从表里来
        WeaponDatabase db = Database;
        if (db == null)
            return;

        string baseId = UpgradeManager.instance != null ? UpgradeManager.instance.CurrentGunId : null;
        var defs = db.OptionsFor(baseId);
        var mats = db.MaterialsFor(baseId);   // 与 OptionsFor 同序

        // 【P4-5b】材料门禁：没解锁的材料不显示对应路线
        var kept = new System.Collections.Generic.List<WeaponDefinition>();
        var keptMat = new System.Collections.Generic.List<string>();
        int lockedRoutes = 0;
        for (int i = 0; i < defs.Count; i++)
        {
            string matId = (mats != null && i < mats.Count && mats[i] != null) ? mats[i].id : null;
            if (!MetaUnlock.IsMaterialUnlocked(matId)) { lockedRoutes++; continue; }
            kept.Add(defs[i]);
            keptMat.Add(matId);
        }
        defs = kept;

        // 【P2-C1 修复】6 张卡：原间距 430 → 总宽 2410，远超参考宽 1600 → 自适应
        int n = defs.Count;
        if (fCodex != null)
        {
            string baseText = fCodex.text;
            int cut = baseText.IndexOf(L.IsEN ? "\n[Locked]" : "\n【未解锁】");
            if (cut >= 0) baseText = baseText.Substring(0, cut);
            fCodex.text = lockedRoutes > 0
                ? baseText + L.T("\n【未解锁】还有 {0} 条路线（军械库 → 材料）", lockedRoutes)
                : baseText;
        }
        if (lockedRoutes > 0) Debug.Log("[P4-5b] 合成选项隐藏 " + lockedRoutes + " 条未解锁材料路线");
        float step, cardW;
        ComputeRow(n, 214f, 196f, out step, out cardW);
        DebugLayoutFusion = n + " 张 · 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0");
        float left = -((n - 1) * step) * 0.5f;
        padBtns.Clear();   // 【v0.2de】重建卡阵时重置手柄索引
        cardObjs.Clear();
        cardGlows.Clear();
        cardBaseY.Clear();
        for (int i = 0; i < n; i++)
        {
            WeaponDefinition d = defs[i];
            if (d == null)
                continue;
            CreateGunCard(fusionRow, new Vector2(left + step * i, 0f),
                d, cardW, MaterialName(i < keptMat.Count ? keptMat[i] : null), false, () => PickFusion(d.id));
        }

        // 【S2-b2】合成卡片是在 ShowFusion 时新建的，晚于 Build 末尾的 ApplyAll →
        //   卡片上的静态文案（每秒伤害（单体）、新 …）一直没人翻译。这里再扫一遍。
        LTexts.ApplyAll(fusionRow);
        LTexts.ReportOverflow(fusionRow, "Fusion");   // 【S2-b3】定宽文案体检
    }

    // 【P2-B · M4】原 FusionOptions() 硬编码表已删除
    //   —— 融合选项现在来自 WeaponDatabase.OptionsFor(当前枪 id)，文案/颜色也从表里取。

    /// <summary>
    /// 【P2-C1 新增】按卡片数量把一行铺满可用宽度。
    /// 规则：先用 preferredStep；总宽超出可用宽度就压 step；step 压到快贴上了就把卡片收窄。
    /// 保证 (n-1)*step + cardW ≤ rowUsableWidth → 左右都不会顶出画面。
    /// </summary>
    /// <summary>【v0.2dy】发丝线标题：36px 主标题 + 右上小字 + 上下金细线 + 下方副行。
    ///   高度 94：细线/标题/细线/副行。调用方给 container 顶端，
    ///   第一面板 189（卡片顶 307 - 24 间距 - 94 容器高），融合 227（卡片顶 345）。</summary>
    SpacedText fusionSub;

    SpacedText BuildHairTitle(Transform panel, float yFromTop, string title, string rightText, string sub)
    {
        var go = CreateUI("HairTitle", panel, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -yFromTop), new Vector2(1600f, 94f));
        var rt = go.GetComponent<RectTransform>();
        rt.pivot = new Vector2(0.5f, 1f);
        rt.SetSiblingIndex(0);

        var t = MakeSpaced(go.transform, "T", 36, 3f,
            new Color(0.961f, 0.937f, 0.882f), FontStyle.Bold, true, true);
        t.Set(title);
        var r = MakeSpaced(go.transform, "R", 12, 1f,
            new Color(0.769f, 0.714f, 0.596f), FontStyle.Normal, false);
        r.Set(rightText);
        var s = MakeSpaced(go.transform, "S", 13, 1f,
            new Color(0.769f, 0.714f, 0.596f), FontStyle.Normal, false);
        s.Set(sub);

        float tw = t.Width;
        float rw = r.Width;
        float total = tw + 44f + rw;
        float left = -total * 0.5f;

        t.rect.anchoredPosition = new Vector2(left + tw * 0.5f, -30f);
        r.rect.anchoredPosition = new Vector2(left + total - rw * 0.5f, -30f);
        s.rect.anchoredPosition = new Vector2(0f, -78f);

        float hw = total + 120f;
        MakeHair(go.transform, "HairTop", -2f, hw);
        MakeHair(go.transform, "HairBot", -56f, hw);

        Dbg.Log("[标题] " + title + " · 宽 " + Mathf.Ceil(total) + " · 字距 3 · 左缘 "
            + Mathf.Ceil(800f - total * 0.5f) + " · 细线 " + Mathf.Ceil(hw));
        return s;
    }

    SpacedText MakeSpaced(Transform parent, string name, int size, float sp, Color c, FontStyle st,
        bool shadow, bool outline = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        var comp = go.AddComponent<SpacedText>();
        comp.font = CjkFont.Get();
        comp.Configure(size, sp, c, st, shadow, outline);
        return comp;
    }

    void MakeHair(Transform parent, string name, float y, float w)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(w, 2f);
        var img = go.AddComponent<Image>();
        img.sprite = SlashBand.HairFade();
        img.color = new Color(0.910f, 0.769f, 0.451f, 0.85f);
        img.raycastTarget = false;
    }

    static void SetAnchored(RectTransform rt, Vector2 a, Vector2 p, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = a;
        rt.anchorMax = a;
        rt.pivot = p;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }


    void ComputeRow(int n, float preferredStep, float preferredCardW, out float step, out float cardW)
    {
        float CARD_W = preferredCardW;
        const float GAP = 20f;
        cardW = CARD_W;
        step = preferredStep;
        if (n <= 1)
        {
            step = 0f;
            return;
        }

        float fit = (rowUsableWidth - CARD_W) / (n - 1);
        if (fit < step)
            step = fit;

        if (step < CARD_W + GAP)
            cardW = Mathf.Max(150f, step - GAP);
    }

    /// <summary>【F】这张枪能合成什么：给一张"卡上就地能看"的一句话。</summary>
    string FusionNote(string baseId)
    {
        WeaponDatabase db = Database;
        if (db == null || db.materials == null) return "";
        string first = null;
        int locked = 0;
        for (int i = 0; i < db.materials.Count; i++)
        {
            var m = db.materials[i];
            if (m == null) continue;
            WeaponDefinition r = db.ResolveFusion(baseId, m.id);
            if (r == null) continue;
            if (!MetaUnlock.IsMaterialUnlocked(m.id)) { locked++; continue; }
            if (first == null) first = "+ " + m.displayName + " → " + r.displayName;
        }
        if (first != null) return first;
        if (locked > 0) return "<color=#8a8a8a>+" + locked + " 条材料路线（未解锁）</color>";
        return "";
    }

    // ============================================================
    // 【v0.2dr】枪械卡 v3：坐标照抄样图，圆角 10 + 垂直渐变卡面，
    //   选卡有弹出感（放大 1.04 + 上浮 7 + 柔光）。
    //   两个修正：
    //     · 多行描述改「上沿锚点」—— 之前按中心锚点算，46 高的框顶端跑到 123，插进「伤害/发」里
    //     · 卡底材料行只给融合卡；基础枪那行显示的是「它能合成什么」，语义是错的
    // ============================================================

    readonly System.Collections.Generic.List<GameObject> cardObjs = new System.Collections.Generic.List<GameObject>();
    readonly System.Collections.Generic.List<Image> cardGlows = new System.Collections.Generic.List<Image>();
    readonly System.Collections.Generic.List<float> cardBaseY = new System.Collections.Generic.List<float>();
    int hoverCard = -1;

    void CreateGunCard(Transform parent, Vector2 pos, WeaponDefinition wd, float cardW,
        UnityEngine.Events.UnityAction onClick)
    {
        CreateGunCard(parent, pos, wd, cardW, "", false, onClick);
    }

    /// <summary>
    /// 【B2 定稿 · V6 瑞士极简】选枪页 / 合成页共用的唯一卡片实现。
    ///   近黑平面 + 圆角 6 + 满宽 3px 稀有度色带 + 枪名下 1px 发丝线；无描边、无徽章。
    ///   字号随卡宽自适应：220（选枪）→ 28/40，196（合成）→ 25/34，150（极限挤行）→ 22/30。
    /// </summary>
    void CreateGunCard(Transform parent, Vector2 pos, WeaponDefinition wd, float cardW,
        string materialName, bool isNew, UnityEngine.Events.UnityAction onClick)
    {
        if (wd == null) return;

        Color color = wd.cardColor;
        float CH = 246f;
        bool wide = cardW >= 215f;          // 选枪页 220
        bool mid = cardW >= 185f;           // 合成页 196

        var card = CreateUI(wd.displayName, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            pos, new Vector2(cardW, CH));
        var img = card.AddComponent<Image>();
        img.sprite = UITheme.Rounded(96, 96, 6f);
        img.type = Image.Type.Sliced;
        img.color = new Color(0.050f, 0.055f, 0.068f, 0.97f);

        var btn = card.AddComponent<Button>();
        btn.targetGraphic = img;
        padBtns.Add(btn);
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.94f, 0.93f, 0.90f, 1f);
        colors.pressedColor = new Color(0.76f, 0.74f, 0.70f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);

        // 弹出感：悬停探针 + 柔光层（和增益卡同一套）
        var hv = card.AddComponent<UICardHover>();
        hv.index = cardObjs.Count;
        hv.onHover = OnHoverCard;
        cardObjs.Add(card);
        cardBaseY.Add(pos.y);

        var glow = CreateUI("Glow", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(cardW + 28f, CH + 28f));
        var glowImg = glow.AddComponent<Image>();
        glowImg.sprite = CardGlowSprite(cardW);
        glowImg.color = new Color(color.r, color.g, color.b, 0.95f);
        glowImg.raycastTarget = false;
        glowImg.enabled = false;
        cardGlows.Add(glowImg);

        int titleSize = wide ? 28 : (mid ? 25 : 22);
        int modeSize = mid ? 11 : 10;
        int valueSize = wide ? 40 : (mid ? 34 : 30);
        int descSize = mid ? 13 : 12;
        int smallSize = mid ? 10 : 9;

        // 贴顶 3px 满宽稀有度色带（左右各留 2px，避开圆角）
        ThinBar(card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -1.5f), new Vector2(cardW - 4f, 3f), color, 1f);

        // 枪名 ↔ 属性之间的发丝线
        ThinBar(card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -88f), new Vector2(cardW - 30f, 1f), new Color(1f, 1f, 1f, 0.10f), 1f);

        var t = CreateLabel(card.transform, "T", L.T(wd.displayName), titleSize, FontStyle.Bold,
            UITheme.TextPrimary, TextAnchor.MiddleCenter);
        SetRect(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -44f), new Vector2(cardW - 16f, titleSize + 8f));
        // 【S2-b】枪名一律单行：英文名（Grenade Launcher）比中文长得多，
        //   用 Wrap 会折成两行 → 第二行压到下面那行数值（实测重叠）。
        // 【S2-b2 · 2026-11-25】这里原先是手写的缩字号循环，读的是 t.preferredWidth ——
        //   改完 fontSize 再读会拿到旧值（同一个坑），所以 "Grenade Launcher" 没被缩，实测墨迹 296px > 卡片 290px，左右各出 3~4px。
        //   改成走 TextFit.Fit 的现算路径，并把可用宽收到 cardW-24（左右各留 12px 余量，不再踩着边框）。
        // 【S2-b2 · 关键】名字必须**先翻译再量**：
        //   旧写法量的是中文（5 个字 137px，装得下）→ 不缩；英文是 Build 末尾 LTexts.ApplyAll 才换上去的，
        //   换完没人重新量 → "Grenade Launcher" 296px 直接顶出卡片 290px。
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        float nameW = TextFit.Fit(t, cardW - 24f, 12);
        Dbg.Log("[CARD-NAME] " + wd.displayName + " → " + t.text + " 字号 " + t.fontSize
            + " 宽 " + nameW.ToString("0") + " / 可用 " + (cardW - 24f).ToString("0"));

        var mode = CreateLabel(card.transform, "Mode", FireModeLine(wd), modeSize, FontStyle.Bold,
            UITheme.TextSecondary, TextAnchor.MiddleCenter);
        SetRect(mode.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -76f), new Vector2(cardW - 16f, modeSize + 8f));
        // 【S2-b】CreateLabel 给的是 Overflow，UGUI 的 resizeTextForBestFit 在 Overflow 下不生效
        //   （实测英文数值行直接溢出卡片左缘）→ 换成显式测宽缩放。
        TextFit.Fit(mode, cardW - 16f, 8);

        // 【2026-11-14 · 4a ⑤】主属性从「单发伤害」换成「每秒伤害」——
        //   4a 实测：DPS 排名几乎等于射速排名（SR 单发 10 但 DPS 仅 10；AR 单发 5 但 DPS 25）。
        //   卡面只写单发 → 玩家会选到实际更弱的枪。
        float perShot = PerShotDamage(wd);
        int dpsVal = Mathf.RoundToInt(perShot / Mathf.Max(0.01f, wd.fireInterval) + wd.burnDps);
        var val = CreateLabel(card.transform, "Dmg", dpsVal.ToString(), valueSize, FontStyle.Bold,
            UITheme.TextPrimary, TextAnchor.MiddleCenter);
        SetRect(val.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -114f), new Vector2(cardW - 16f, valueSize + 8f));

        Dbg.Log("[CARD] " + wd.id + " | 每秒伤害=" + dpsVal + " | 单发=" + Num(perShot)
            + " | 注释=" + FireModeLine(wd));
        // 【i18n 终检 · 2026-11-27】一次成型就翻译，不等 ApplyAll（融合卡片是按需建的，建在 ApplyAll 之后）
        string dpsLabel = L.T(wd.pelletCount > 1 ? "每秒伤害（全中）" : "每秒伤害（单体）");
        var valLabel = CreateLabel(card.transform, "DmgLabel", dpsLabel,
            smallSize, FontStyle.Normal, new Color(0.60f, 0.63f, 0.68f), TextAnchor.MiddleCenter);
        SetRect(valLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -142f), new Vector2(cardW - 16f, 16f));

        string descText = wd.description ?? "";
        int nl = descText.IndexOf('\n');
        if (nl > 0) descText = descText.Substring(0, nl);
        descText = L.T(descText);   // 【S2-b2】同样：先翻译再量行高，否则英文换行后会溢出 34px 的描述块

        var d = CreateLabel(card.transform, "D", descText, descSize, FontStyle.Normal,
            new Color(0.86f, 0.85f, 0.83f), TextAnchor.UpperCenter);
        // 【B2 修·2026-11-12】描述块原先上沿 144 插进了「伤害 / 发」框里（0px 贴死）→ 下移到 150，
        //   并为 2 行收紧行距，保证不压到下面「用法」那行。
        const float descTop = 152f, descH = 34f;
        PlaceTop(d.rectTransform, descTop, cardW - 20f, descH);
        d.horizontalOverflow = HorizontalWrapMode.Wrap;
        d.verticalOverflow = VerticalWrapMode.Overflow;
        d.lineSpacing = 0.9f;
        for (int fs = descSize; fs > 9; fs--)
        {
            d.fontSize = fs;
            if (d.preferredHeight <= descH) break;
        }

        var usage = CreateLabel(card.transform, "Usage", UsageLine(wd), mid ? 11 : 10, FontStyle.Bold,
            UITheme.Gold, TextAnchor.MiddleCenter);
        SetRect(usage.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -196f), new Vector2(cardW - 16f, 18f));
        TextFit.Fit(usage, cardW - 16f, 8);   // 【S2-b】英文用法句更长，显式缩字号

        // 【4a C】显示**实耗**（含全局 1.8 乘区与「节省弹药」折扣），而不是资产底值 ——
        //   原来写 0.33，玩家按 0.33 算存活时间，实际每发 0.594，差 1.8 倍。
        float realCost = (float)CombatUtil.AmmoCost((decimal)wd.ammoCost);
        var cost = CreateLabel(card.transform, "Cost", L.T("每发实耗 {0} 料", realCost.ToString("0.00")),
            smallSize, FontStyle.Normal, new Color(0.60f, 0.63f, 0.68f), TextAnchor.MiddleCenter);
        SetRect(cost.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -216f), new Vector2(cardW - 16f, 16f));
        TextFit.Fit(cost, cardW - 16f, 8);

        var tags = CreateLabel(card.transform, "Tags", TagLine(wd), smallSize, FontStyle.Normal,
            new Color(0.62f, 0.74f, 0.86f), TextAnchor.MiddleCenter);
        SetRect(tags.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -232f), new Vector2(cardW - 16f, 16f));
        TextFit.Fit(tags, cardW - 16f, 8);

        // 【S2-c · 2026-11-25】这些行是「数据 + L.T 模板」在**建卡时就拼好**的（带具体数值），
        //   不能进 LTexts 快照：否则 ZH 下登记下来的是一整句成品（「投掷 · 每 1.0 秒 · 爆炸 10 / 3m」），
        //   切语言时拿成品去查表 → 查不到 → 报假缺译（实际这些卡会随面板重建）。
        LTexts.Exclude(mode);
        LTexts.Exclude(valLabel);
        LTexts.Exclude(d);
        LTexts.Exclude(usage);
        LTexts.Exclude(cost);
        LTexts.Exclude(tags);

        if (isNew)
        {
            var nb = CreateLabel(card.transform, "NEW", "新", 13, FontStyle.Bold,
                UITheme.Gold, TextAnchor.MiddleCenter);
            SetRect(nb.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(34f, -16f), new Vector2(28f, 18f));
        }
    }

    /// <summary>V6 用的细条：色带 / 发丝线 / 分隔线都是它。</summary>
    Image ThinBar(Transform parent, Vector2 amin, Vector2 amax, Vector2 pos, Vector2 size,
        Color c, float alpha, Sprite sp = null)
    {
        var go = CreateUI("Bar", parent, amin, amax, pos, size);
        var im = go.AddComponent<Image>();
        im.sprite = sp != null ? sp : whiteSprite;
        if (sp != null) im.type = Image.Type.Sliced;
        im.color = new Color(c.r, c.g, c.b, c.a * alpha);
        im.raycastTarget = false;
        return im;
    }

    /// <summary>射击模式 + 射速：连发 · 每秒 5 发 / 单发 · 每 0.6 秒一发 / 持续 · 按住一直喷</summary>
    string FireModeLine(WeaponDefinition d)
    {
        float iv = Mathf.Max(0.01f, d.fireInterval);
        string shot = Num(PerShotDamage(d));
        if (d.pelletCount > 1)
            return L.T("霰弹 · {0} 发 · 每 {1} 秒 · 全中 {2}", d.pelletCount, iv.ToString("0.0#"), shot);
        if (d.fireMode == WeaponFireMode.Jet)
            return L.T("持续 · 每秒 {0} 次 · 每次 {1}", Mathf.RoundToInt(1f / iv), shot);
        if (d.fireMode == WeaponFireMode.Explosion)
            return L.T("投掷 · 每 {0} 秒 · 爆炸 {1}", iv.ToString("0.0#"), shot)
                 + (d.explosionRadius > 0f ? " / " + d.explosionRadius.ToString("0.#") + "m" : "");
        if (iv <= 0.25f)
            return L.T("连发 · 每秒 {0} 发 · 单发 {1}", Mathf.RoundToInt(1f / iv), shot);
        return L.T("单发 · 每 {0} 秒 · 伤害 {1}", iv.ToString("0.0#"), shot);
    }

    /// <summary>【2026-11-14】单位一次开火的总伤害：爆炸类只算爆炸，命中引爆类直伤 + 爆炸。</summary>
    float PerShotDamage(WeaponDefinition d)
    {
        float pellets = d.pelletCount > 1 ? d.pelletCount : 1f;
        if (d.fireMode == WeaponFireMode.Explosion)
            return (d.explosionDamage > 0f ? d.explosionDamage : d.damage) * pellets;
        return (d.damage + (d.explosionDamage > 0f ? d.explosionDamage : 0f)) * pellets;
    }

    static string Num(float v)
    {
        return Mathf.Abs(v - Mathf.Round(v)) < 0.01f ? Mathf.RoundToInt(v).ToString() : v.ToString("0.#");
    }

    /// <summary>一句话用法。</summary>
    string UsageLine(WeaponDefinition d)
    {
        switch (d.fireMode)
        {
            case WeaponFireMode.Jet: return L.T("按住左键 · 别停");
            case WeaponFireMode.Pierce: return L.T("一次打穿一排 · 点射");
            case WeaponFireMode.Explosion: return L.T("预判落点 · 爆炸清群");
        }
        return d.fireInterval <= 0.25f ? L.T("按住左键连续射击") : L.T("逐发点射 · 算好间隔");
    }

    /// <summary>穿透 / 爆炸半径 / 射程 / 元素效果。</summary>
    string TagLine(WeaponDefinition d)
    {
        var parts = new System.Collections.Generic.List<string>();
        if (d.pelletCount > 1) parts.Add(L.T("{0} 发散射 {1}°", d.pelletCount, d.spreadDeg.ToString("0.#")));
        if (d.pierceLimit > 1) parts.Add(L.T("可穿透 {0} 只", d.pierceLimit));
        if (d.explosionRadius > 0f) parts.Add(L.T("爆炸半径 {0} m", d.explosionRadius.ToString("0.#")));
        if (d.fireMode == WeaponFireMode.Jet) parts.Add(L.T("射程 {0} m", d.jetRange.ToString("0.#")));
        if (d.burnDps > 0f) parts.Add(L.T("点燃"));
        if (d.frostOnHit) parts.Add(L.T("减速"));
        if (d.siphonHealth > 0) parts.Add(L.T("吸血"));
        if (parts.Count == 0) return L.T("单体目标");
        return string.Join(" · ", parts.ToArray());
    }

    /// <summary>上沿锚点定位（修「标签与描述重叠」）。</summary>
    void PlaceTop(RectTransform rt, float yFromTop, float w, float h)
    {
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -yFromTop);
        rt.sizeDelta = new Vector2(w, h);
    }

    void OnHoverCard(int idx)
    {
        if (hoverCard == idx) return;
        hoverCard = idx;
        ApplyCardHighlight();
    }

    /// <summary>选中/悬停：放大 1.04 + 上浮 7 + 柔光（与增益卡一致）。</summary>
    void ApplyCardHighlight()
    {
        for (int i = 0; i < cardObjs.Count; i++)
        {
            if (cardObjs[i] == null) continue;
            bool on = (i == hoverCard);
            var rt = cardObjs[i].GetComponent<RectTransform>();
            float baseY = i < cardBaseY.Count ? cardBaseY[i] : 0f;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, baseY + (on ? 7f : 0f));
            cardObjs[i].transform.localScale = on ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
            if (i < cardGlows.Count && cardGlows[i] != null) cardGlows[i].enabled = on;
        }
    }

    /// <summary>材料 id → 显示名。</summary>
    string MaterialName(string matId)
    {
        WeaponDatabase db = Database;
        if (db == null || db.materials == null || string.IsNullOrEmpty(matId)) return "";
        for (int i = 0; i < db.materials.Count; i++)
        {
            var m = db.materials[i];
            if (m != null && m.id == matId) return m.displayName;
        }
        return "";
    }

    // ---------- 程序化卡面 ----------

    static readonly System.Collections.Generic.Dictionary<int, Sprite> faceCache =
        new System.Collections.Generic.Dictionary<int, Sprite>();

    static float RoundedDist(float x, float y, float w, float h, float r)
    {
        float qx = Mathf.Abs(x - w * 0.5f) - (w * 0.5f - r);
        float qy = Mathf.Abs(y - h * 0.5f) - (h * 0.5f - r);
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        float d = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        return -d;
    }

    /// <summary>卡面：圆角 10 + 垂直渐变 (38,45,58)→(16,19,25)，按卡宽缓存。</summary>
    static Sprite CardFaceSprite(float cardW)
    {
        int W = Mathf.RoundToInt(cardW), H = 246;
        Sprite cached;
        if (faceCache.TryGetValue(W, out cached) && cached != null) return cached;

        Color top = new Color(0.149f, 0.176f, 0.227f);
        Color bot = new Color(0.063f, 0.075f, 0.098f);
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            Color baseC = Color.Lerp(bot, top, (float)y / (H - 1));
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                float d = RoundedDist(x + 0.5f, y + 0.5f, W, H, 10f);
                if (d <= -1.2f) { px[row + x] = new Color32(0, 0, 0, 0); continue; }
                px[row + x] = new Color(baseC.r, baseC.g, baseC.b, Mathf.Clamp01(d + 0.6f));
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        var sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        faceCache[W] = sp;
        return sp;
    }

    static readonly System.Collections.Generic.Dictionary<int, Sprite> glowCache =
        new System.Collections.Generic.Dictionary<int, Sprite>();

    /// <summary>选中柔光：圆角环形，中间透明。</summary>
    static Sprite CardGlowSprite(float cardW)
    {
        int W = Mathf.RoundToInt(cardW) + 28, H = 246 + 28;
        Sprite cached;
        if (glowCache.TryGetValue(W, out cached) && cached != null) return cached;

        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                float d = RoundedDist(x + 0.5f, y + 0.5f, W, H, 18f);
                float t = (d - 2f) / 10f;
                px[row + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Exp(-t * t) - 0.18f));
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        var sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        glowCache[W] = sp;
        return sp;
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
        return text;
    }
}
