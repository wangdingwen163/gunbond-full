using UnityEngine;
using UnityEngine.UI;

/// <summary>【P4-13 · B6】档案（统计页）—— 结算页视觉语言。
///
/// 版式用 GB_STATS 切换：A1 / A2 / B1 / B2 / C1 / C2（默认 A1）
///   A1  四格横排（139×58，有底卡，标签 12 / 数值 21）
///   A2  四格无底卡（1px 竖线分隔，标签 13 / 数值 26）
///   B1  单行摘要（17px 一行）
///   B2  2×2 纯文字矩阵（无框）
///   C1  2×2 大格（220×70，上下分层，最近 3 行）
///   C2  2×2 行式格（280×56，左标签右数值，最近 3 行）
///
/// 绘制顺序务必：**先建所有底图，再建所有文字**（同一格先底后字会被后面的格子
/// 在批次里覆盖，之前四格空白就是踩了这个坑）。
/// </summary>
public class StatsUI : MonoBehaviour
{
    public static StatsUI instance;
    public static bool isOpen;

    GameObject root;   // 【S3·B17】删掉未使用的 body（CS0414）
    bool built;

    struct Pal { public Color bg, accent, text, dim; }
    Pal pal;


    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; isOpen = false; }

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("StatsUI");
        instance = go.AddComponent<StatsUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        isOpen = false;
        TryBuild();
        if (root != null) root.SetActive(false);
        L.OnChanged -= OnLangChanged;
        L.OnChanged += OnLangChanged;
    }

    void OnDestroy()
    {
        L.OnChanged -= OnLangChanged;
    }

    /// <summary>【S2-c · 2026-11-25】语言变了：整只重建（本页文案全部在 TryBuild 里拼好的，且带数值）。</summary>
    void OnLangChanged()
    {
        bool wasOpen = isOpen;
        if (root != null) { LTexts.Forget(root.transform); Destroy(root); }
        root = null;
        built = false;
        if (!wasOpen) return;
        TryBuild();
        Show();
    }

    // ---------------------------------------------------------------- 配色
    void LoadPal()
    {
        // 【定稿】结算页 R3 深青，写死不再读环境变量
        pal.bg = new Color(0.043f, 0.102f, 0.110f, 0.96f);
        pal.accent = new Color(0.435f, 0.839f, 0.784f, 1f);
        pal.text = new Color(0.894f, 0.957f, 0.945f, 1f);
        pal.dim = new Color(0.361f, 0.588f, 0.557f, 1f);
    }

    // ---------------------------------------------------------------- 构建
    void TryBuild()
    {
        if (built) return;
        built = true;


        LoadPal();

        Canvas canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 6000;

        CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (gameObject.GetComponent<GraphicRaycaster>() == null)
            gameObject.AddComponent<GraphicRaycaster>();

        root = CreateUI("StatsRoot", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var dim = root.AddComponent<Image>();
        // 【S3·N3】0.90 → 0.99：10% 透过率会让背后的战斗 HUD / 关卡横幅透出来，
        //   被卡片边缘切成「一截深色大字」—— 和军械库 v0.2fh2 同一个病，同一种修法。
        dim.color = new Color(0f, 0f, 0f, 0.99f);
        dim.raycastTarget = true;

        var card = Card(640f, 760f);
        // 【A1 修】标题原来按“距顶”写 −64，但 Lbl 以卡片中心为原点 → 落到卡片中部。改中心坐标 +306
        Header(card.transform, L.T("档 案"), L.T("累计战绩 · 只读"), 306f, 266f, 240f);

        var d = SaveSystem.Data;
        bool empty = d == null || d.totalRuns <= 0;
        int total = empty ? 0 : d.totalRuns;
        int wins = empty ? 0 : d.totalWins;
        int best = empty ? 0 : d.bestScore;
        int kills = empty ? 0 : d.totalKills;
        int echo = empty ? 0 : d.echo;
        int bestLv = empty ? 0 : d.bestLevel;
        float rate = total > 0 ? 100f * wins / total : 0f;
        int unlocked = 0;
        for (int i = 0; i < MetaUnlock.Nodes.Length; i++)
            if (MetaUnlock.IsUnlocked(MetaUnlock.Nodes[i].node)) unlocked++;
        int codex = FusionCodex.Count;

        // 三列英雄
        HeroRow(card.transform,
            new string[] { L.T("总局数"), L.T("通关率"), L.T("最高层") },
            new string[] { empty ? "—" : Fmt(total), empty ? "—" : rate.ToString("F0") + "%",
                           empty ? "—" : L.T("第 {0} 层", bestLv) },
            196f, 150f);

        string[] labels = { L.T("通关次数"), L.T("最高分"), L.T("累计击杀"), L.T("图鉴") };
        string[] values = { empty ? "—" : L.T("{0} 次", wins), empty ? "—" : Fmt(best),
                            empty ? "—" : Fmt(kills), empty ? "—" : L.T("{0} 种", codex) };

        Blocks(card.transform, labels, values, 139f, 58f,
            new float[] { -226.5f, -75.5f, 75.5f, 226.5f }, 76f, 12, 21);

        // 收集两行
        Lbl(card.transform, "CollectHead", L.T("收集"), 15, FontStyle.Bold, pal.accent, TextAnchor.MiddleCenter,
            new Vector2(0f, 12f), new Vector2(520f, 20f));
        Lbl(card.transform, "Collect1", L.T("军械库 {0} / {1}　·　融合图鉴 {2} 种", unlocked, MetaUnlock.Nodes.Length, codex),
            16, FontStyle.Normal, pal.text, TextAnchor.MiddleCenter,
            new Vector2(0f, -18f), new Vector2(560f, 22f));
        Lbl(card.transform, "Collect2", L.T("残响 {0}　·　在封面「军械库」里花", Fmt(echo)),
            15, FontStyle.Normal, pal.dim, TextAnchor.MiddleCenter, new Vector2(0f, -48f), new Vector2(560f, 22f));

        // 最近记录
        const int rows = 5;
        Lbl(card.transform, "RecentHead", L.T("最近 {0} 局", rows), 15, FontStyle.Bold, pal.accent, TextAnchor.MiddleCenter,
            new Vector2(0f, -84f), new Vector2(520f, 20f));
        var list = empty ? new RecentRow[0] : RecentRows(rows);
        if (list.Length == 0)
        {
            Lbl(card.transform, "RecentEmpty", empty ? L.T("还没有战绩　打完一局再回来看") : L.T("（还没有记录）"),
                16, FontStyle.Normal, pal.dim, TextAnchor.MiddleCenter, new Vector2(0f, -156f), new Vector2(600f, 22f));
        }
        else
        {
            for (int i = 0; i < list.Length; i++)
                Lbl(card.transform, "RLine" + i, list[i].text, 15, FontStyle.Normal,
                    list[i].win ? pal.accent : pal.dim, TextAnchor.MiddleCenter,
                    new Vector2(0f, -114f - i * 26f), new Vector2(600f, 20f));
        }

        BackButton(card.transform, new Vector2(0f, -296f), 280f, 48f);

        Debug.Log("[档案] 定稿A1 · 深青" + (empty ? " · 空态" : " · 有数据"));
    }

    // ============================================================ 四格（两遍：先底图，再文字）
    void Blocks(Transform card, string[] labels, string[] values,
        float w, float h, float[] cx, float y, int lblSize, int valSize)
    {
        int n = 4;
        float[] xs = cx;
        float[] yy = new float[n];
        for (int i = 0; i < n; i++) yy[i] = y;

        // 第一遍：所有底图
        for (int i = 0; i < n; i++)
        {
            var box = CreateUI("Box" + i, card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(xs[i], yy[i]), new Vector2(w, h));
            var img = box.AddComponent<Image>();
            img.sprite = UITheme.Rounded(32, 32, 9f);
            img.type = Image.Type.Sliced;
            img.color = new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.10f);
            img.raycastTarget = false;
        }

        // 第二遍：所有文字（保证在底图之上）
        for (int i = 0; i < n; i++)
        {
            // 【A1 修】原先是按格子高度比例算（±h*0.25 / −h*0.17）→ 只差 0.4px，压在一起。
            //   现在写死：标签 +20、数值 −15，两者相隔约 11px（格高 58 内仍居中）
            Lbl(card, "BL" + i, labels[i], lblSize, FontStyle.Normal, pal.dim, TextAnchor.MiddleCenter,
                new Vector2(xs[i], yy[i] + 20f), new Vector2(w - 8f, 18f));
            Lbl(card, "BV" + i, values[i], valSize, FontStyle.Bold, pal.text, TextAnchor.MiddleCenter,
                new Vector2(xs[i], yy[i] - 15f), new Vector2(w - 8f, 30f));
        }
    }

    // ---------------------------------------------------------------- 组件
    GameObject Card(float w, float h)
    {
        var card = CreateUI("Card", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(w, h));
        var img = card.AddComponent<Image>();
        img.sprite = UITheme.Rounded(64, 64, UITheme.RadiusL);
        img.type = Image.Type.Sliced;
        img.color = pal.bg;
        var ol = card.AddComponent<Outline>();
        ol.effectColor = new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.35f);
        ol.effectDistance = new Vector2(1f, -1f);
        return card;
    }

    void Header(Transform card, string title, string sub, float yTitle, float ySub, float yRule)
    {
        Lbl(card, "Title", title, 38, FontStyle.Bold, pal.text, TextAnchor.MiddleCenter,
            new Vector2(0f, yTitle), new Vector2(560f, 52f));
        Lbl(card, "Sub", sub, 15, FontStyle.Normal, pal.dim, TextAnchor.MiddleCenter,
            new Vector2(0f, ySub), new Vector2(560f, 24f));
        var rule = CreateUI("TitleRule", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, yRule), new Vector2(420f, 1f));
        var ri = rule.AddComponent<Image>();
        ri.color = new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.45f);
        ri.raycastTarget = false;
    }

    void HeroRow(Transform card, string[] labels, string[] values, float yLabel, float yValue)
    {
        float[] cx = { -190f, 0f, 190f };
        for (int k = 0; k < 3; k++)
        {
            Lbl(card, "HL" + k, labels[k], 15, FontStyle.Normal, pal.dim, TextAnchor.MiddleCenter,
                new Vector2(cx[k], yLabel), new Vector2(180f, 20f));
            Lbl(card, "HV" + k, values[k], 34, FontStyle.Bold, pal.accent, TextAnchor.MiddleCenter,
                new Vector2(cx[k], yValue), new Vector2(180f, 52f));
        }
        for (int k = 0; k < 2; k++)
        {
            var vd = CreateUI("HeroDiv" + k, card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(k == 0 ? -95f : 95f, yValue + 24f), new Vector2(1f, 64f));
            var vi = vd.AddComponent<Image>();
            vi.color = new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.18f);
            vi.raycastTarget = false;
        }
    }

    void BackButton(Transform card, Vector2 pos, float w, float h)
    {
        var go = CreateUI("Back", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(w, h));
        var img = go.AddComponent<Image>();
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        UIButtons.Style(btn, img, L.T("返回"), 22f);
        btn.onClick.AddListener(Hide);
        Lbl(go.transform, "T", L.T("返回"), 22, FontStyle.Bold, UITheme.TextSecondary, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.zero, true);
    }

    struct RecentRow { public string text; public bool win; }

    RecentRow[] RecentRows(int max)
    {
        var d = SaveSystem.Data;
        if (d == null || d.recentRuns == null) return new RecentRow[0];
        var list = new System.Collections.Generic.List<RecentRow>();
        for (int i = 0; i < d.recentRuns.Length && list.Count < max; i++)
        {
            var r = d.recentRuns[i];
            if (r == null) continue;
            RecentRow row;
            row.text = L.T("第 {0} 层　{1} 杀　{2}s　{3}　+{4}", r.level, r.kills, Mathf.RoundToInt(r.seconds),
                r.win ? L.T("通关") : L.T("阵亡"), r.echo);
            row.win = r.win;
            list.Add(row);
        }
        return list.ToArray();
    }

    static string Fmt(int v) { return v.ToString("N0"); }

    // ---------------------------------------------------------------- 开关
    public void Show()
    {
        TryBuild();
        if (root == null) return;
        root.SetActive(true);
        PanelFade.In(root);   // 【C3】0.15s 淡入 + 上浮 12px
        isOpen = true;
        UiSfx.Open();
        Debug.Log("[档案] 打开");
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
        isOpen = false;
        UiSfx.Close();
    }

    /// <summary>【A 包】战绩正文 —— 图鉴「战绩」tab 复用这一份。</summary>
    public static string BuildText()
    {
        var d = SaveSystem.Data;
        if (d == null) return "";
        SaveSystem.EnsureMetaDefaults(d);

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<b>这里是你的历史战绩</b> —— 看你打得怎么样、还差多少收集。");
        sb.AppendLine();
        int total = d.totalRuns;
        float rate = total > 0 ? (100f * d.totalWins / total) : 0f;
        sb.AppendLine("<color=#d8b45a><b>【总览】</b></color>");
        sb.AppendLine("  总局数　<b>" + total + "</b>　·　通关　<b>" + d.totalWins + "</b> 次（" + rate.ToString("F0") + "%）");
        sb.AppendLine("  最高层　<b>" + d.bestLevel + "</b>　·　最高分　<b>" + d.bestScore + "</b>　·　累计击杀　<b>" + d.totalKills + "</b>");
        sb.AppendLine();

        int unlocked = 0;
        for (int i = 0; i < MetaUnlock.Nodes.Length; i++)
            if (MetaUnlock.IsUnlocked(MetaUnlock.Nodes[i].node)) unlocked++;
        sb.AppendLine("<color=#d8b45a><b>【收集】</b></color>");
        sb.AppendLine("  军械库解锁　<b>" + unlocked + " / " + MetaUnlock.Nodes.Length + "</b>　（残响 " + d.echo + "，在封面「军械库」里花）");
        sb.AppendLine("  融合图鉴　<b>" + FusionCodex.Count + "</b> 种已发现");
        sb.AppendLine();
        sb.AppendLine("<color=#d8b45a><b>【残响】</b></color>");
        sb.AppendLine("  当前 <b>" + d.echo + "</b>　（层数×40 + 击杀×0.5 + 通关 120）");
        sb.AppendLine();
        sb.AppendLine("<color=#d8b45a><b>【最近 5 局】</b></color>");
        if (d.recentRuns == null || d.recentRuns.Length == 0)
            sb.AppendLine("  <color=#777>（还没有记录）</color>");
        else
        {
            bool any = false;
            for (int i = 0; i < d.recentRuns.Length; i++)
            {
                var r = d.recentRuns[i];
                if (r == null) continue;
                any = true;
                sb.AppendLine("  第 " + r.level + " 层　" + r.kills + " 杀　" + Mathf.RoundToInt(r.seconds) + "s　"
                    + (r.win ? "<color=#8fd18f>通关</color>" : "阵亡") + "　+" + r.echo);
            }
            if (!any) sb.AppendLine("  <color=#777>（还没有记录）</color>");
        }
        return sb.ToString();
    }

    // ---------------------------------------------------------------- 小工具
    Text Lbl(Transform parent, string name, string content, int size, FontStyle style, Color color,
        TextAnchor align, Vector2 pos, Vector2 sz, bool stretch = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        if (stretch)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
        else
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = sz;
        }
        var t = go.AddComponent<Text>();
        t.font = CjkFont.Get();
        t.text = content;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    GameObject CreateUI(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }
}
