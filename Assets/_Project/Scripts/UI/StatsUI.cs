using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【P4-5c · 2026-11-01】档案（统计页）：从封面打开，只读。
///
/// 数据全部来自 SaveData（P4-5a 已真实累计）：
///   totalRuns / totalWins / totalKills / bestLevel / bestScore / echo
///   runsAtLevel[5] / gunUseCount[5] / recentRuns[5]
///
/// 为什么用一整块多行 Text 而不是一堆行元素：
///   行元素要按数量算间距（老坑：写死 y 坐标在 1280 下溢出）；纯文本块天然自适应。
/// </summary>
public class StatsUI : MonoBehaviour
{
    public static StatsUI instance;
    public static bool isOpen;

    GameObject root;
    Text body;
    bool built;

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
    }

    void TryBuild()
    {
        if (built) return;
        built = true;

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
        dim.color = new Color(0f, 0f, 0f, 0.82f);
        dim.raycastTarget = true;

        var card = CreateUI("Card", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(920f, 720f));
        var cardImg = card.AddComponent<Image>();
        cardImg.color = new Color(0.13f, 0.13f, 0.15f, 0.99f);
        var outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.42f, 0.12f, 0.75f);
        outline.effectDistance = new Vector2(2f, -2f);

        var title = Label(card.transform, "Title", "档 案", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(600f, 50f));

        body = Label(card.transform, "Body", "", 22, FontStyle.Normal,
            new Color(0.9f, 0.89f, 0.86f), TextAnchor.UpperLeft);
        SetRect(body.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(820f, 500f));

        var back = CreateUI("Back", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 56f), new Vector2(320f, 60f));
        var backImg = back.AddComponent<Image>();
        backImg.color = new Color(0.28f, 0.28f, 0.3f, 0.95f);
        var btn = back.AddComponent<Button>();
        btn.targetGraphic = backImg;
        btn.onClick.AddListener(Hide);
        var backTxt = Label(back.transform, "T", "返回", 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(backTxt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    public void Show()
    {
        TryBuild();
        if (root == null) return;
        Refresh();
        root.SetActive(true);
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

    void Refresh()
    {
        var d = SaveSystem.Data;
        if (d == null || body == null) return;
        SaveSystem.EnsureMetaDefaults(d);

        var sb = new StringBuilder();
        float rate = d.totalRuns > 0 ? (100f * d.totalWins / d.totalRuns) : 0f;
        sb.AppendLine("总局数 <b>" + d.totalRuns + "</b>　·　通关 <b>" + d.totalWins + "</b> 次（" + rate.ToString("F0") + "%）");
        sb.AppendLine("累计击杀 <b>" + d.totalKills + "</b>　·　最高层 <b>" + d.bestLevel + "</b>　·　最高分 <b>" + d.bestScore + "</b>");
        sb.AppendLine("残响 <b>" + d.echo + "</b>　（在军械库消费）");
        sb.AppendLine();

        sb.AppendLine("<b>每层到达率</b>");
        int maxReach = 1;
        for (int i = 0; i < d.runsAtLevel.Length; i++) if (d.runsAtLevel[i] > maxReach) maxReach = d.runsAtLevel[i];
        for (int i = 0; i < d.runsAtLevel.Length; i++)
        {
            int v = d.runsAtLevel[i];
            int bars = Mathf.Clamp(Mathf.RoundToInt(18f * v / maxReach), 0, 18);
            sb.AppendLine("  第 " + (i + 1) + " 层  " + new string('█', bars) + new string('·', 18 - bars) + "  " + v);
        }
        sb.AppendLine();

        sb.AppendLine("<b>武器使用（局）</b>");
        WeaponDatabase db = Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
        if (db != null && db.starterWeapons != null)
        {
            for (int i = 0; i < db.starterWeapons.Count && i < d.gunUseCount.Length; i++)
            {
                var w = db.starterWeapons[i];
                string nm = w != null ? w.displayName : ("#" + i);
                sb.AppendLine("  " + nm + "　" + d.gunUseCount[i]);
            }
        }
        sb.AppendLine();

        sb.AppendLine("<b>最近 5 局</b>");
        if (d.recentRuns == null || d.recentRuns.Length == 0)
            sb.AppendLine("  （还没有记录）");
        else
        {
            for (int i = 0; i < d.recentRuns.Length; i++)
            {
                var r = d.recentRuns[i];
                if (r == null) continue;
                sb.AppendLine("  第 " + r.level + " 层　" + r.kills + " 杀　" + Mathf.RoundToInt(r.seconds) + "s　"
                    + (r.win ? "通关" : "阵亡") + "　+" + r.echo);
            }
        }
        body.text = sb.ToString();
    }

    // ---------------- 小工具 ----------------

    static GameObject CreateUI(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return go;
    }

    static void SetRect(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static Text Label(Transform parent, string name, string content, int size, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        var t = go.AddComponent<Text>();
        t.font = CjkFont.Get();
        t.text = content;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.supportRichText = true;
        return t;
    }
}
