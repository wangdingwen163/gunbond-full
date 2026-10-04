using System;
using UnityEngine;
using UnityEngine.UI;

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

    /// <summary>【P2-C1 修复 v2】整体缩放：画布比设计窄就等比缩小整块面板。</summary>
    float rowScale = 1f;

    /// <summary>【P2-C2c】建卡那帧用于自校正判断（画布宽要下一帧才准）。</summary>
    int buildFrame;
    bool scaleCorrected;

    /// <summary>
    /// 【P2-C2c】建好后第二帧，用**实测**画布宽校正一次整块面板的缩放。
    /// 为什么不在 Build 里读：那时 CanvasScaler 刚被补上，同一帧读到的还是未缩放值。
    /// 只校正一次；画布宽正常（≈1600）时几乎不改（差异 < 0.01 直接返回）。
    /// </summary>
    void CorrectRowScaleOnce()
    {
        scaleCorrected = true;
        if (root == null)
            return;

        Canvas cv = root.GetComponentInParent<Canvas>();
        RectTransform crt = cv != null ? cv.GetComponent<RectTransform>() : null;
        if (crt == null)
            return;

        float canvasW = crt.rect.width;
        DebugCanvasWidth = canvasW;

        float s = Mathf.Clamp(canvasW / DesignWidth, 0.35f, 1f);
        if (Mathf.Abs(s - rowScale) < 0.01f)
            return;

        rowScale = s;
        Vector3 rs = Vector3.one * s;
        if (firstPanel != null) firstPanel.transform.localScale = rs;
        if (fusionPanel != null) fusionPanel.transform.localScale = rs;
        DebugRowScale = s;
        Debug.Log("[GunSelectUI] 画布实测 " + canvasW.ToString("0") + " → 缩放校正 " + s.ToString("0.000"));
    }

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

        // 【P2-C2c】建好后第二帧用实测画布宽校正一次（避开"同帧读到旧值"）
        if (built && !scaleCorrected && Time.frameCount > buildFrame)
            CorrectRowScaleOnce();

        if (root == null || !root.activeSelf)
            return;

        if (Input.GetMouseButtonDown(0))
            lastPressAt = Time.unscaledTime;

        HandleKeys();
    }

    void TryBuild()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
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
        // 【P2-C2c】不再在"同一帧"猜画布宽度 —— 那一刻 CanvasScaler 刚补上，
        //   读到的还是未缩放的旧值（实测 1170），会把卡片白白缩小一号。
        //   现在：先按设计宽排（Scaler 参考 1600×900 → 画布≈1600 宽，设计宽 1520 一定放得下），
        //   下一帧再用实测值校正一次（见 CorrectRowScaleOnce）。
        rowUsableWidth = DesignWidth - 80f;                 // 1520
        rowScale = 1f;
        buildFrame = Time.frameCount;
        scaleCorrected = false;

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
            int n = starters.Count;
            float step, cardW;
            ComputeRow(n, 410f, out step, out cardW);
            DebugLayoutFirst = n + " 张 · 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0");
            float left = -((n - 1) * step) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                WeaponDefinition d = starters[i];
                if (d == null)
                    continue;
                int idx = i;
                CreateGunCard(firstPanel.transform, new Vector2(left + step * idx, 20f),
                    d.displayName, d.description, d.cardColor, cardW, () => PickFirst(idx));
            }
            Debug.Log("[GunSelectUI] 开局卡片 " + n + " 张（数据表已就绪）· 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0"));
        }
        else
        {
            Debug.LogError("[GunSelectUI] 数据表里没有 starterWeapons → 开局会没有可选的枪");
        }

        var fTitle = CreateLabel(fusionPanel.transform, "FTitle", "合成第二把枪", 42, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(fTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(900f, 50f));

        var fHint = CreateLabel(fusionPanel.transform, "FHint", "消耗 35 材料，与当前枪械合成", 22, FontStyle.Normal,
            new Color(0.78f, 0.76f, 0.7f), TextAnchor.MiddleCenter);
        SetRect(fHint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(1000f, 32f));

        // 【P2-C3】图鉴进度（D10）：正在选合成时就能看到“还有多少没见过”
        fCodex = CreateLabel(fusionPanel.transform, "FCodex", "", 22, FontStyle.Bold,
            new Color(0.95f, 0.78f, 0.35f), TextAnchor.MiddleCenter);
        SetRect(fCodex.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(1100f, 32f));

        fusionRow = CreateUI("FusionRow", fusionPanel.transform, new Vector2(0.5f, 0.48f), new Vector2(0.5f, 0.48f),
            Vector2.zero, new Vector2(1200f, 420f)).transform;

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
        Time.timeScale = 0f;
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
        firstPanel.SetActive(false);
        fusionPanel.SetActive(true);
        Time.timeScale = 0f;
        ArmPanel();
    }

    public void Hide()
    {
        if (root != null)
            root.SetActive(false);
    }

    void PickFirst(int id)
    {
        if (!CanClick())
            return;
        PickFirstDirect(id);
    }

    void PickFirstDirect(int id)
    {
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
        // 【P2-C1 修复】6 张卡：原间距 430 → 总宽 2410，远超参考宽 1600 → 自适应
        int n = defs.Count;
        float step, cardW;
        ComputeRow(n, 430f, out step, out cardW);
        DebugLayoutFusion = n + " 张 · 间距 " + step.ToString("0") + " · 卡宽 " + cardW.ToString("0");
        float left = -((n - 1) * step) * 0.5f;
        for (int i = 0; i < n; i++)
        {
            WeaponDefinition d = defs[i];
            if (d == null)
                continue;
            CreateGunCard(fusionRow, new Vector2(left + step * i, 0f),
                d.displayName, d.description, d.cardColor, cardW, () => PickFusion(d.id));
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

    void CreateGunCard(Transform parent, Vector2 pos, string title, string desc, Color color, float cardW, UnityEngine.Events.UnityAction onClick)
    {
        var card = CreateUI(title, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(cardW, 340f));
        var img = card.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = new Color(0.13f, 0.13f, 0.15f, 0.98f);

        var outline = card.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(3f, -3f);

        var btn = card.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.92f, 0.9f, 0.86f, 1f);
        colors.pressedColor = new Color(0.75f, 0.72f, 0.68f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);

        float barW = Mathf.Min(220f, cardW - 40f);
        var bar = CreateUI("Bar", card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(barW, 8f));
        var barImg = bar.AddComponent<Image>();
        barImg.sprite = whiteSprite;
        barImg.color = color;
        barImg.raycastTarget = false;

        // 窄卡时字号同步降一档，避免文字挤出卡面
        int titleSize = cardW >= 250f ? 28 : 24;
        int descSize = cardW >= 250f ? 20 : 18;
        var t = CreateLabel(card.transform, "T", title, titleSize, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(cardW, 50f));

        var d = CreateLabel(card.transform, "D", desc, descSize, FontStyle.Normal, new Color(0.88f, 0.86f, 0.8f), TextAnchor.UpperCenter);
        SetRect(d.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -20f), new Vector2(Mathf.Max(120f, cardW - 10f), 180f));
        d.horizontalOverflow = HorizontalWrapMode.Wrap;
        d.verticalOverflow = VerticalWrapMode.Overflow;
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
