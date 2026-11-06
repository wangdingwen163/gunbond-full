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


        // 【P2-C1 修复】文案从 UpgradeManager 实时取，不再写死（之前写 50，与 fusionCost 35 混了）
        int fusionTh = 50, fusionCostV = 35;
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
        BuildHairTitle(firstPanel.transform, 189f, "选择初始枪械",
            "已解锁 " + unlockedCount + " 把", "材料 " + fusionTh + " · 合成 " + fusionCostV);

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
            Debug.Log("[GunSelectUI] 开局卡片 " + n + " 张（已解锁；表内共 " + starters.Count + " 把）· 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0"));
        }
        else
        {
            Debug.LogError("[GunSelectUI] 数据表里没有 starterWeapons → 开局会没有可选的枪");
        }


        // 【v0.2dw】合成面板同款斜切带（卡片顶 345 → 带底 321）
        BuildHairTitle(fusionPanel.transform, 227f, "合成第二把枪",
            "消耗 " + fusionCostV + " 材料",
            "射速 +" + Mathf.RoundToInt((CombatUtil.fusionFireRateMul - 1f) * 100f) + "%");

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
    void BuildHairTitle(Transform panel, float yFromTop, string title, string rightText, string sub)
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

        Debug.Log("[标题] " + title + " · 宽 " + Mathf.Ceil(total) + " · 字距 3 · 左缘 "
            + Mathf.Ceil(800f - total * 0.5f) + " · 细线 " + Mathf.Ceil(hw));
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

    void CreateGunCard(Transform parent, Vector2 pos, WeaponDefinition wd, float cardW,
        string materialName, bool isNew, UnityEngine.Events.UnityAction onClick)
    {
        if (wd == null) return;

        Color color = wd.cardColor;
        const float CH = 246f;

        var card = CreateUI(wd.displayName, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            pos, new Vector2(cardW, CH));
        var img = card.AddComponent<Image>();
        img.sprite = CardFaceSprite(cardW);
        img.color = Color.white;

        var outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(color.r, color.g, color.b, 0.75f);
        outline.effectDistance = new Vector2(2f, -2f);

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

        int titleSize = cardW >= 215f ? 24 : (cardW >= 185f ? 21 : 18);
        int modeSize = cardW >= 200f ? 12 : 11;
        int valueSize = cardW >= 215f ? 34 : 29;
        int descSize = cardW >= 215f ? 14 : 13;
        int smallSize = cardW >= 200f ? 11 : 10;

        // 顶部色条（距顶 12、高 6、左右各缩 16）
        var bar = CreateUI("Bar", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -12f), new Vector2(cardW - 28f, 6f));
        var barImg = bar.AddComponent<Image>();
        barImg.sprite = whiteSprite;
        barImg.color = color;
        barImg.raycastTarget = false;

        // 枪名（中心距顶 32）
        var t = CreateLabel(card.transform, "T", wd.displayName, titleSize, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(cardW - 14f, 32f));

        // 模式 · 射速（中心 62）
        var mode = CreateLabel(card.transform, "Mode", FireModeLine(wd), modeSize, FontStyle.Bold, color, TextAnchor.MiddleCenter);
        SetRect(mode.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f), new Vector2(cardW - 14f, 20f));

        // 大数值（中心 92）＋ 小标签（中心 122）
        float dmg = wd.damage > 0f ? wd.damage : wd.explosionDamage;
        string dmgText = dmg > 0f
            ? (Mathf.Abs(dmg - Mathf.Round(dmg)) < 0.01f ? Mathf.RoundToInt(dmg).ToString() : dmg.ToString("0.#"))
            : "—";
        var val = CreateLabel(card.transform, "Dmg", dmgText, valueSize, FontStyle.Bold,
            new Color(0.498f, 0.878f, 0.541f), TextAnchor.MiddleCenter);
        SetRect(val.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(cardW - 14f, valueSize + 6f));

        var valLabel = CreateLabel(card.transform, "DmgLabel", wd.damage > 0f ? "伤害 / 发" : "爆炸伤害",
            smallSize, FontStyle.Normal, new Color(0.60f, 0.63f, 0.68f), TextAnchor.MiddleCenter);
        SetRect(valLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -118f), new Vector2(cardW - 14f, 16f));

        // 描述：上沿锚点，从距顶 136 开始，最多两行，超了缩字
        string descText = wd.description ?? "";
        int nl = descText.IndexOf('\n');
        if (nl > 0) descText = descText.Substring(0, nl);

        var d = CreateLabel(card.transform, "D", descText, descSize, FontStyle.Normal,
            new Color(0.86f, 0.85f, 0.83f), TextAnchor.UpperCenter);
        PlaceTop(d.rectTransform, 132f, cardW - 18f, 44f);
        d.horizontalOverflow = HorizontalWrapMode.Wrap;
        d.verticalOverflow = VerticalWrapMode.Overflow;

        for (int fs = descSize; fs > 9; fs--)
        {
            d.fontSize = fs;
            if (d.preferredHeight <= 2f * fs * 1.45f + 4f) break;
        }

        // 分隔线（距顶 190）
        var line = CreateUI("Line", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -178f), new Vector2(cardW - 34f, 1f));
        var lineImg = line.AddComponent<Image>();
        lineImg.sprite = whiteSprite;
        lineImg.color = new Color(1f, 1f, 1f, 0.14f);
        lineImg.raycastTarget = false;

        // 用法（中心 202，金黄）
        var usage = CreateLabel(card.transform, "Usage", UsageLine(wd), cardW >= 200f ? 12 : 11, FontStyle.Bold,
            new Color(0.95f, 0.83f, 0.51f), TextAnchor.MiddleCenter);
        SetRect(usage.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -190f), new Vector2(cardW - 14f, 20f));

        // 弹药（中心 224）
        var cost = CreateLabel(card.transform, "Cost", "每发消耗 " + wd.ammoCost.ToString("0.##") + " 材料",
            smallSize, FontStyle.Normal, new Color(0.60f, 0.63f, 0.68f), TextAnchor.MiddleCenter);
        SetRect(cost.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(cardW - 14f, 18f));

        // 穿透 / 爆炸 / 射程 / 元素（中心 244）
        var tags = CreateLabel(card.transform, "Tags", TagLine(wd), smallSize, FontStyle.Normal,
            new Color(0.62f, 0.74f, 0.86f), TextAnchor.MiddleCenter);
        SetRect(tags.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -228f), new Vector2(cardW - 14f, 18f));

        // 【v0.2ds】材料行整块删除：六条融合路线里枪名已含材料词根
        //   （灼焰核心→灼焰喷射 / 破片核心→破片霰弹），那一行是重复信息。
        //   materialName 参数保留但不再绘制，若有路线名不含词根再单独补角标。

        if (isNew)
        {
            var nb = CreateLabel(card.transform, "NEW", "新", 18, FontStyle.Bold,
                new Color(1f, 0.86f, 0.3f), TextAnchor.MiddleCenter);
            SetRect(nb.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(cardW * 0.5f - 30f, -30f), new Vector2(48f, 26f));
        }
    }

    /// <summary>射击模式 + 射速：连发 · 每秒 5 发 / 单发 · 每 0.6 秒一发 / 持续 · 按住一直喷</summary>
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
