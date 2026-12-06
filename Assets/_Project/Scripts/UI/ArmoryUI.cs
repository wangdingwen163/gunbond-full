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

    int padSel = -1;   // 【v0.2fg】手柄选中的行
    UITheme.Pal pal;   // 【P4-13】当前色板

    void Update()
    {
        if (!isOpen || !PadFocus.Can("armory"))
            return;

        PadFocus.Consume();   // 【2026-11-15】本帧按键归军械库，防止结算页同帧读到 B 而返回封面

        // 【v0.2fh】B 关闭必须放在「btnS 判空」之前。
        //   上一版把 btnS == null 的早退写在最前，结果连退出都不处理
        //   —— 鼎文实测：军械库进得去、出不来，日志里一条 [PAD·军械库] 都没有。
        if (InputHub.PadDown(InputHub.PadB))
        {
            Hide();
            return;
        }

        if (btnS == null || btnS.Length == 0)
            return;

        int n = btnS.Length;
        bool moved = false;
        if (InputHub.PadDown(InputHub.PadLB))
        {
            padSel = (padSel < 0) ? n - 1 : (padSel + n - 1) % n;
            moved = true;
        }
        if (InputHub.PadDown(InputHub.PadRB))
        {
            padSel = (padSel < 0) ? 0 : (padSel + 1) % n;
            moved = true;
        }
        if (moved) ApplyPadSel();

        if (padSel >= 0 && InputHub.PadDown(InputHub.PadA))
        {
            Button b = btnS[padSel];
            if (b != null && b.interactable)
            {
                b.onClick.Invoke();
            }
        }
    }

    /// <summary>选中行：放大 1.015 + 金色描边（行底色的刷新逻辑不动，避免和 Refresh 打架）。</summary>
    void ApplyPadSel()
    {
        for (int i = 0; i < rowImgs.Length; i++)
        {
            if (rowImgs[i] == null) continue;
            bool on = (i == padSel);
            rowImgs[i].transform.localScale = on ? new Vector3(1.015f, 1.015f, 1f) : Vector3.one;
            var ol = rowImgs[i].GetComponent<UnityEngine.UI.Outline>();
            if (on && ol == null) ol = rowImgs[i].gameObject.AddComponent<UnityEngine.UI.Outline>();
            if (ol != null)
            {
                ol.effectColor = new Color(1f, 0.85f, 0.40f, 1f);
                ol.effectDistance = new Vector2(3f, -3f);
                ol.enabled = on;
            }
        }
    }

    // 【P4-13】行宽 960 → 860、整卡 1040 → 940：把「名字 → 解锁」的空档整体收小
    // 【P4-13】GB_ARMORY_STYLE=A（价格贴按钮 + 点线导引）/ B（三列表头）
    static bool StyleB { get { return System.Environment.GetEnvironmentVariable("GB_ARMORY_STYLE") == "B"; } }
    // 【P4-13 终版】行宽 860 → 602（缩 30%），行高 64 → 58；卡片同步 940 → 700
    const float CardW = 700f, CardH = 800f;
    const float RowW = 602f, RowH = 54f, RowGap = 8f, RowTop = -196f;
    // 【S2-c · 2026-11-25】RowH 58→54 / RowGap 10→8（步进 68→62）：
    //   7 行时第 7 行原本占到距顶 662，而底部「残响只在这里花」占 647~669 —— 重叠 15px。
    //   这是中文时代就有的旧问题（不是英文引起），收步进后行尾 622，与提示行留 25px。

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
        // 【v0.2fh2】0.82 → 0.99：原来 18% 透明，封面顶上那行手柄小字和右下
        //   「操作说明」按钮会从遮罩里透出来（鼎文截图级反馈）。
        dim.color = new Color(0f, 0f, 0f, 0.99f);
        dim.raycastTarget = true;

        // 【P4-13】大框上移 20：原来底沿压住底部手柄提示带（25~69）
        var card = NewUI("Card", root.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 20f), new Vector2(CardW, CardH));
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = UITheme.Rounded(64, 64, UITheme.RadiusL);
        cardImg.type = Image.Type.Sliced;
        cardImg.color = pal.bg;
        var col2 = card.AddComponent<Outline>();
        col2.effectColor = new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.30f);
        col2.effectDistance = new Vector2(1f, -1f);
        cardImg.raycastTarget = true;

        // 【P4-13】顶部改两栏：标题靠左、残响余额靠右（大数字）—— 原来两行都居中，很空
        int cn = 1;
        string ce = System.Environment.GetEnvironmentVariable("GB_ARMORY_COLOR");
        if (!string.IsNullOrEmpty(ce)) int.TryParse(ce, out cn);
        if (cn < 1 || cn > 6) cn = 5;   // 【P4-13】默认 C5 冷绿（鼎文选定）
        pal = UITheme.Palette(cn);

        // 【P4-13】标题居中、字号不变
        var title = Lab(card.transform, "Title", "军械库", 30, FontStyle.Bold, pal.text, TextAnchor.MiddleCenter);
        Rect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(400f, 40f));

        // 【P4-13】顶部只留标题；提示改成 8 字短句，放到底部返回键上方
        hintText = Lab(card.transform, "Hint", "残响只在这里花", 13, FontStyle.Normal,
            new Color(pal.accent.r, pal.accent.g, pal.accent.b, 0.75f), TextAnchor.MiddleCenter);
        Rect(hintText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 142f), new Vector2(400f, 22f));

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
            rimg.sprite = UITheme.Rounded(32, 32, UITheme.RadiusBtn);
            rimg.type = Image.Type.Sliced;
            rimg.color = new Color(pal.bg.r + 0.035f, pal.bg.g + 0.035f, pal.bg.b + 0.040f, 0.96f);
            rimg.raycastTarget = false;
            rowImgs[i] = rimg;

            string tag = TagOf(info.node);
            Color tagCol = tag == "枪" ? new Color(0.95f, 0.72f, 0.35f)
                         : (tag == "材料" ? new Color(0.55f, 0.85f, 0.95f) : new Color(0.85f, 0.55f, 0.85f));

            // 左侧 3px 类型色条
            var bar = NewUI("TypeBar", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(8f, 0f), new Vector2(3f, RowH - 20f));
            var barImg = bar.AddComponent<Image>();
            barImg.sprite = UITheme.Rounded(8, 8, 2f);
            barImg.color = tagCol;
            barImg.raycastTarget = false;

            // 图标块 38×38（类型色 16% 底 + 类型字）
            var ico = NewUI("Ico", row.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(34f, 0f), new Vector2(32f, 32f));
            var icoImg = ico.AddComponent<Image>();
            icoImg.sprite = UITheme.Rounded(24, 24, 8f);
            icoImg.type = Image.Type.Sliced;
            icoImg.color = new Color(tagCol.r, tagCol.g, tagCol.b, 0.16f);
            icoImg.raycastTarget = false;
            tagTexts[i] = Lab(ico.transform, "Tag", TagShort(tag), 15, FontStyle.Bold, tagCol, TextAnchor.MiddleCenter);
            Rect(tagTexts[i].rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 名称 21 / 说明 13（两行，左对齐）
            titleTexts[i] = Lab(row.transform, "T", L.T(info.title), 21, FontStyle.Bold, pal.text, TextAnchor.MiddleLeft);
            Rect(titleTexts[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(190f, 11f), new Vector2(260f, 24f));

            descTexts[i] = Lab(row.transform, "D", L.T(info.desc), 13, FontStyle.Normal, pal.dim, TextAnchor.MiddleLeft);
            Rect(descTexts[i].rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(190f, -12f), new Vector2(260f, 18f));

            // 价格：紧贴按钮左侧（同一视觉块，中间不再裸空）
            // 【gh28 · 2026-11-28】高24 → 40：残响不够时价格改成两行（价格 + 还差 N），
            //   单行「150 残响（还差 150）」比 140 的槽宽多一倍，会向左溢出压到说明文字。
            midTexts[i] = Lab(row.transform, "M", "", 20, FontStyle.Bold, pal.accent, TextAnchor.MiddleRight);
            Rect(midTexts[i].rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-196f, 0f), new Vector2(140f, 40f));

            // 按钮 120×40（走唯一工厂）
            var go2 = NewUI("Btn", row.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-62f, 0f), new Vector2(104f, 38f));
            var bimg = go2.AddComponent<Image>();
            var btn = go2.AddComponent<Button>();
            UIButtons.Style(btn, bimg, L.T("解锁"));
            btnImgs[i] = bimg;
            int cap = i;
            btn.onClick.AddListener(() => Buy(cap));
            btnS[i] = btn;
            btnTexts[i] = Lab(go2.transform, "L", L.T("解锁"), 16, FontStyle.Bold, UITheme.TextOnGold, TextAnchor.MiddleCenter);
            Rect(btnTexts[i].rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // 【P4-13 · 鼎文】残响余额悬在第一行的右上方外侧（不占行内位置，不与价格/按钮打架）
            if (i == 0)
            {
                echoText = Lab(row.transform, "Echo", "", 21, FontStyle.Bold, pal.accent, TextAnchor.MiddleRight);
                // 【P4-13】右对齐贴行右边（pivot 靠右上角），不再用中心锚点导致向右溢出 118px
                var ert = echoText.rectTransform;
                ert.pivot = new Vector2(1f, 1f);
                ert.anchorMin = new Vector2(1f, 1f);
                ert.anchorMax = new Vector2(1f, 1f);
                ert.anchoredPosition = new Vector2(0f, 24f);
                ert.sizeDelta = new Vector2(240f, 22f);
                echoText.supportRichText = true;
            }
        }

        // 【B 包】解锁确认行：买完立刻告诉玩家「东西去哪了」
        confirmText = Lab(card.transform, "Confirm", "", 20, FontStyle.Bold,
            new Color(0.60f, 0.92f, 0.60f), TextAnchor.MiddleCenter);
        Rect(confirmText.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 176f), new Vector2(900f, 26f));

        // 底部 96px 安全带
        // 【v0.2fh2】52 → 64：给下面那行手柄小字腾出空间
        // 【v0.2fm · 底部安全带】原 64（占 36~92）压住全局提示带（30~74）→ 上移到 112（84~140）
        // 【P4-13】返回键缩小 + 描细金边（原 320×56、2px 土橙边）
        var back = NewUI("Back", card.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 96f), new Vector2(248f, 44f));
        var bimg2 = back.AddComponent<Image>();
        var btnB = back.AddComponent<Button>();
        UIButtons.Style(btnB, bimg2, "返回");
        btnB.onClick.AddListener(Hide);

        var bt = Lab(back.transform, "T", "返回", 21, FontStyle.Bold, UITheme.TextPrimary, TextAnchor.MiddleCenter);
        Rect(bt.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        // 【S2-c · 2026-11-25】静态文案自动登记（标题/提示/返回/解锁）；
        //   带数值与状态的行（余额/价格/已解锁/确认条）自己按语言重拼，先排除。
        for (int i = 0; i < (midTexts != null ? midTexts.Length : 0); i++)
        {
            LTexts.Exclude(midTexts[i]);
            LTexts.Exclude(btnTexts[i]);
        }
        LTexts.Exclude(echoText);
        LTexts.Exclude(confirmText);
        LTexts.ApplyAll(card.transform);
        LTexts.ReportOverflow(card.transform, "Armory");
        L.OnChanged -= OnLangChanged;
        L.OnChanged += OnLangChanged;
    }

    /// <summary>【S2-c】语言变化：行名/描述/类型徽章 + 价格区整套重写（面板是建一次常驻的，不重写就是旧语言）。</summary>
    void OnLangChanged()
    {
        if (order == null) return;
        for (int i = 0; i < order.Length; i++)
        {
            if (titleTexts != null && titleTexts[i] != null) titleTexts[i].text = L.T(order[i].title);
            if (descTexts != null && descTexts[i] != null) descTexts[i].text = L.T(order[i].desc);
            if (tagTexts != null && tagTexts[i] != null) tagTexts[i].text = TagShort(TagOf(order[i].node));
        }
        Refresh();
    }

    void OnDestroy()
    {
        L.OnChanged -= OnLangChanged;
    }

    /// <summary>【S2-c · 2026-11-25】类型徽章只能是 3 个字母：它住在 32×32 的图标格里。
    ///   不能直接用 L.T("材料")：同一个中文 key 在图鉴 tab 里是 "Materials"（69px），放不下 32。
    ///   所以徽章单独一套短形 —— 中文仍用原字（单字宽 15px 装得下），英文走 GUN / MAT / LVL。</summary>
    static string TagShort(string t)
    {
        if (!L.IsEN) return t;
        if (t == "枪") return "GUN";
        if (t == "材料") return "MAT";
        return "LVL";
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
        PanelFade.In(root);   // 【C3】0.15s 淡入 + 上浮 12px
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
                ? L.T("已加入：军械库上方「难度」行（下次开局生效）")
                : (TagOf(order[idx].node) == "枪"
                    ? L.T("已加入：开局选枪（下次开局就能选到）")
                    : L.T("已加入：合成界面（下次开局可用）"));
            confirmText.text = "✓ " + L.T(order[idx].title) + "　" + where;
        }
    }

    void Refresh()
    {
        var d = SaveSystem.Data;
        if (d == null || echoText == null) return;
        SaveSystem.EnsureMetaDefaults(d);
        // 【P4-13】余额：10px 灰标签 + 18px 冷绿数字（千分位），悬在第一行右上外侧
        echoText.text = "<size=13><color=#8A9494>" + L.T("残响") + "</color></size>  <color=#"
            + ColorUtility.ToHtmlStringRGB(pal.accent) + ">" + d.echo.ToString("N0") + "</color>";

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
                midTexts[i].text = L.T("已解锁");
                midTexts[i].color = new Color(0.55f, 0.85f, 0.55f);
                btnImgs[i].color = new Color(0.20f, 0.34f, 0.22f, 0.95f);
                btnS[i].interactable = false;
                btnTexts[i].text = L.T("已解锁");
            }
            else if (afford)
            {
                rowImgs[i].color = new Color(0.26f, 0.22f, 0.16f, 0.95f);
                midTexts[i].text = L.T("{0} 残响", cost);
                midTexts[i].color = new Color(0.95f, 0.85f, 0.55f);
                btnImgs[i].color = new Color(0.78f, 0.34f, 0.08f, 0.98f);
                btnS[i].interactable = true;
                btnTexts[i].text = L.T("解锁");
            }
            else
            {
                rowImgs[i].color = new Color(0.16f, 0.16f, 0.18f, 0.88f);
                // 【gh28】单行太长 → 拆两行：第一行价格，第二行「还差 N」（小一号、灰）
                midTexts[i].text = L.T("{0} 残响", cost) + "\n<size=12><color=#8A9494>"
                    + L.T("（还差 {0}）", cost - d.echo) + "</color></size>";
                midTexts[i].color = new Color(0.60f, 0.58f, 0.54f);
                btnImgs[i].color = new Color(0.30f, 0.30f, 0.32f, 0.9f);
                btnS[i].interactable = false;
                btnTexts[i].text = L.T("解锁");
            }
            FitMid(midTexts[i]);   // 【gh28】无论哪一支，价格都不允许画到 140 槽外

            // 首入高亮：左侧橙色竖条（用 tag 前面的留白做不了，就调 tag 颜色 + 行描边）
            if (i == firstAfford)
            {
                rowImgs[i].color = new Color(0.34f, 0.27f, 0.15f, 0.98f);
                midTexts[i].color = new Color(1f, 0.92f, 0.62f);
            }
        }
    }

    /// <summary>【gh28】价格槽宽度守门：文字首选宽超了槽宽就逐级缩字号（绝不靠 Overflow 画到框外）。</summary>
    static void FitMid(Text t)
    {
        if (t == null) return;
        t.fontSize = 20;
        float maxW = t.rectTransform.rect.width - 4f;
        int guard = 0;
        while (t.preferredWidth > maxW && t.fontSize > 13 && guard++ < 12)
            t.fontSize--;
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
            // 【S3·N3】原来只比 rect 右沿（两列同宽 → 永远相等，看不出任何东西）。
            //   真正要看的是「文字首选宽 preferredWidth」是否超过 rect 宽：超了就是 Overflow 画到框外。
            float tw = titleTexts[i].rectTransform.rect.width;
            float dw = descTexts[i].rectTransform.rect.width;
            float tp = titleTexts[i].preferredWidth;
            float dp = descTexts[i].preferredWidth;
            float mp = midTexts[i].preferredWidth;   // 【gh28】价格首选宽（超 140 就是画到框外）
            float mw = midTexts[i].rectTransform.rect.width;
            Debug.Log("[军械库·槽位] 行" + (i + 1) + " "
                + order[i].title.PadRight(6)
                + " 标题=" + tp.ToString("F0") + "/" + tw.ToString("F0") + (tp > tw ? " !!溢出" : " OK")
                + " 说明=" + dp.ToString("F0") + "/" + dw.ToString("F0") + (dp > dw ? " !!溢出" : " OK")
                + " 中槽右=" + mr.ToString("F0")
                + " 价格=" + mp.ToString("F0") + "/" + mw.ToString("F0") + (mp > mw ? " !!溢出" : " OK")
                + " 按钮左=" + bl.ToString("F0")
                + " 间隙=" + (bl - Mathf.Max(mr, Mathf.Max(tr, dr))).ToString("F0"));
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
