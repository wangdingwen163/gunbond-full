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

        // ---- 底部详情：紧贴卡片下沿（不是贴着格子）
        detailText = CreateLabel(root.transform, "Detail", "点任意格子查看详情", 21, FontStyle.Normal,
            ColGray, TextAnchor.MiddleLeft);
        SetRect(detailText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -341f), new Vector2(1240f, 30f));
        detailText.horizontalOverflow = HorizontalWrapMode.Wrap;
        detailText.supportRichText = true;

        var close = CreateLabel(root.transform, "Close", "点空白处 / Esc 关闭", 18, FontStyle.Normal,
            Hex("#6E6A62"), TextAnchor.MiddleRight);
        SetRect(close.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -380f), new Vector2(1240f, 26f));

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

            matName[i] = CreateLabel(cell.transform, "N", "", 21, FontStyle.Bold, ColInk, TextAnchor.MiddleLeft);
            SetRect(matName[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-30f, 34f), new Vector2(480f, 30f));

            matStat[i] = CreateLabel(cell.transform, "S", "", 17, FontStyle.Bold, ColRed, TextAnchor.MiddleLeft);
            SetRect(matStat[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-30f, 6f), new Vector2(480f, 26f));

            matDesc[i] = CreateLabel(cell.transform, "D", "", 15, FontStyle.Normal, ColGray, TextAnchor.UpperLeft);
            SetRect(matDesc[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-30f, -30f), new Vector2(480f, 44f));
            matDesc[i].horizontalOverflow = HorizontalWrapMode.Wrap;
        }
    }

    void RefreshMatTab()
    {
        if (matName == null) return;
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
        }
    }

    // ------------------------------------------------------------
    // 战绩页（左右两栏）
    // ------------------------------------------------------------

    void BuildStatsPanel()
    {
        var leftHead = CreateLabel(statsPanel.transform, "LH", "【记录】", 20, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft);
        SetRect(leftHead.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-480f, 205f), new Vector2(240f, 30f));

        string[] labels = { "总局数", "通关", "最高层", "累计击杀", "融合图鉴", "当前残响" };
        statLabels = new Text[labels.Length];
        statValues = new Text[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            float y = 150f - i * 52f;
            statLabels[i] = CreateLabel(statsPanel.transform, "SL" + i, labels[i], 19, FontStyle.Normal,
                ColGray, TextAnchor.MiddleLeft);
            SetRect(statLabels[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-484f, y), new Vector2(232f, 32f));

            statValues[i] = CreateLabel(statsPanel.transform, "SV" + i, "-", 21, FontStyle.Bold,
                ColInk, TextAnchor.MiddleLeft);
            SetRect(statValues[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-240f, y), new Vector2(256f, 32f));
        }

        var rightHead = CreateLabel(statsPanel.transform, "RH", "【最近 5 局】", 20, FontStyle.Bold, ColGold, TextAnchor.MiddleLeft);
        SetRect(rightHead.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(340f, 205f), new Vector2(520f, 30f));

        statRunRows = new Text[5];
        for (int i = 0; i < 5; i++)
        {
            float y = 150f - i * 50f;
            statRunRows[i] = CreateLabel(statsPanel.transform, "SR" + i, "", 18, FontStyle.Normal,
                ColInk, TextAnchor.MiddleLeft);
            SetRect(statRunRows[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(340f, y), new Vector2(520f, 30f));
        }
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

        statValues[0].text = total.ToString();
        statValues[1].text = "<color=#E8C87A>" + d.totalWins + "</color> <size=15><color=#9A968E>" + rate.ToString("F0") + "%</color></size>";
        statValues[2].text = "<color=#8FB8E8>" + d.bestLevel + "</color> <size=15><color=#9A968E>/ 5</color></size>";
        statValues[3].text = d.totalKills.ToString("N0");
        statValues[4].text = FusionCodex.Count + " <size=15><color=#9A968E>种</color></size>";
        statValues[5].text = "<color=#E8C87A>" + d.echo + "</color>";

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
                shown++;
            }
        }
        for (int i = shown; i < statRunRows.Length; i++)
        {
            statRunRows[i].text = i == 0 ? "<color=#6E6A62>（还没有记录）</color>" : "";
            statRunRows[i].gameObject.SetActive(i == 0);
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

        string head = "<color=#D8D2C4>" + bases[r].displayName + "</color>"
            + "<color=#6E6A62>　＋　</color>"
            + "<color=#D8D2C4>" + mats[c].displayName + "</color>"
            + "<color=#6E6A62>　→　</color>";
        if (FusionCodex.Has(w.id))
            detailText.text = head + "<size=24><b><color=#F2E6C8>" + w.displayName + "</color></b></size>"
                + "<color=#6E6A62>　　　</color><color=#B9B6AE>" + w.description.Replace("\n", "　") + "</color>";
        else
            detailText.text = head + "<size=24><b><color=#7A7670>？？？</color></b></size>"
                + "<color=#6E6A62>　　　</color><color=#7A7670>还没解锁这条路线</color>";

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
