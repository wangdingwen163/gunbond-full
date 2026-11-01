using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【A 包 · 2026-11-01】军械库（独立面板）。
///
/// 为什么从 CoverUI 里拆出来：
///   原来它挂在**封面 panel 下面** —— 封面一关，它就跟着关。结算屏想「去军械库」
///   只能先回封面（2 步）。现在它是自己的 Canvas（order 5500），封面 / 结算屏 /
///   将来的暂停菜单都能直接开，互不影响。
///
/// 版面（都是硬边界，不算中心点）：
///   卡片 1040x800 ｜ 行宽 960 ｜ 行高 58 ｜ 间距 8
///   三槽：左 24~600（类型标签+名称+说明）｜ 中 600~780 右对齐（价格/状态）
///        右 800~960（按钮 150x44，锚在行右端）
///   底部 96px 安全带放「返回」，永不被最后一行顶到。
///
/// 排序：**按残响价格升序** —— 解锁树本身就是按门槛递进，升序天然就是「下一步买什么」。
/// </summary>
public class ArmoryUI : MonoBehaviour
{
    public static ArmoryUI instance;
    public static bool isOpen;

    const float CardW = 1040f, CardH = 800f;
    const float RowW = 960f, RowH = 58f, RowGap = 8f, RowTop = -176f;

