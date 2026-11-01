using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 【P2-C3】图鉴面板 —— 四个 tab：融合 / 敌人 / 词条 / 战绩。
///
/// 2026-11-01 改版（鼎文逐项验收后定的）：
///   ① 配色：卡片 #1B2532 + 描边 #33465C（原来灰黑和近黑底融成一片）
///   ② 面板内加「本局进度」行（原来靠遮罩透出 HUD，遮罩改不透明后就没了）
///   ③ 融合卡底部详情上移到「紧贴卡片下沿」，并修「点格子不刷新」
///   ④ 敌人卡三段居中（左右留白）
///   ⑤ 词条卡改 3 行 × 2 列（原来单列溢出卡片）
///   ⑥ 战绩卡改左右两栏（左汇总 / 右最近 5 局），关键数值上色
///
/// 点格子 → SetDetail；未发现的格只露「基础枪 + 材料」，藏住结果名。
/// 关闭：点空白处 / Esc。
/// </summary>
public class CodexUI : MonoBehaviour
{
    public static CodexUI instance;

    /// <summary>Esc 被本面板吃掉的那一帧，暂停菜单不要跟着关（否则一次 Esc 关两层）。</summary>
    public static int lastEscFrame = -1;

    public static bool IsShowing
    {
        get { return instance != null && instance.root != null && instance.root.activeSelf; }
    }

    // ---------------- 配色（鼎文 2026-11-01 定的冷底暖金体系） ----------------
    static readonly Color ColBack = Hex("#08080C");   // 全屏遮罩
    static readonly Color ColCard = Hex("#1B2532");   // 卡片主色（深蓝灰）
    static readonly Color ColEdge = Hex("#33465C");   // 卡片描边
    static readonly Color ColCell = Hex("#141C26");   // 格底（未发现）
    static readonly Color ColCellEmpty = Hex("#10161E");  // 格底（无配方）
    static readonly Color ColGold = Hex("#D9B36A");   // 强调金
    static readonly Color ColInk = Hex("#E8E4DC");    // 正文
    static readonly Color ColGray = Hex("#9A968E");   // 次要
    static readonly Color ColBlue = Hex("#8FB8E8");   // 进度类数值
    static readonly Color ColGreen = Hex("#8FD18F");  // 已解锁
    static readonly Color ColRed = Hex("#C96A5A");    // 未解锁

    // ---------------- 布局（1600x900 基准） ----------------
    const float CellW = 172f, CellH = 68f, GapX = 8f, GapY = 10f;
    const float RowLabelW = 150f;
    const float GridW = 1240f, GridH = 470f;
    const float PadX = 14f, PadY = 8f;
    const float CardW = 1300f, CardH = 588f;
    const float CardY = -22f;                         // 卡片中心（canvas 中心坐标）

    GameObject root;
    GameObject grid;
    GameObject enemyPanel, matPanel, statsPanel;
    GameObject card;          // 卡片底（会换成不透明底 + 描边）
    Text enemyText;
    Text[] matName, matStat, matDesc;
    Image[] matAccent;
    Text[] statLabels, statValues, statRunRows;
    Image[] statBars;                 // 最近 5 局行首的层数竖条
    Text[] kpiValues;                 // 顶部三块大数字
    Text[] recCtx;                    // 数据块的「语境行」
    Image[] recBars;                  // 数据块的「微型量表」
    const float RecBarW = 216f;
    Text collectText;                 // 底部收集行
    Text[] matRoutes;                 // 「可用 N 条路线 · 已发现 a/b」
    readonly List<Text> matIconTxt = new List<Text>();
    Image[] matBarFill;               // 收集进度条填充
    const float MatBarW = 464f;
    Text progressText;
    Button[] tabBtns;
    Image[] tabImgs;
    Text[] tabTexts;
    Text countText;
    Text detailText;
    Font font;
    Sprite white;
    bool built;

    readonly List<WeaponDefinition> bases = new List<WeaponDefinition>();
    readonly List<FusionMaterial> mats = new List<FusionMaterial>();
    Text[] cellTexts;
    Image[] cellImgs;
    Button[] cellBtns;
    RectTransform[] cellRects;

    float progressAt;
    int testStep = -1;
    float testAt;

    static WeaponDatabase DB
    {
        get
        {
            if (GunManager.instance != null && GunManager.instance.Database != null)
                return GunManager.instance.Database;
            return Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
        lastEscFrame = -1;
    }

    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("CodexUI");
        instance = go.AddComponent<CodexUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    void Update()
    {
        if (!IsShowing)
            return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Hide();
            lastEscFrame = Time.frameCount;
        }

        // 进度行每 0.5s 刷一次（关卡/波次会变）
        if (Time.unscaledTime - progressAt > 0.5f)
        {
            progressAt = Time.unscaledTime;
            RefreshProgress();
        }

        // 【自测】GB_CODEX_TEST=1：自动对 3 个格子做"射线 + 点击"，把命中与结果打进日志
        if (Application.isPlaying && System.Environment.GetEnvironmentVariable("GB_CODEX_TEST") == "1")
        {
            if (testStep < 0)
            {
                testStep = 0;
                testAt = Time.unscaledTime + 1.2f;
            }
            else if (testStep < 3 && Time.unscaledTime >= testAt)
            {
                RunClickTest(testStep);
                testStep++;
                testAt = Time.unscaledTime + 0.8f;
            }
        }
    }

