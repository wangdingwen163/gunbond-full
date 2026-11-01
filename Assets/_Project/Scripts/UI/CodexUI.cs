using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P2-C3】融合图鉴面板：5 行（基础枪）× 6 列（材料）。
///
///   * 已发现 → 用该武器的 cardColor 上色 + 显示名字
///   * 未发现 → 灰底 + `?`（但**行列标题照常显示** → 知道"存在这种组合"才有动力试）
///   * 点任意格子 → 底部显示详情；未发现的格只露「基础枪 + 材料」，藏住结果名
///
/// 入口：暂停菜单的「融合图鉴」按钮（叠在暂停面板之上，sortingOrder 更高）。
/// 关闭：点空白处 / 右上角关闭按钮 / Esc。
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

    const float CellW = 168f, CellH = 76f, GapX = 8f, GapY = 10f;
    const float RowLabelW = 160f;
    const float GridW = 1240f, GridH = 520f;

    GameObject root;
    GameObject grid;
    // 【P4-5c】三 tab：融合（原有网格）/ 敌人 / 词条
    GameObject enemyPanel, matPanel, statsPanel;
    Text enemyText, matText, statsText;
    Button[] tabBtns;
    Text countText;
    Text detailText;
    Font font;
    Sprite white;
    bool built;

    readonly List<WeaponDefinition> bases = new List<WeaponDefinition>();
    readonly List<FusionMaterial> mats = new List<FusionMaterial>();
    Text[] cellTexts;
    Image[] cellImgs;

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
    }

    public void Show()
    {
        Collect();
        if (!built)
            TryBuild();
        if (!built || root == null)
            return;

        Refresh();
        ShowTab(0);   // 【P4-5c】每次打开回到「融合」页
        root.SetActive(true);
        UiSfx.Open();   // 【P2.5-80】
    }

    /// <summary>【P4-5c】切换 tab：0=融合 1=敌人 2=词条</summary>
    public void ShowTab(int tab)
    {
        if (grid == null) return;
        grid.SetActive(tab == 0);
        if (enemyPanel != null) enemyPanel.SetActive(tab == 1);
        if (matPanel != null) matPanel.SetActive(tab == 2);
        if (statsPanel != null) statsPanel.SetActive(tab == 3);
        if (tab == 1) RefreshEnemyTab();
        if (tab == 2) RefreshMatTab();
        if (tab == 3 && statsText != null) statsText.text = StatsUI.BuildText();

        if (countText != null)
        {
            if (tab == 0) countText.text = "";
            else if (tab == 1) countText.text = "已遇到 " + SeenEnemyCount() + " / 3 类（含首领另计）";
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

    void RefreshEnemyTab()
    {
        if (enemyText == null) return;
        string[] names = { "兔 · 突袭兵", "熊 · 盾卫 / 法师 / 召唤者", "象 · 巨像" };
        string[] tips =
        {
            "成群、跑得快；先清边缘，别被绕后",
            "盾兵要绕后打（正面减伤 60%）；法师优先点掉",
            "免疫控制（冰冻/减速无效）+ 骨甲（每次受伤先扣 3）⇒ 换高单发或穿透"
        };
        string[] firstSeen = { "第 1 层", "第 2 层", "第 2 层（分波起）" };

        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < 3; i++)
        {
            bool seen = MetaProgress.EnemySeen((EnemyKind)i);
            sb.AppendLine("<b>" + (seen ? names[i] : "？？？　（未遇到）") + "</b>");
            if (seen)
            {
                sb.AppendLine("　首次： " + firstSeen[i]);
                sb.AppendLine("　<color=#c8b06a>打法： " + tips[i] + "</color>");
            }
            else
            {
                sb.AppendLine("　<color=#777>继续通关就会遇到</color>");
            }
            sb.AppendLine();
        }
        enemyText.text = sb.ToString();
    }

    void RefreshMatTab()
    {
        if (matText == null) return;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < mats.Count; i++)
        {
            var m = mats[i];
            if (m == null) continue;
            bool unlocked = MetaUnlock.IsMaterialUnlocked(m.id);
            sb.AppendLine("<b>" + m.displayName + "</b>　"
                + (unlocked ? "<color=#8fd18f>已解锁</color>" : "<color=#c96a5a>未解锁（军械库）</color>"));
            if (!string.IsNullOrEmpty(m.description))
                sb.AppendLine("　" + m.description);
            sb.AppendLine();
        }
        matText.text = sb.ToString();
    }

    public void Hide()
    {
        if (root != null)
            root.SetActive(false);
        UiSfx.Close();   // 【P2.5-80】
        // 【P3-8】图鉴是从暂停菜单打开的：关图鉴要把暂停面板恢复回来
        if (PauseMenu.instance != null)
            PauseMenu.instance.OnCodexClosed();
    }

    // ------------------------------------------------------------
    // 数据
    // ------------------------------------------------------------

    /// <summary>行 = 配方里出现过的基础枪（按表顺序）；列 = 材料表顺序。</summary>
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
        dim.color = new Color(0.03f, 0.03f, 0.04f, 0.90f);
        dim.raycastTarget = true;

        // 点空白处关闭
        var dimBtn = root.AddComponent<Button>();
        dimBtn.targetGraphic = dim;
        dimBtn.transition = Selectable.Transition.None;
        dimBtn.onClick.AddListener(Hide);

        var title = CreateLabel(root.transform, "Title", "融合图鉴", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(900f, 50f));

        countText = CreateLabel(root.transform, "Count", "", 24, FontStyle.Bold, new Color(0.95f, 0.78f, 0.35f), TextAnchor.MiddleCenter);
        SetRect(countText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(900f, 34f));

        // 【P4-5c】tab 条
        // 【A 包】3 -> 4 个 tab（档案并进来当「战绩」）
        tabBtns = new Button[4];
        string[] tabNames = { "融合", "敌人", "词条", "战绩" };
        for (int i = 0; i < 4; i++)
        {
            int idx = i;
            var tb = CreateUI("Tab" + i, root.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-300f + i * 200f, -128f), new Vector2(185f, 44f));
            var timg = tb.AddComponent<Image>();
            timg.sprite = white;
            timg.color = new Color(0.22f, 0.22f, 0.25f, 0.95f);
            var tbtn = tb.AddComponent<Button>();
            tbtn.targetGraphic = timg;
            tbtn.onClick.AddListener(() => ShowTab(idx));
            var ttxt = CreateLabel(tb.transform, "T", tabNames[i], 22, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            SetRect(ttxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            tabBtns[i] = tbtn;
        }

        grid = CreateUI("Grid", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 8f), new Vector2(GridW, GridH));

        // 敌人 / 词条 两个文本面板（与网格同区，互斥显示）
        enemyPanel = CreateUI("EnemyPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 8f), new Vector2(GridW, GridH));
        enemyText = CreateLabel(enemyPanel.transform, "T", "", 24, FontStyle.Normal,
            new Color(0.9f, 0.89f, 0.86f), TextAnchor.UpperLeft);
        SetRect(enemyText.rectTransform, Vector2.zero, Vector2.one, new Vector2(40f, 0f), new Vector2(-80f, 0f));

        matPanel = CreateUI("MatPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 8f), new Vector2(GridW, GridH));
        matText = CreateLabel(matPanel.transform, "T", "", 24, FontStyle.Normal,
            new Color(0.9f, 0.89f, 0.86f), TextAnchor.UpperLeft);
        SetRect(matText.rectTransform, Vector2.zero, Vector2.one, new Vector2(40f, 0f), new Vector2(-80f, 0f));

        statsPanel = CreateUI("StatsPanel", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 8f), new Vector2(GridW, GridH));
        statsText = CreateLabel(statsPanel.transform, "T", "", 21, FontStyle.Normal,
            new Color(0.9f, 0.89f, 0.86f), TextAnchor.UpperLeft);
        SetRect(statsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(50f, -10f), new Vector2(-100f, -20f));

        enemyPanel.SetActive(false);
        matPanel.SetActive(false);
        statsPanel.SetActive(false);

        float halfW = GridW * 0.5f;
        float halfH = GridH * 0.5f;
        float rowLabelX = -halfW + RowLabelW * 0.5f;
        float colHeaderY = halfH - 20f;
        float firstRowY = colHeaderY - 34f - CellH * 0.5f;

        // 列标题（材料名）
        for (int c = 0; c < mats.Count; c++)
        {
            var t = CreateLabel(grid.transform, "ColHead" + c, mats[c].displayName, 20, FontStyle.Bold,
                new Color(0.85f, 0.88f, 0.95f), TextAnchor.MiddleCenter);
            SetRect(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(CellX(c, halfW), colHeaderY), new Vector2(CellW, 32f));
        }

        cellTexts = new Text[bases.Count * mats.Count];
        cellImgs = new Image[cellTexts.Length];

        for (int r = 0; r < bases.Count; r++)
        {
            float y = firstRowY - r * (CellH + GapY);

            var row = CreateLabel(grid.transform, "RowHead" + r, bases[r].displayName, 22, FontStyle.Bold,
                new Color(0.95f, 0.9f, 0.8f), TextAnchor.MiddleRight);
            SetRect(row.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(rowLabelX, y), new Vector2(RowLabelW - 14f, CellH));

            for (int c = 0; c < mats.Count; c++)
            {
                int idx = r * mats.Count + c;
                int rr = r, cc = c;

                var cell = CreateUI("Cell" + rr + "_" + cc, grid.transform, new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f), new Vector2(CellX(c, halfW), y), new Vector2(CellW, CellH));

                var img = cell.AddComponent<Image>();
                img.sprite = white;
                img.color = new Color(0.15f, 0.15f, 0.17f, 0.95f);
                cellImgs[idx] = img;

                var btn = cell.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => SetDetail(rr, cc));

                var txt = CreateLabel(cell.transform, "T", "?", 20, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
                SetRect(txt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                txt.rectTransform.offsetMin = new Vector2(4f, 2f);
                txt.rectTransform.offsetMax = new Vector2(-4f, -2f);
                txt.horizontalOverflow = HorizontalWrapMode.Wrap;
                cellTexts[idx] = txt;
            }
        }

        detailText = CreateLabel(root.transform, "Detail", "点任意格子查看详情", 22, FontStyle.Normal,
            new Color(0.88f, 0.88f, 0.88f), TextAnchor.MiddleCenter);
        SetRect(detailText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 64f), new Vector2(1200f, 36f));

        var close = CreateLabel(root.transform, "Close", "点空白处 / Esc 关闭", 20, FontStyle.Normal,
            new Color(0.7f, 0.7f, 0.72f), TextAnchor.MiddleCenter);
        SetRect(close.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 28f), new Vector2(900f, 30f));

        root.SetActive(false);
        built = true;
    }

    static float CellX(int c, float halfW)
    {
        return -halfW + RowLabelW + 10f + c * (CellW + GapX) + CellW * 0.5f;
    }

    // ------------------------------------------------------------
    // 刷新
    // ------------------------------------------------------------

    void Refresh()
    {
        WeaponDatabase db = DB;
        if (db == null || cellTexts == null)
            return;

        countText.text = "已发现 " + FusionCodex.Count + " / " + FusionCodex.Total(db);

        for (int r = 0; r < bases.Count; r++)
        {
            for (int c = 0; c < mats.Count; c++)
            {
                int idx = r * mats.Count + c;
                WeaponDefinition w = db.ResolveFusion(bases[r].id, mats[c].id);
                if (w == null)
                {
                    // 表里没有这条组合 → 画成不可点的空位
                    cellImgs[idx].color = new Color(0.10f, 0.10f, 0.11f, 0.5f);
                    cellTexts[idx].text = "—";
                    cellTexts[idx].color = new Color(0.45f, 0.45f, 0.45f);
                    continue;
                }

                if (FusionCodex.Has(w.id))
                {
                    Color cc = w.cardColor;
                    cc.a = 0.95f;
                    cellImgs[idx].color = cc;
                    cellTexts[idx].text = w.displayName;
                    cellTexts[idx].color = Color.white;
                }
                else
                {
                    cellImgs[idx].color = new Color(0.17f, 0.17f, 0.19f, 0.95f);
                    cellTexts[idx].text = "?";
                    cellTexts[idx].color = new Color(0.55f, 0.55f, 0.58f);
                }
            }
        }

        detailText.text = "点任意格子查看详情";
    }

    void SetDetail(int r, int c)
    {
        WeaponDatabase db = DB;
        if (db == null || r < 0 || r >= bases.Count || c < 0 || c >= mats.Count)
            return;

        WeaponDefinition w = db.ResolveFusion(bases[r].id, mats[c].id);
        if (w == null)
        {
            detailText.text = "（表里没有这条组合）";
            return;
        }

        if (FusionCodex.Has(w.id))
            detailText.text = "<b>" + w.displayName + "</b>　" + w.description.Replace("\n", "　");
        else
            detailText.text = "未发现 —— " + bases[r].displayName + " ＋ " + mats[c].displayName;
    }

    // ------------------------------------------------------------
    // 小工具（与其它 UI 保持一致）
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
        text.raycastTarget = false;
        return text;
    }

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }
}