    GameObject root;
    Text echoText, hintText, confirmText;
    Text[] titleTexts, descTexts, midTexts, btnTexts, tagTexts;
    Image[] rowImgs, btnImgs;
    Button[] btnS;
    MetaUnlock.NodeInfo[] order;     // 价格升序后的节点
    bool dumped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; isOpen = false; }

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("ArmoryUI");
        instance = go.AddComponent<ArmoryUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
        if (root != null) root.SetActive(false);
    }

    // ---------------------------------------------------------------- 建
    void Build()
    {
        Canvas canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 6500;   // 压过结算屏(6000)：结算里点「去军械库」要盖在上面

        var sc = gameObject.GetComponent<CanvasScaler>();
        if (sc == null) sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1600f, 900f);
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        sc.matchWidthOrHeight = 0.5f;

        if (gameObject.GetComponent<GraphicRaycaster>() == null)
            gameObject.AddComponent<GraphicRaycaster>();

        root = NewUI("ArmoryRoot", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var dim = root.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.82f);
        dim.raycastTarget = true;

        var card = NewUI("Card", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(CardW, CardH));
        var cardImg = card.AddComponent<Image>();
        cardImg.color = new Color(0.12f, 0.12f, 0.14f, 0.99f);
        var ol = card.AddComponent<Outline>();
        ol.effectColor = new Color(0.85f, 0.42f, 0.12f, 0.7f);
        ol.effectDistance = new Vector2(2f, -2f);
        cardImg.raycastTarget = true;

        var title = Lab(card.transform, "Title", "军械库", 36, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        Rect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -44f), new Vector2(500f, 44f));

        echoText = Lab(card.transform, "Echo", "", 26, FontStyle.Bold, new Color(0.95f, 0.80f, 0.35f), TextAnchor.MiddleCenter);
        Rect(echoText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(600f, 32f));

        hintText = Lab(card.transform, "Hint",
            "残响是每局结束按进度折算给你的，只能在这里花，不会消失。　点「解锁」立刻生效，不会扣两次。",
            18, FontStyle.Normal, new Color(0.66f, 0.64f, 0.60f), TextAnchor.MiddleCenter);
        Rect(hintText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(940f, 26f));

        // 价格升序
        var list = new List<MetaUnlock.NodeInfo>(MetaUnlock.Nodes);
        list.Sort((a, b) => a.cost.CompareTo(b.cost));
        order = list.ToArray();

        int n = order.Length;
        titleTexts = new Text[n]; descTexts = new Text[n]; midTexts = new Text[n];
        btnTexts = new Text[n]; tagTexts = new Text[n];
        rowImgs = new Image[n]; btnImgs = new Image[n]; btnS = new Button[n];

        for (int i = 0; i < n; i++)
        {
            var info = order[i];
            var row = NewUI("Row" + i, card.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, RowTop - i * (RowH + RowGap)), new Vector2(RowW, RowH));
            var rimg = row.AddComponent<Image>();
            rimg.color = new Color(0.18f, 0.18f, 0.21f, 0.92f);
            rimg.raycastTarget = false;
            rowImgs[i] = rimg;

            // 左槽：类型标签 + 名称 + 说明
            string tag = TagOf(info.node);
            Color tagCol = tag == "枪" ? new Color(0.95f, 0.72f, 0.35f)
                         : (tag == "材料" ? new Color(0.55f, 0.85f, 0.95f) : new Color(0.85f, 0.55f, 0.85f));
            tagTexts[i] = Lab(row.transform, "Tag", tag, 17, FontStyle.Bold, tagCol, TextAnchor.MiddleLeft);
            // ★ 锚点 (0,0.5) 时 anchoredPosition 是「矩形中心」相对行左边缘的偏移，
            //   所以中心 = 左边距 + 半宽。写 40 会让文字从 -12 起（压到行外）。
            Rect(tagTexts[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(50f, 0f), new Vector2(52f, 22f));

            titleTexts[i] = Lab(row.transform, "T", info.title, 23, FontStyle.Bold, Color.white, TextAnchor.MiddleLeft);
            Rect(titleTexts[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(294f, 11f), new Vector2(420f, 26f));

            descTexts[i] = Lab(row.transform, "D", info.desc, 17, FontStyle.Normal, new Color(0.62f, 0.62f, 0.62f), TextAnchor.MiddleLeft);
            Rect(descTexts[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(294f, -13f), new Vector2(420f, 22f));

            // 中槽：价格 / 状态（右对齐，终点固定）
            midTexts[i] = Lab(row.transform, "M", "", 20, FontStyle.Bold, new Color(0.95f, 0.85f, 0.55f), TextAnchor.MiddleRight);
            // 中槽右边缘离行右 180（按钮左边缘在 321）⇒ 中间留 21 设计像素硬间隔
            Rect(midTexts[i].rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-270f, 0f), new Vector2(180f, 26f));

            // 右槽：按钮锚在行右端
            var go2 = NewUI("Btn", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-84f, 0f), new Vector2(150f, 44f));
            var bimg = go2.AddComponent<Image>();
            bimg.color = new Color(0.72f, 0.28f, 0.08f, 0.95f);
            btnImgs[i] = bimg;
            var btn = go2.AddComponent<Button>();
            btn.targetGraphic = bimg;
            int cap = i;
            btn.onClick.AddListener(() => Buy(cap));
            btnS[i] = btn;
            btnTexts[i] = Lab(go2.transform, "L", "解锁", 19, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
            Rect(btnTexts[i].rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        // 【B 包】解锁确认行：买完立刻告诉玩家「东西去哪了」
        confirmText = Lab(card.transform, "Confirm", "", 20, FontStyle.Bold,
            new Color(0.60f, 0.92f, 0.60f), TextAnchor.MiddleCenter);
        Rect(confirmText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 118f), new Vector2(900f, 26f));

        // 底部 96px 安全带
        var back = NewUI("Back", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 52f), new Vector2(320f, 56f));
        var bimg2 = back.AddComponent<Image>();
        bimg2.color = new Color(0.27f, 0.27f, 0.29f, 0.95f);
        var btnB = back.AddComponent<Button>();
        btnB.targetGraphic = bimg2;
        btnB.onClick.AddListener(Hide);
        var bt = Lab(back.transform, "T", "返回", 23, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        Rect(bt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
    }

    static string TagOf(UnlockNode n)
    {
        if (n == UnlockNode.GunGL || n == UnlockNode.GunSR || n == UnlockNode.GunFT) return "枪";
        if (n == UnlockNode.MatBurn || n == UnlockNode.MatFrost) return "材料";
        return "难度";
    }

    // ---------------------------------------------------------------- 显示
    public void Show()
    {
        if (root == null) Build();
        Refresh();
        root.SetActive(true);
        isOpen = true;
        UiSfx.Open();
        Debug.Log("[军械库] 打开（残响 " + SaveSystem.Data.echo + "）");
        if (System.Environment.GetEnvironmentVariable("GB_ARMORY") == "1") DumpLayout();
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
        isOpen = false;
        UiSfx.Close();
    }

    void Buy(int idx)
    {
        if (order == null || idx < 0 || idx >= order.Length) return;
        string msg;
        bool ok = MetaUnlock.TryUnlock(order[idx].node, out msg);
        Debug.Log("[军械库] " + order[idx].title + " -> " + msg);
        if (!ok) UiSfx.Click();
        Refresh();

        // 【B 包】说清"去哪找"：解锁只给选择权，玩家得知道下一局能看到
        if (ok && confirmText != null)
        {
            string where = TagOf(order[idx].node) == "难度"
                ? "已加入：军械库上方「难度」行（下次开局生效）"
                : (TagOf(order[idx].node) == "枪"
                    ? "已加入：开局选枪（下次开局就能选到）"
                    : "已加入：合成界面（下次开局可用）");
            confirmText.text = "✓ " + order[idx].title + "　" + where;
        }
    }

    void Refresh()
    {
        var d = SaveSystem.Data;
        if (d == null || echoText == null) return;
        SaveSystem.EnsureMetaDefaults(d);
        echoText.text = "残响 " + d.echo;

        // 第一个「买得起且未解锁」的节点：常驻高亮（不是闪一下就没了）
        int firstAfford = -1;
        for (int i = 0; i < order.Length; i++)
        {
            if (!MetaUnlock.IsUnlocked(order[i].node) && d.echo >= order[i].cost) { firstAfford = i; break; }
        }

        for (int i = 0; i < order.Length; i++)
        {
            bool has = MetaUnlock.IsUnlocked(order[i].node);
            int cost = order[i].cost;
            bool afford = !has && d.echo >= cost;

            if (has)
            {
                rowImgs[i].color = new Color(0.14f, 0.20f, 0.15f, 0.92f);
                midTexts[i].text = "已解锁";
                midTexts[i].color = new Color(0.55f, 0.85f, 0.55f);
                btnImgs[i].color = new Color(0.20f, 0.34f, 0.22f, 0.95f);
                btnS[i].interactable = false;
                btnTexts[i].text = "已解锁";
            }
            else if (afford)
            {
                rowImgs[i].color = new Color(0.26f, 0.22f, 0.16f, 0.95f);
                midTexts[i].text = cost + " 残响";
                midTexts[i].color = new Color(0.95f, 0.85f, 0.55f);
                btnImgs[i].color = new Color(0.78f, 0.34f, 0.08f, 0.98f);
                btnS[i].interactable = true;
                btnTexts[i].text = "解锁";
            }
            else
            {
                rowImgs[i].color = new Color(0.16f, 0.16f, 0.18f, 0.88f);
                midTexts[i].text = cost + " 残响（还差 " + (cost - d.echo) + "）";
                midTexts[i].color = new Color(0.60f, 0.58f, 0.54f);
                btnImgs[i].color = new Color(0.30f, 0.30f, 0.32f, 0.9f);
                btnS[i].interactable = false;
                btnTexts[i].text = "解锁";
            }

            // 首入高亮：左侧橙色竖条（用 tag 前面的留白做不了，就调 tag 颜色 + 行描边）
            if (i == firstAfford)
            {
                rowImgs[i].color = new Color(0.34f, 0.27f, 0.15f, 0.98f);
                midTexts[i].color = new Color(1f, 0.92f, 0.62f);
            }
        }
    }

    /// <summary>自证：把每行三槽的**屏幕坐标**打出来 —— 光看截图分不清"按钮压字"还是"我看错了"。</summary>
    void DumpLayout()
    {
        if (dumped || order == null) return;
        dumped = true;
        for (int i = 0; i < order.Length; i++)
        {
            float tr = MaxX(titleTexts[i].rectTransform);
            float dr = MaxX(descTexts[i].rectTransform);
            float mr = MaxX(midTexts[i].rectTransform);
            float bl = MinX(btnS[i].GetComponent<RectTransform>());
            Debug.Log("[军械库·槽位] 行" + (i + 1) + " "
                + order[i].title.PadRight(6)
                + " 标题右=" + tr.ToString("F0")
                + " 说明右=" + dr.ToString("F0")
                + " 中槽右=" + mr.ToString("F0")
                + " 按钮左=" + bl.ToString("F0")
                + " 间隙=" + (bl - Mathf.Max(mr, Mathf.Max(tr, dr))).ToString("F0")
                + ((bl - Mathf.Max(mr, Mathf.Max(tr, dr)) > 8f) ? " OK" : "  !!太近"));
        }
    }

    static float MinX(RectTransform rt)
    {
        var v = new Vector3[4]; rt.GetWorldCorners(v);
        return Mathf.Min(Mathf.Min(v[0].x, v[1].x), Mathf.Min(v[2].x, v[3].x));
    }

    static float MaxX(RectTransform rt)
    {
        var v = new Vector3[4]; rt.GetWorldCorners(v);
        return Mathf.Max(Mathf.Max(v[0].x, v[1].x), Mathf.Max(v[2].x, v[3].x));
    }

    // ---------------------------------------------------------------- 小工具
    static GameObject NewUI(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        return go;
    }

    static void Rect(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    static Text Lab(Transform parent, string name, string content, int size, FontStyle style, Color color, TextAnchor align)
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
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = true;
        return t;
    }
}