    public void Show()
    {
        Collect();
        if (!built)
            TryBuild();
        if (!built || root == null)
            return;

        Refresh();
        ShowTab(0);      // 每次打开回到「融合」页
        // 【自测】GB_CODEX_TAB=1/2/3：开机直接落到指定 tab（截图验收用）
        string tabEnv = System.Environment.GetEnvironmentVariable("GB_CODEX_TAB");
        int tabN;
        if (!string.IsNullOrEmpty(tabEnv) && int.TryParse(tabEnv, out tabN) && tabN >= 1 && tabN <= 3)
            ShowTab(tabN);
        root.SetActive(true);
        RefreshProgress();
        UiSfx.Open();    // 【P2.5-80】
    }

    /// <summary>tab：0=融合 1=敌人 2=词条 3=战绩</summary>
    public void ShowTab(int tab)
    {
        if (grid == null) return;
        grid.SetActive(tab == 0);
        if (enemyPanel != null) enemyPanel.SetActive(tab == 1);
        if (matPanel != null) matPanel.SetActive(tab == 2);
        if (statsPanel != null) statsPanel.SetActive(tab == 3);

        // 【修·2026-11-01】「点任意格子查看详情」只属于融合页
        if (detailText != null)
        {
            detailText.gameObject.SetActive(tab == 0);
            if (tab == 0 && string.IsNullOrEmpty(detailText.text))
                detailText.text = "点任意格子查看详情";
        }

        if (tab == 1) RefreshEnemyTab();
        if (tab == 2) RefreshMatTab();
        if (tab == 3) RefreshStatsTab();

        // 选中 tab 高亮
        if (tabImgs != null)
        {
            for (int i = 0; i < tabImgs.Length; i++)
            {
                bool on = i == tab;
                if (tabImgs[i] != null)
                    tabImgs[i].color = on ? Hex("#2C3A4C") : Hex("#1F2733");
                if (tabTexts[i] != null)
                    tabTexts[i].color = on ? ColGold : Hex("#B6B2AA");
            }
        }

        if (countText != null)
        {
            if (tab == 0) countText.text = "已发现 " + FusionCodex.Count + " / " + (DB != null ? FusionCodex.Total(DB) : 0);
            else if (tab == 1) countText.text = "已遇到 " + SeenEnemyCount() + " / 3 类";
            else if (tab == 2) countText.text = "材料 " + (mats != null ? mats.Count : 0) + " 种";
            else countText.text = "";
        }
        Debug.Log("[图鉴] tab=" + tab);
    }

    static int SeenEnemyCount()
    {
        int n = 0;
        for (int i = 0; i < 3; i++) if (MetaProgress.EnemySeen((EnemyKind)i)) n++;
        return n;
    }

    public void Hide()
    {
        if (root != null)
            root.SetActive(false);
        UiSfx.Close();   // 【P2.5-80】
        if (PauseMenu.instance != null)
            PauseMenu.instance.OnCodexClosed();
    }

    // ------------------------------------------------------------
    // 数据
    // ------------------------------------------------------------

    void Collect()
    {
        bases.Clear();
        mats.Clear();

        WeaponDatabase db = DB;
        if (db == null)
            return;

        for (int i = 0; i < db.recipes.Count; i++)
        {
            FusionRecipe r = db.recipes[i];
            if (r == null)
                continue;
            WeaponDefinition b = db.Find(r.baseGunId);
            if (b != null && !bases.Contains(b))
                bases.Add(b);
        }

        for (int i = 0; i < db.materials.Count; i++)
        {
            FusionMaterial m = db.materials[i];
            if (m != null && !mats.Contains(m))
                mats.Add(m);
        }
    }

    // ------------------------------------------------------------
    // 构建
    // ------------------------------------------------------------

    void TryBuild()
    {
        Canvas canvas = UiScaler.Main();
        if (canvas == null || bases.Count == 0 || mats.Count == 0)
            return;

        font = CjkFont.Get();
        white = MakeWhiteSprite();

        root = CreateUI("CodexRoot", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var nested = root.AddComponent<Canvas>();
        nested.overrideSorting = true;
        nested.sortingOrder = 6600;          // 盖在暂停(5000)/结算(6000)/军械库(6500)之上
        root.AddComponent<GraphicRaycaster>();

        var dim = root.AddComponent<Image>();
        dim.sprite = white;
        dim.color = ColBack;
        dim.raycastTarget = true;

        var dimBtn = root.AddComponent<Button>();
        dimBtn.targetGraphic = dim;
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(Hide);

        // ---- 卡片：先铺描边（大 4px），再叠主色（内缩 2px）→ 得到 2px 实线边
        var edge = CreateUI("CardEdge", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(CardW + 4f, CardH + 4f));
        var edgeImg = edge.AddComponent<Image>();
        edgeImg.sprite = white;
        edgeImg.color = ColEdge;
        edgeImg.raycastTarget = true;

        card = CreateUI("Card", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(CardW, CardH));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = white;
        cardImg.color = ColCard;
        cardImg.raycastTarget = true;

        // ---- 标题 + 本局进度
        var title = CreateLabel(root.transform, "Title", "图 鉴", 38, FontStyle.Bold, ColInk, TextAnchor.MiddleLeft);
        SetRect(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-650f + 320f, 393f), new Vector2(560f, 46f));

        progressText = CreateLabel(root.transform, "Progress", "", 19, FontStyle.Normal, ColGray, TextAnchor.MiddleRight);
        SetRect(progressText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(650f - 340f, 393f), new Vector2(600f, 40f));

        countText = CreateLabel(root.transform, "Count", "", 20, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter);
        SetRect(countText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 351f), new Vector2(900f, 30f));

