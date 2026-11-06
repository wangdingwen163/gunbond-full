using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class GunSelectUI : MonoBehaviour
{
    public static GunSelectUI instance;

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

    bool CanClick()
    {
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
            UiSfx.Click();
        }

        if (padSel >= 0 && padSel < pc && InputHub.PadDown(InputHub.PadA))
        {
            Button b = padBtns[padSel];
            if (b != null && b.interactable) b.onClick.Invoke();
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

        var title = CreateLabel(firstPanel.transform, "Title", "选择初始枪械", 42, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(900f, 50f));

        // 【P2-C1 修复】文案从 UpgradeManager 实时取，不再写死（之前写 50，与 fusionCost 35 混了）
        int fusionTh = 50, fusionCostV = 35;
        if (UpgradeManager.instance != null)
        {
            fusionTh = UpgradeManager.instance.fusionThreshold;
            fusionCostV = UpgradeManager.instance.fusionCost;
        }
        var hint = CreateLabel(firstPanel.transform, "Hint",
            "材料达到 " + fusionTh + " 解锁合成 · 每次消耗 " + fusionCostV, 22, FontStyle.Normal,
            new Color(0.78f, 0.76f, 0.7f), TextAnchor.MiddleCenter);
        SetRect(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1000f, 32f));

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
            ComputeRow(n, 410f, out step, out cardW);
            DebugLayoutFirst = n + " 张 · 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0");
            float left = -((n - 1) * step) * 0.5f;
            padBtns.Clear();   // 【v0.2de】重建卡阵时重置手柄索引
            for (int i = 0; i < n; i++)
            {
                int orig = shown[i];
                WeaponDefinition d = starters[orig];
                int idx = orig;
                CreateGunCard(firstPanel.transform, new Vector2(left + step * i, 20f),
                    d, cardW, FusionNote(d.id), MetaUnlock.IsGunNew(d.id), () => PickFirst(idx));
            }
            Debug.Log("[GunSelectUI] 开局卡片 " + n + " 张（已解锁；表内共 " + starters.Count + " 把）· 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0"));
        }
        else
        {
            Debug.LogError("[GunSelectUI] 数据表里没有 starterWeapons → 开局会没有可选的枪");
        }

        var fTitle = CreateLabel(fusionPanel.transform, "FTitle", "合成第二把枪", 42, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(fTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(900f, 50f));

        var fHint = CreateLabel(fusionPanel.transform, "FHint", "消耗 " + fusionCostV + " 材料，与当前枪械合成　（融合枪射速 " + Mathf.RoundToInt((CombatUtil.fusionFireRateMul - 1f) * 100f) + "%）", 22, FontStyle.Normal,
            new Color(0.78f, 0.76f, 0.7f), TextAnchor.MiddleCenter);
        SetRect(fHint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1000f, 32f));

        // 【P2-C3】图鉴进度（D10）：正在选合成时就能看到“还有多少没见过”
        fCodex = CreateLabel(fusionPanel.transform, "FCodex", "", 22, FontStyle.Bold,
            new Color(0.95f, 0.78f, 0.35f), TextAnchor.MiddleCenter);
        SetRect(fCodex.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(1100f, 32f));

        fusionRow = CreateUI("FusionRow", fusionPanel.transform, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f),
            Vector2.zero, new Vector2(1200f, 420f)).transform;

        // 【R6 2026-10-22】第一次自动弹出时必须给出口，否则玩家被锁在面板里
        var cancel = CreateUI("FCancel", fusionPanel.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 70f), new Vector2(320f, 64f));
        var cancelImg = cancel.AddComponent<Image>();
        cancelImg.sprite = whiteSprite;
        cancelImg.color = new Color(0.26f, 0.26f, 0.30f, 0.95f);
        var cancelBtn = cancel.AddComponent<Button>();
        cancelBtn.onClick.AddListener(CancelFusion);
        var cancelTxt = CreateLabel(cancel.transform, "T", "暂不合成", 24, FontStyle.Normal, Color.white, TextAnchor.MiddleCenter);
        SetRect(cancelTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // 【P2-C1 修复 v2】整体缩放（标题/卡片一起），保证任何画布宽度下都不出界
        Vector3 rs = Vector3.one * rowScale;
        firstPanel.transform.localScale = rs;
        fusionPanel.transform.localScale = rs;

        DebugRowScale = rowScale;
        Debug.Log("[GunSelectUI] 卡片按设计宽排版（缩放 " + rowScale.ToString("0.000")
                  + " · 设计宽 " + DesignWidth.ToString("0") + " · 可用 " + rowUsableWidth.ToString("0")
                  + "）· 画布宽下一帧自校正");

        fusionPanel.SetActive(false);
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
        Debug.Log("[GunSelectUI] ShowFirst ✔ 开局面板已显示（时间已冻结）");
    }

    public void ShowFusion()
    {
        if (!built)
            TryBuild();
        if (!built || root == null)
            return;

        RebuildFusion();

        // 【P2-C3】刷图鉴进度
        if (fCodex != null)
        {
            WeaponDatabase d2 = Database;
            fCodex.text = d2 != null
                ? ("图鉴：已发现 " + FusionCodex.Count + " / " + FusionCodex.Total(d2))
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
            int cut = baseText.IndexOf("\n【未解锁】");
            if (cut >= 0) baseText = baseText.Substring(0, cut);
            fCodex.text = lockedRoutes > 0
                ? baseText + "\n【未解锁】还有 " + lockedRoutes + " 条路线（军械库 → 材料）"
                : baseText;
        }
        if (lockedRoutes > 0) Debug.Log("[P4-5b] 合成选项隐藏 " + lockedRoutes + " 条未解锁材料路线");
        float step, cardW;
        ComputeRow(n, 430f, out step, out cardW);
        DebugLayoutFusion = n + " 张 · 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0");
        float left = -((n - 1) * step) * 0.5f;
        padBtns.Clear();   // 【v0.2de】重建卡阵时重置手柄索引
        for (int i = 0; i < n; i++)
        {
            WeaponDefinition d = defs[i];
            if (d == null)
                continue;
            CreateGunCard(fusionRow, new Vector2(left + step * i, 0f),
                d, cardW, FusionNote(d.id), false, () => PickFusion(d.id));
        }
    }

    // 【P2-B · M4】原 FusionOptions() 硬编码表已删除
    //   —— 融合选项现在来自 WeaponDatabase.OptionsFor(当前枪 id)，文案/颜色也从表里取。

    /// <summary>
    /// 【P2-C1 新增】按卡片数量把一行铺满可用宽度。
    /// 规则：先用 preferredStep；总宽超出可用宽度就压 step；step 压到快贴上了就把卡片收窄。
    /// 保证 (n-1)*step + cardW ≤ rowUsableWidth → 左右都不会顶出画面。
    /// </summary>
    void ComputeRow(int n, float preferredStep, out float step, out float cardW)
    {
        const float CARD_W = 260f;
        const float GAP = 22f;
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
    // 【v0.2dq】枪械卡 v2：沿用增益卡语言（顶部丝带 + 居中层级 + 大数值 + 分隔线），
    //   并补上玩家真正要判断的信息：射击模式 / 射速 / 伤害 / 弹药消耗 / 用法 / 穿透·射程。
    //   底线：描述最多两行，超了自动缩字（原来会挤到第三行、只剩一个字）。
    // ============================================================

    void CreateGunCard(Transform parent, Vector2 pos, WeaponDefinition wd, float cardW,
        UnityEngine.Events.UnityAction onClick)
    {
        CreateGunCard(parent, pos, wd, cardW, "", false, onClick);
    }

    void CreateGunCard(Transform parent, Vector2 pos, WeaponDefinition wd, float cardW,
        string fusionNote, bool isNew, UnityEngine.Events.UnityAction onClick)
    {
        if (wd == null) return;

        Color color = wd.cardColor;
        var card = CreateUI(wd.displayName, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            pos, new Vector2(cardW, 340f));
        var img = card.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = new Color(0.13f, 0.13f, 0.15f, 0.98f);

        var outline = card.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(2f, -2f);

        var btn = card.AddComponent<Button>();
        btn.targetGraphic = img;
        padBtns.Add(btn);   // 【v0.2de】手柄顺序 = 创建顺序 = 数字键顺序
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.92f, 0.9f, 0.86f, 1f);
        colors.pressedColor = new Color(0.75f, 0.72f, 0.68f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);   // 【P2.5-80】UI 点击音

        // 字号随卡宽收一档，避免窄卡溢出
        int titleSize = cardW >= 215f ? 24 : (cardW >= 185f ? 21 : 18);
        int modeSize = cardW >= 200f ? 12 : 11;
        int valueSize = cardW >= 215f ? 34 : 29;
        int descSize = cardW >= 215f ? 14 : 13;
        int smallSize = cardW >= 200f ? 11 : 10;

        // 顶部色条（等价于增益卡的稀有度丝带）
        var bar = CreateUI("Bar", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -14f), new Vector2(cardW - 32f, 5f));
        var barImg = bar.AddComponent<Image>();
        barImg.sprite = whiteSprite;
        barImg.color = color;
        barImg.raycastTarget = false;

        // 枪名
        var t = CreateLabel(card.transform, "T", wd.displayName, titleSize, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -36f), new Vector2(cardW - 16f, 32f));

        // 射击模式 · 射速
        var mode = CreateLabel(card.transform, "Mode", FireModeLine(wd), modeSize, FontStyle.Bold, color, TextAnchor.MiddleCenter);
        SetRect(mode.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -66f), new Vector2(cardW - 16f, 20f));

        // 大数值：伤害（爆炸枪显示爆炸伤害）
        float dmg = wd.damage > 0f ? wd.damage : wd.explosionDamage;
        string dmgText = dmg > 0f ? (Mathf.Abs(dmg - Mathf.Round(dmg)) < 0.01f ? Mathf.RoundToInt(dmg).ToString() : dmg.ToString("0.#")) : "—";
        var val = CreateLabel(card.transform, "Dmg", dmgText, valueSize, FontStyle.Bold,
            new Color(0.498f, 0.878f, 0.541f), TextAnchor.MiddleCenter);
        SetRect(val.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -98f), new Vector2(cardW - 16f, valueSize + 8f));

        var valLabel = CreateLabel(card.transform, "DmgLabel", wd.damage > 0f ? "伤害 / 发" : "爆炸伤害",
            smallSize, FontStyle.Normal, new Color(0.60f, 0.63f, 0.68f), TextAnchor.MiddleCenter);
        SetRect(valLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -128f), new Vector2(cardW - 16f, 16f));

        // 描述：只取第一行（第二行"XX 基底"与卡名重复），最多两行，超了缩字
        string descText = wd.description ?? "";
        int nl = descText.IndexOf('\n');
        if (nl > 0) descText = descText.Substring(0, nl);

        var d = CreateLabel(card.transform, "D", descText, descSize, FontStyle.Normal,
            new Color(0.86f, 0.85f, 0.83f), TextAnchor.UpperCenter);
        SetRect(d.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -146f), new Vector2(cardW - 20f, 46f));
        d.horizontalOverflow = HorizontalWrapMode.Wrap;
        d.verticalOverflow = VerticalWrapMode.Overflow;

        // 两行容限（Unity 行高 ≈ 1.45 em）
        for (int fs = descSize; fs > 9; fs--)
        {
            d.fontSize = fs;
            if (d.preferredHeight <= 2f * fs * 1.45f + 6f) break;
        }

        // 分隔线
        var line = CreateUI("Line", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -200f), new Vector2(cardW - 40f, 1f));
        var lineImg = line.AddComponent<Image>();
        lineImg.sprite = whiteSprite;
        lineImg.color = new Color(1f, 1f, 1f, 0.14f);
        lineImg.raycastTarget = false;

        // 用法（金黄，最重要的一行）
        var usage = CreateLabel(card.transform, "Usage", UsageLine(wd), cardW >= 200f ? 12 : 11, FontStyle.Bold,
            new Color(0.95f, 0.83f, 0.51f), TextAnchor.MiddleCenter);
        SetRect(usage.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -214f), new Vector2(cardW - 16f, 20f));

        // 弹药消耗
        var cost = CreateLabel(card.transform, "Cost", "每发消耗 " + wd.ammoCost.ToString("0.##") + " 材料",
            smallSize, FontStyle.Normal, new Color(0.60f, 0.63f, 0.68f), TextAnchor.MiddleCenter);
        SetRect(cost.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -238f), new Vector2(cardW - 16f, 18f));

        // 穿透 / 爆炸 / 射程 / 元素
        var tags = CreateLabel(card.transform, "Tags", TagLine(wd), smallSize, FontStyle.Normal,
            new Color(0.62f, 0.74f, 0.86f), TextAnchor.MiddleCenter);
        SetRect(tags.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -260f), new Vector2(cardW - 16f, 18f));

        // 底部：只留「融合材料」一个名词（枪名已在标题，不再重复）
        string matOnly = MaterialOnly(fusionNote);
        if (!string.IsNullOrEmpty(matOnly))
        {
            var dot = CreateUI("MatDot", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-(cardW * 0.5f) + 34f, -290f), new Vector2(8f, 8f));
            var dotImg = dot.AddComponent<Image>();
            dotImg.sprite = whiteSprite;
            dotImg.color = color;
            dotImg.raycastTarget = false;

            var f = CreateLabel(card.transform, "F", matOnly, smallSize, FontStyle.Bold,
                new Color(0.95f, 0.80f, 0.42f), TextAnchor.MiddleLeft);
            SetRect(f.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(8f, -284f), new Vector2(cardW - 56f, 20f));
            f.supportRichText = true;
        }

        // "新"角标
        if (isNew)
        {
            var nb = CreateLabel(card.transform, "NEW", "新", 18, FontStyle.Bold,
                new Color(1f, 0.86f, 0.3f), TextAnchor.MiddleCenter);
            SetRect(nb.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(cardW * 0.5f - 30f, -30f), new Vector2(48f, 26f));
        }
    }

    /// <summary>射击模式 + 射速，例：连发 · 每秒 5 发 / 单发 · 每 0.6 秒一发 / 持续 · 按住一直喷</summary>
    string FireModeLine(WeaponDefinition d)
    {
        float iv = Mathf.Max(0.01f, d.fireInterval);
        if (d.fireMode == WeaponFireMode.Jet) return "持续 · 按住一直喷";
        if (iv <= 0.25f) return "连发 · 每秒 " + Mathf.RoundToInt(1f / iv) + " 发";
        return "单发 · 每 " + iv.ToString("0.0#") + " 秒一发";
    }

    /// <summary>一句话用法。</summary>
    string UsageLine(WeaponDefinition d)
    {
        switch (d.fireMode)
        {
            case WeaponFireMode.Jet: return "按住左键 · 别停";
            case WeaponFireMode.Pierce: return "一次打穿一排 · 点射";
            case WeaponFireMode.Explosion: return "预判落点 · 爆炸清群";
        }
        return d.fireInterval <= 0.25f ? "按住左键连续射击" : "逐发点射 · 算好间隔";
    }

    /// <summary>穿透 / 爆炸半径 / 射程 / 元素效果。</summary>
    string TagLine(WeaponDefinition d)
    {
        var parts = new System.Collections.Generic.List<string>();
        if (d.pierceLimit > 0) parts.Add("可穿透 " + d.pierceLimit + " 只");
        if (d.explosionRadius > 0f) parts.Add("爆炸半径 " + d.explosionRadius.ToString("0.#") + " m");
        if (d.fireMode == WeaponFireMode.Jet) parts.Add("射程 " + d.jetRange.ToString("0.#") + " m");
        if (d.burnDps > 0f) parts.Add("点燃");
        if (d.frostOnHit) parts.Add("减速");
        if (d.siphonHealth > 0) parts.Add("吸血");
        if (parts.Count == 0) return "单体目标";
        return string.Join(" · ", parts.ToArray());
    }

    /// <summary>把「+ 破片核心 → 破片霰弹」压成「破片核心」——枪名已在标题，不重复。</summary>
    string MaterialOnly(string fusionNote)
    {
        if (string.IsNullOrEmpty(fusionNote)) return "";
        if (fusionNote.IndexOf("<color=") >= 0) return "";   // 「N 条未解锁路线」这类提示不进卡底
        int arrow = fusionNote.IndexOf('→');
        if (arrow > 0) fusionNote = fusionNote.Substring(0, arrow);
        fusionNote = fusionNote.Trim().TrimStart('+').Trim();
        return fusionNote;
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