        // ---- tab 条
        tabBtns = new Button[4];
        tabImgs = new Image[4];
        tabTexts = new Text[4];
        string[] tabNames = { "融合", "敌人", "词条", "战绩" };
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            var tb = CreateUI("Tab" + i, root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-282f + i * 188f, 304f), new Vector2(180f, 44f));
            var timg = tb.AddComponent<Image>();
            timg.sprite = white;
            timg.color = Hex("#1F2733");
            var tbtn = tb.AddComponent<Button>();
            tbtn.targetGraphic = timg;
            tbtn.transition = Selectable.Transition.None;
            tbtn.onClick.AddListener(() => ShowTab(idx));
            var ttxt = CreateLabel(tb.transform, "T", tabNames[i], 21, FontStyle.Bold, Hex("#B6B2AA"), TextAnchor.MiddleCenter);
            SetRect(ttxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            tabBtns[i] = tbtn;
            tabImgs[i] = timg;
            tabTexts[i] = ttxt;
        }

        // ---- 融合网格
        grid = CreateUI("Grid", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(GridW, GridH));

        float halfW = GridW * 0.5f;
        float halfH = GridH * 0.5f;
        float rowLabelX = -halfW + RowLabelW * 0.5f;
        // 内容整体垂直居中：表头顶 20、末行底 20 ⇒ 上下留白相等
        float colHeaderY = halfH - 36f;
        float firstRowY = colHeaderY - 34f - CellH * 0.5f;

        for (int c = 0; c < mats.Count; c++)
        {
            var t = CreateLabel(grid.transform, "ColHead" + c, mats[c].displayName, 17, FontStyle.Bold,
                Hex("#8FA8C4"), TextAnchor.MiddleCenter);
            SetRect(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(CellX(c, halfW), colHeaderY), new Vector2(CellW, 32f));
        }

        cellTexts = new Text[bases.Count * mats.Count];
        cellImgs = new Image[cellTexts.Length];
        cellBtns = new Button[cellTexts.Length];
        cellRects = new RectTransform[cellTexts.Length];

        for (int r = 0; r < bases.Count; r++)
        {
            float y = firstRowY - r * (CellH + GapY);

            var row = CreateLabel(grid.transform, "RowHead" + r, bases[r].displayName, 19, FontStyle.Bold,
                Hex("#E3D6BE"), TextAnchor.MiddleRight);
            SetRect(row.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(rowLabelX, y), new Vector2(RowLabelW - 12f, CellH));

            for (int c = 0; c < mats.Count; c++)
            {
                int idx = r * mats.Count + c;
                int rr = r, cc = c;

                var cell = CreateUI("Cell" + rr + "_" + cc, grid.transform, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(CellX(c, halfW), y), new Vector2(CellW, CellH));

                var img = cell.AddComponent<Image>();
                img.sprite = white;
                img.color = ColCell;
                img.raycastTarget = true;     // 显式声明：格子必须能收点击
                cellImgs[idx] = img;
                cellRects[idx] = cell.GetComponent<RectTransform>();

                var btn = cell.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.navigation = new Navigation { mode = Navigation.Mode.None };
                btn.onClick.AddListener(() => SetDetail(rr, cc));
                cellBtns[idx] = btn;

                var txt = CreateLabel(cell.transform, "T", "?", 17, FontStyle.Bold, ColInk, TextAnchor.MiddleCenter);
                SetRect(txt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                txt.rectTransform.offsetMin = new Vector2(PadX, PadY);
                txt.rectTransform.offsetMax = new Vector2(-PadX, -PadY);
                txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                txt.lineSpacing = 1.05f;
                txt.resizeTextForBestFit = true;
                txt.resizeTextMinSize = 12;
                txt.resizeTextMaxSize = 17;
                cellTexts[idx] = txt;
            }
        }

        // ---- 敌人页：整块居中（三段各自居中，左右留白）
        enemyPanel = CreateUI("EnemyPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(GridW, GridH));
        enemyText = CreateLabel(enemyPanel.transform, "T", "", 22, FontStyle.Normal, ColInk, TextAnchor.MiddleCenter);
        SetRect(enemyText.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        enemyText.rectTransform.offsetMin = new Vector2(90f, 20f);
        enemyText.rectTransform.offsetMax = new Vector2(-90f, -20f);
        enemyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        enemyText.verticalOverflow = VerticalWrapMode.Overflow;
        enemyText.lineSpacing = 1.35f;
        enemyText.supportRichText = true;

        // ---- 词条页：3 行 × 2 列
        matPanel = CreateUI("MatPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(GridW, GridH));
        BuildMatCells();

        // ---- 战绩页：左右两栏
        statsPanel = CreateUI("StatsPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, CardY), new Vector2(GridW, GridH));
        BuildStatsPanel();

        enemyPanel.SetActive(false);
        matPanel.SetActive(false);
        statsPanel.SetActive(false);

        // ---- 底部详情：紧贴卡片下沿，**两行居中**（鼎文：靠左不好看）
        detailText = CreateLabel(root.transform, "Detail", "点任意格子查看详情", 21, FontStyle.Normal,
            ColGray, TextAnchor.MiddleCenter);
        SetRect(detailText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -352f), new Vector2(1240f, 58f));
        detailText.horizontalOverflow = HorizontalWrapMode.Wrap;
        detailText.verticalOverflow = VerticalWrapMode.Overflow;
        detailText.lineSpacing = 1.15f;
        detailText.supportRichText = true;

        var close = CreateLabel(root.transform, "Close", "点空白处 / Esc 关闭", 17, FontStyle.Normal,
            Hex("#6E6A62"), TextAnchor.MiddleRight);
        SetRect(close.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -404f), new Vector2(1240f, 24f));

        root.SetActive(false);
        built = true;
    }

    static float CellX(int c, float halfW)
    {
        return -halfW + RowLabelW + 10f + c * (CellW + GapX) + CellW * 0.5f;
    }

    // ------------------------------------------------------------
    // 敌人页（居中三段）
    // ------------------------------------------------------------

    void RefreshEnemyTab()
    {
        if (enemyText == null) return;
        string[] names = { "突袭兵", "盾卫 · 法师 · 召唤者", "巨像" };
        string[] tips =
        {
            "成群、跑得快；先清边缘，别被绕后",
            "盾兵要绕后打（正面减伤 60%）；法师优先点掉",
            "免疫控制（冰冻/减速无效）+ 骨甲（每次受伤先扣 3）\n换高单发或穿透"
        };
        string[] firstSeen = { "第 1 层", "第 2 层", "第 2 层（分波起）" };

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 3; i++)
        {
            bool seen = MetaProgress.EnemySeen((EnemyKind)i);
            if (seen)
            {
                sb.AppendLine("<size=28><b><color=#EFE4C8>" + names[i] + "</color></b></size>");
                sb.AppendLine("<color=#9A968E>首次出现　" + firstSeen[i] + "</color>");
                sb.AppendLine("<color=#D9B36A>" + tips[i] + "</color>");
            }
            else
            {
                sb.AppendLine("<size=28><b><color=#6E6A62>？？？</color></b></size>");
                sb.AppendLine("<color=#6E6A62>继续通关就会遇到</color>");
            }
            if (i < 2) sb.AppendLine();
        }
        enemyText.text = sb.ToString();
    }

    // ------------------------------------------------------------
    // 词条页（3 行 × 2 列）
    // ------------------------------------------------------------

    void BuildMatCells()
    {
        int n = mats.Count;
        matName = new Text[n];
        matStat = new Text[n];
        matDesc = new Text[n];
        matAccent = new Image[n];
        matRoutes = new Text[n];      // 【修】上一版漏了这两行 new -> 一写就 NRE，图鉴整块构建崩掉
        matBarFill = new Image[n];

        float colX = 300f;      // ±300
        float rowY = 150f;      // 150 / 0 / -150
        for (int i = 0; i < n; i++)
        {
            int col = i % 2, row = i / 2;
            float x = (col == 0 ? -colX : colX);
            float y = rowY - row * 150f;

            var cell = CreateUI("Mat" + i, matPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, y), new Vector2(560f, 130f));
            var bg = cell.AddComponent<Image>();
            bg.sprite = white;
            bg.color = ColCell;
            bg.raycastTarget = false;

            // 左侧 5px 状态色条
            var bar = CreateUI("Bar", cell.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(6f, 0f), new Vector2(5f, 110f));
            var barImg = bar.AddComponent<Image>();
            barImg.sprite = white;
            barImg.color = ColRed;
            barImg.raycastTarget = false;
            matAccent[i] = barImg;

            // 【2026-11-01 · 三轮】格子太空 → 加「材料色块 + 可用路线 + 收集进度条」。
            //   判断：不再堆文字（会变说明书），改成给格子视觉重量。
            var icon = CreateUI("Icon", cell.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-240f, 18f), new Vector2(56f, 56f));   // 占 -268~-212
            var iconBg = icon.AddComponent<Image>();
            iconBg.sprite = white;
            iconBg.color = ColCell;
            iconBg.raycastTarget = false;
            var iconTxt = CreateLabel(icon.transform, "I", "", 26, FontStyle.Bold, ColGold, TextAnchor.MiddleCenter);
            SetRect(iconTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            matIconTxt.Add(iconTxt);

            // 【修·2026-11-01】文字区必须从色块右边 16px 起（原来从 -282 起，整段压在色块上）
            matName[i] = CreateLabel(cell.transform, "N", "", 21, FontStyle.Bold, ColInk, TextAnchor.MiddleLeft);
            SetRect(matName[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-96f, 40f), new Vector2(200f, 28f));    // -196~4

            matStat[i] = CreateLabel(cell.transform, "S", "", 16, FontStyle.Bold, ColRed, TextAnchor.MiddleRight);
            SetRect(matStat[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(140f, 40f), new Vector2(256f, 26f));    // 12~268

            // 说明：14 -> 13，框高 24 -> 34（最多两行不压下面）
            matDesc[i] = CreateLabel(cell.transform, "D", "", 13, FontStyle.Normal, Hex("#A9A59C"), TextAnchor.UpperLeft);
            SetRect(matDesc[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(36f, 8f), new Vector2(464f, 34f));      // -196~268
            matDesc[i].horizontalOverflow = HorizontalWrapMode.Wrap;
            matDesc[i].verticalOverflow = VerticalWrapMode.Truncate;
            matDesc[i].lineSpacing = 1.05f;

            // 路线行下移 10px，避开说明的第二行
            matRoutes[i] = CreateLabel(cell.transform, "R", "", 14, FontStyle.Normal, ColGold, TextAnchor.MiddleLeft);
            SetRect(matRoutes[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(36f, -30f), new Vector2(464f, 22f));

            // 进度条：底槽 + 金色填充
            var barBg = CreateUI("BarBg", cell.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(36f, -52f), new Vector2(464f, 5f));
            var bbImg = barBg.AddComponent<Image>();
            bbImg.sprite = white;
            bbImg.color = Hex("#0E141C");
            bbImg.raycastTarget = false;

            var barFill = CreateUI("BarFill", barBg.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(464f, 0f));
            var bfImg = barFill.AddComponent<Image>();
            bfImg.sprite = white;
            bfImg.color = ColGold;
            bfImg.raycastTarget = false;
            var bfRt = barFill.GetComponent<RectTransform>();
            bfRt.pivot = new Vector2(0f, 0.5f);
            bfRt.anchoredPosition = Vector2.zero;
            bfRt.offsetMin = new Vector2(0f, 0f);
            bfRt.offsetMax = new Vector2(0f, 0f);
            matBarFill[i] = bfImg;
        }
    }

    void RefreshMatTab()
    {
        if (matName == null) return;
        WeaponDatabase db = DB;
        for (int i = 0; i < matName.Length; i++)
        {
            var m = mats[i];
            if (m == null) continue;
            bool unlocked = MetaUnlock.IsMaterialUnlocked(m.id);

            matName[i].text = m.displayName;
            matName[i].color = unlocked ? ColInk : Hex("#8E8A82");
            matStat[i].text = unlocked ? "已解锁" : "未解锁 · 军械库";
            matStat[i].color = unlocked ? ColGreen : ColRed;
            matAccent[i].color = unlocked ? ColGold : ColRed;
            matDesc[i].text = string.IsNullOrEmpty(m.description) ? "" : m.description;

            // 材料色块：用材料自己的 cardColor 压暗，中间放首字
            if (i < matIconTxt.Count && matIconTxt[i] != null && matName[i].transform.parent != null)
            {
                var iconImg = matName[i].transform.parent.Find("Icon");
                if (iconImg != null)
                {
                    var im = iconImg.GetComponent<Image>();
                    if (im != null)
                    {
                        Color mc = m.cardColor;
                        im.color = unlocked
                            ? new Color(mc.r * 0.55f, mc.g * 0.55f, mc.b * 0.55f, 1f)
                            : Hex("#161C24");
                    }
                }
                matIconTxt[i].text = string.IsNullOrEmpty(m.displayName) ? "?" : m.displayName.Substring(0, 1);
                matIconTxt[i].color = unlocked ? ColGold : Hex("#5E6670");
            }

            // 可用路线 / 已发现
            int total = 0, found = 0;
            if (db != null && db.recipes != null)
            {
                for (int k = 0; k < db.recipes.Count; k++)
                {
                    FusionRecipe rec = db.recipes[k];
                    if (rec == null || rec.materialId != m.id) continue;
                    total++;
                    if (FusionCodex.Has(rec.resultId)) found++;
                }
            }
            matRoutes[i].text = total > 0
                ? "可用 " + total + " 条路线 · 已发现 <color=#F5D98F><b>" + found + "</b></color> / " + total
                : "暂无配方";
            matRoutes[i].color = ColGold;

            if (matBarFill[i] != null)
            {
                float ratio = total > 0 ? (float)found / total : 0f;
                matBarFill[i].rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, MatBarW * ratio), 0f);
            }
        }
    }

    // ------------------------------------------------------------
    // 战绩页（左右两栏）
    // ------------------------------------------------------------

    void BuildStatsPanel()
    {
        // ---- 顶部三块大数字（鼎文：太简约，上方要加内容）
        string[] kpiNames = { "最高层", "通关次数", "累计击杀" };
        kpiValues = new Text[3];
        for (int i = 0; i < 3; i++)
        {
            float x = -380f + i * 380f;
            kpiValues[i] = CreateLabel(statsPanel.transform, "K" + i, "-", 34, FontStyle.Bold,
                i == 0 ? ColBlue : (i == 1 ? Hex("#E8C87A") : ColInk), TextAnchor.MiddleCenter);
            SetRect(kpiValues[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 180f), new Vector2(340f, 44f));

            var lab = CreateLabel(statsPanel.transform, "KL" + i, kpiNames[i], 15, FontStyle.Normal,
                ColGray, TextAnchor.MiddleCenter);
            SetRect(lab.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 145f), new Vector2(340f, 24f));
        }

        // 分隔线
        var div = CreateUI("Div", statsPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 120f), new Vector2(1120f, 1f));
        var divImg = div.AddComponent<Image>();
        divImg.sprite = white;
        divImg.color = Hex("#2A3644");
        divImg.raycastTarget = false;

        var leftHead = CreateLabel(statsPanel.transform, "LH", "【记录】", 19, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft);
        SetRect(leftHead.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-484f, 88f), new Vector2(232f, 28f));

        // 【2026-11-01 · 四轮】左栏改 2 列 × 3 行数据小块。
        //   原来「标签在左、数值在右」两端对齐：总局数(51px 宽) 与 205 之间空 200px，视线要横跳；
        //   左沿还在 -600（离面板边仅 20px）显得整块贴左。
        //   现在：标签与数值同块内上下叠（间距 6px），6 块等宽天然对齐，整块从 -560 起（留 60px）。
        string[] labels = { "总局数", "通关率", "最高分", "每局平均击杀", "当前残响", "平均局时长" };
        statLabels = new Text[labels.Length];
        statValues = new Text[labels.Length];
        recCtx = new Text[labels.Length];
        recBars = new Image[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            int col = i % 2, row = i / 2;
            float bx = (col == 0 ? -435f : -165f);
            float by = 36f - row * 82f;

            // 【2026-11-01 · 五轮】一块三层：标签 / 大数字 / 语境 + 微型量表
            //   原来只有「标签 + 数字」，只回答"多少"，没回答"所以呢"。
            var blk = CreateUI("RecBlk" + i, statsPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(bx, by), new Vector2(250f, 74f));
            var bimg = blk.AddComponent<Image>();
            bimg.sprite = white;
            bimg.color = Hex("#161E29");
            bimg.raycastTarget = false;

            statLabels[i] = CreateLabel(blk.transform, "L", labels[i], 15, FontStyle.Normal,
                ColGray, TextAnchor.MiddleLeft);
            SetRect(statLabels[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 27f), new Vector2(216f, 20f));

            statValues[i] = CreateLabel(blk.transform, "V", "-", 22, FontStyle.Bold,
                ColInk, TextAnchor.MiddleLeft);
            SetRect(statValues[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 3f), new Vector2(216f, 24f));

            var ctx = CreateLabel(blk.transform, "C", "", 12, FontStyle.Normal,
                Hex("#7E8894"), TextAnchor.MiddleLeft);
            SetRect(ctx.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -19f), new Vector2(216f, 16f));
            recCtx[i] = ctx;

            var gbg = CreateUI("GBg", blk.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -32f), new Vector2(216f, 3f));
            var gbgImg = gbg.AddComponent<Image>();
            gbgImg.sprite = white;
            gbgImg.color = Hex("#0E141C");
            gbgImg.raycastTarget = false;

            var gfill = CreateUI("GFill", gbg.transform, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(216f, 0f));
            var gimg = gfill.AddComponent<Image>();
            gimg.sprite = white;
            gimg.color = ColGold;
            gimg.raycastTarget = false;
            var grt = gfill.GetComponent<RectTransform>();
            grt.pivot = new Vector2(0f, 0.5f);
            grt.offsetMin = new Vector2(0f, 0f);
            grt.offsetMax = new Vector2(0f, 0f);
            recBars[i] = gimg;
        }

        var rightHead = CreateLabel(statsPanel.transform, "RH", "【最近 5 局】", 19, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft);
        SetRect(rightHead.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(340f, 88f), new Vector2(520f, 28f));

        statRunRows = new Text[5];
        statBars = new Image[5];
        for (int i = 0; i < 5; i++)
        {
            float y = 44f - i * 42f;

            // 行首竖条：高度按层数（1~5 层 -> 8~38px），底对齐
            var bar = CreateUI("SB" + i, statsPanel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(88f, y), new Vector2(5f, 20f));
            var bimg = bar.AddComponent<Image>();
            bimg.sprite = white;
            bimg.color = Hex("#E8C87A");
            bimg.raycastTarget = false;
            statBars[i] = bimg;

            statRunRows[i] = CreateLabel(statsPanel.transform, "SR" + i, "", 17, FontStyle.Normal,
                ColInk, TextAnchor.MiddleLeft);
            SetRect(statRunRows[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(350f, y), new Vector2(500f, 28f));
        }

        // 底部收集行
        collectText = CreateLabel(statsPanel.transform, "Collect", "", 16, FontStyle.Normal,
            ColGray, TextAnchor.MiddleCenter);
        SetRect(collectText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -196f), new Vector2(1120f, 26f));
    }

    void RefreshStatsTab()
    {
        var d = SaveSystem.Data;
        if (d == null || statValues == null) return;
        SaveSystem.EnsureMetaDefaults(d);

        int total = d.totalRuns;
        float rate = total > 0 ? (100f * d.totalWins / total) : 0f;
        int unlocked = 0;
        for (int i = 0; i < MetaUnlock.Nodes.Length; i++)
            if (MetaUnlock.IsUnlocked(MetaUnlock.Nodes[i].node)) unlocked++;

        if (kpiValues != null)
        {
            kpiValues[0].text = "<color=#8FB8E8>" + d.bestLevel + "</color><size=18><color=#6E7A88> / 5</color></size>";
            kpiValues[1].text = d.totalWins.ToString();
            kpiValues[2].text = d.totalKills.ToString("N0");
        }

        // 【2026-11-01 · 六轮】删掉「平均层数」——runsAtLevel 只累计了 11 局（总局数 205），
        //   按总局数加权算出来是 0.2，属于假数据。换成「平均局时长」：最近 5 局秒数求平均，真实可用。
        int avgKill = d.totalKills / Mathf.Max(1, total);
        float avgTime = 0f;
        {
            int cnt = 0;
            if (d.recentRuns != null)
                for (int i = 0; i < d.recentRuns.Length; i++)
                    if (d.recentRuns[i] != null) { avgTime += d.recentRuns[i].seconds; cnt++; }
            avgTime = cnt > 0 ? avgTime / cnt : 0f;
        }

        statValues[0].text = total.ToString();
        statValues[1].text = "<color=#E8C87A>" + rate.ToString("F0") + "%</color>";
        statValues[2].text = d.bestScore.ToString("N0");
        statValues[3].text = avgKill.ToString("N0");
        statValues[4].text = "<color=#E8C87A>" + d.echo + "</color>";
        statValues[5].text = avgTime > 0 ? FmtTime(avgTime) : "—";

        // ---- 语境行 + 微型量表（第三层：所以呢）
        // 最近 5 局最长
        float longest = 0f;
        int lastKills = 0;
        if (d.recentRuns != null)
        {
            for (int i = 0; i < d.recentRuns.Length; i++)
            {
                var rr2 = d.recentRuns[i];
                if (rr2 == null) continue;
                if (rr2.seconds > longest) longest = rr2.seconds;
                if (i == 0) lastKills = rr2.kills;
            }
        }

        // 下一项解锁
        string nextTxt = "";
        float echoRatio = 0f;
        int nextCost = 0;
        bool allUnlocked = true;
        for (int i = 0; i < MetaUnlock.Nodes.Length; i++)
        {
            if (MetaUnlock.IsUnlocked(MetaUnlock.Nodes[i].node)) continue;
            allUnlocked = false;
            nextCost = MetaUnlock.Nodes[i].cost;
            int lack = Mathf.Max(0, nextCost - d.echo);
            nextTxt = "下一项：" + MetaUnlock.Nodes[i].title + " " + nextCost
                + (lack > 0 ? "（还差 " + lack + "）" : "（已够）");
            echoRatio = nextCost > 0 ? Mathf.Clamp01((float)d.echo / nextCost) : 0f;
            break;
        }
        if (allUnlocked) { nextTxt = "军械库已全解锁"; echoRatio = 1f; }

        if (recCtx != null)
        {
            recCtx[0].text = longest > 0 ? "最近 5 局最长 " + FmtTime(longest) : "还没有记录";
            recCtx[1].text = "目标 20% · 5% 算上手";
            recCtx[2].text = "历史最佳 · 第 " + d.bestLevel + " 层";
            recCtx[3].text = lastKills > 0
                ? "上一局 " + lastKills + (lastKills >= avgKill ? " <color=#8FD18F>↑</color>" : " <color=#C96A5A>↓</color>")
                : "还没有记录";
            recCtx[4].text = nextTxt;
            recCtx[5].text = longest > 0 ? "最近 5 局 · 最长 " + FmtTime(longest) : "还没有记录";
        }

        if (recBars != null)
        {
            // 只有两项有**真实目标**：通关率→20%、残响→下一项解锁价。
            //   其余四项画成空槽（满宽暗色）—— 不编造"目标 200 局"这种假刻度。
            SetRatio(0, 1f, Hex("#232C38"));
            SetRatio(1, Mathf.Clamp01(rate / 20f), Hex("#E8C87A"));
            SetRatio(2, 1f, Hex("#232C38"));
            SetRatio(3, 1f, Hex("#232C38"));
            SetRatio(4, echoRatio, Hex("#E8C87A"));
            SetRatio(5, 1f, Hex("#232C38"));
        }

        if (collectText != null)
            collectText.text = "军械库 <color=#D9B36A>" + unlocked + "</color> / " + MetaUnlock.Nodes.Length
                + "　·　融合图鉴 <color=#D9B36A>" + FusionCodex.Count + "</color> / " + FusionCodex.Total(DB);

        if (statRunRows == null) return;
        int shown = 0;
        if (d.recentRuns != null)
        {
            for (int i = 0; i < d.recentRuns.Length && shown < statRunRows.Length; i++)
            {
                var r = d.recentRuns[i];
                if (r == null) continue;
                string line = "第 <color=#8FB8E8>" + r.level + "</color> 层"
                    + "　<size=16>" + Mathf.RoundToInt(r.seconds) + "s</size>"
                    + "　" + r.kills + " 杀"
                    + "　" + (r.win ? "<color=#E8C87A>通关</color>" : "<color=#7A7670>阵亡</color>")
                    + "　<size=16><color=#8FD18F>+" + r.echo + "</color></size>";
                statRunRows[shown].text = line;
                statRunRows[shown].gameObject.SetActive(true);
                if (statBars != null && statBars[shown] != null)
                {
                    statBars[shown].gameObject.SetActive(true);
                    float h = 8f + Mathf.Clamp(r.level, 1, 5) * 6f;
                    statBars[shown].rectTransform.sizeDelta = new Vector2(5f, h);
                    statBars[shown].color = r.win ? Hex("#E8C87A") : Hex("#54606E");
                }
                shown++;
            }
        }
        for (int i = shown; i < statRunRows.Length; i++)
        {
            statRunRows[i].text = i == 0 ? "<color=#6E6A62>（还没有记录）</color>" : "";
            statRunRows[i].gameObject.SetActive(i == 0);
            if (statBars != null && statBars[i] != null) statBars[i].gameObject.SetActive(false);
        }
    }

    // ------------------------------------------------------------
    // 本局进度（原来靠遮罩透出 HUD，遮罩不透明后必须自己显示）
    // ------------------------------------------------------------

    void RefreshProgress()
    {
        if (progressText == null) return;
        LevelDirector ld = FindObjectOfType<LevelDirector>();
        if (ld == null || !ld.IsRunning)
        {
            progressText.text = "未开局";
            return;
        }
        int lv = ld.WaveLevel > 0 ? ld.WaveLevel : 1;
        progressText.text = "第 <color=#8FB8E8>" + lv + "</color> 关 / 共 " + ld.LevelCount() + " 关"
            + "　波 " + ld.WaveNo + "/" + ld.WaveTotal
            + "　场上 " + ld.AliveEnemies() + " 只";
    }

    // ------------------------------------------------------------
    // 融合页刷新 + 点格子
    // ------------------------------------------------------------

    void Refresh()
    {
        WeaponDatabase db = DB;
        if (db == null || cellTexts == null)
            return;

        for (int r = 0; r < bases.Count; r++)
        {
            for (int c = 0; c < mats.Count; c++)
            {
                int idx = r * mats.Count + c;
                WeaponDefinition w = db.ResolveFusion(bases[r].id, mats[c].id);
                if (w == null)
                {
                    cellImgs[idx].color = ColCellEmpty;
                    cellTexts[idx].text = "";
                    if (cellBtns[idx] != null) cellBtns[idx].interactable = false;
                    continue;
                }
                if (cellBtns[idx] != null) cellBtns[idx].interactable = true;

                if (FusionCodex.Has(w.id))
                {
                    Color cc = w.cardColor;
                    cc.a = 1f;
                    cellImgs[idx].color = cc;
                    cellTexts[idx].text = w.displayName;
                    cellTexts[idx].color = Color.white;
                }
                else
                {
                    cellImgs[idx].color = ColCell;
                    cellTexts[idx].text = "?";
                    cellTexts[idx].color = Hex("#6E7A88");
                }
            }
        }

        detailText.text = "点任意格子查看详情";
    }

    void SetDetail(int r, int c)
    {
        WeaponDatabase db = DB;
        if (db == null || r < 0 || r >= bases.Count || c < 0 || c >= mats.Count)
        {
            Debug.Log("[图鉴·点击] 无效格 r=" + r + " c=" + c + "（db=" + (db != null) + "）");
            return;
        }

        WeaponDefinition w = db.ResolveFusion(bases[r].id, mats[c].id);
        if (w == null)
        {
            detailText.text = "（表里没有这条组合）";
            Debug.Log("[图鉴·点击] r=" + r + " c=" + c + " 无配方");
            return;
        }

        // 【2026-11-01 · 三轮】两行居中：第一行配方与结果，第二行效果说明。
        //   配色全部提亮一档（深蓝灰底上原来的灰压不住）。
        string head = "<color=#EDE7DA>" + bases[r].displayName + "</color>"
            + "<color=#7C8794>　＋　</color>"
            + "<color=#EDE7DA>" + mats[c].displayName + "</color>"
            + "<color=#7C8794>　→　</color>";
        if (FusionCodex.Has(w.id))
            detailText.text = head + "<size=26><b><color=#F5D98F>" + w.displayName + "</color></b></size>"
                + "\n<size=18><color=#C6C2B8>" + w.description.Replace("\n", "　") + "</color></size>";
        else
            detailText.text = head + "<size=26><b><color=#8A857C>？？？</color></b></size>"
                + "\n<size=18><color=#8A857C>还没解锁这条路线 —— 拿到材料后在局内融合一次即可记录</color></size>";

        Debug.Log("[图鉴·点击] r=" + r + " c=" + c + " → " + bases[r].displayName + "+" + mats[c].displayName
            + " = " + (FusionCodex.Has(w.id) ? w.displayName : "？"));
        // GB_CODEX_LOG=1 才打全文（默认只打一行）
        if (System.Environment.GetEnvironmentVariable("GB_CODEX_LOG") == "1")
            Debug.Log("[图鉴·详情全文] " + detailText.text);
    }

    /// <summary>【自测】对第 n 个格子做一次真实射线 + 点击，把命中对象与结果打进日志。</summary>
    void RunClickTest(int n)
    {
        if (cellRects == null || EventSystem.current == null) return;
        int idx = Mathf.Clamp(n * 7 + 3, 0, cellRects.Length - 1);
        RectTransform rt = cellRects[idx];
        if (rt == null) return;

        Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, rt.position);
        var ped = new PointerEventData(EventSystem.current) { position = sp };
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(ped, hits);

        string top = hits.Count > 0 ? hits[0].gameObject.name : "(无)";
        Debug.Log("[图鉴·点击测试] 格#" + idx + " 屏幕点 " + sp.ToString("F0")
            + " 命中顶端=" + top + " 命中数=" + hits.Count);
        if (hits.Count > 0)
            ExecuteEvents.Execute(hits[0].gameObject, ped, ExecuteEvents.pointerClickHandler);
        Debug.Log("[图鉴·点击测试] 触发后详情＝" + (detailText != null ? detailText.text : "null"));
    }

    // ------------------------------------------------------------
    // 小工具
    // ------------------------------------------------------------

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
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.color = color;
        text.alignment = align;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = true;      // 显式表态：本面板全靠富文本上色
        text.raycastTarget = false;
        return text;
    }

    void SetRatio(int i, float r, Color c)
    {
        if (recBars == null || i >= recBars.Length || recBars[i] == null) return;
        recBars[i].color = c;
        recBars[i].rectTransform.sizeDelta = new Vector2(Mathf.Max(0f, RecBarW * r), 0f);
    }

    static string FmtTime(float sec)
    {
        int s = Mathf.RoundToInt(sec);
        return (s / 60) + ":" + (s % 60).ToString("00");
    }

    static Color Hex(string s)
    {
        Color c;
        if (ColorUtility.TryParseHtmlString(s, out c)) return c;
        return Color.magenta;
    }

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
