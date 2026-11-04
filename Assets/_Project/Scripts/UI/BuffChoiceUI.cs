using System;
using UnityEngine;
using UnityEngine.UI;

public class BuffChoiceUI : MonoBehaviour
{
    public static BuffChoiceUI instance;

    /// <summary>【P4-5d】面板真的在屏上（不只是门闩）。</summary>
    public static bool IsLive
    {
        get
        {
            BuffChoiceUI i = instance;
            return i != null && i.panel != null && i.panel.activeInHierarchy;
        }
    }

    GameObject panel;
    GameObject[] cards = new GameObject[3];
    Image[] cardImgs = new Image[3];    // 【P2-C5b】锁定期间卡片变暗，解锁后变亮

    // 【v0.2de】手柄选卡：LB/RB 移动，A 确认，B 跳过
    int padSel = -1;
    Outline[] cardOutlines = new Outline[3];
    Text[] playerTitles = new Text[3];
    Text[] playerDescs = new Text[3];
    Text[] enemyNames = new Text[3];   // 【P2-C2】敌人名 + Lv.当前 → Lv.本次
    Text[] enemyTexts = new Text[3];
    Text[] enemyStacks = new Text[3];  // 【P2-C2】这类敌人已经攒下的强化明细
    BuffOffer[] currentOffers;
    Text hintText;      // 【P2-C5】刚弹出时显示「稍等…」
    Image overlayImg;   // 【P2-C5】刚弹出时呼吸闪烁

    [Header("Skip / 跳过（P2-A5-③ · 2026-10-02）")]
    [Tooltip("跳过一次强化能换到的材料数（原来什么都不给，是死按钮）")]
    public int skipMaterialReward = 10;
    Font uiFont;
    Sprite whiteSprite;
    bool built;
    // ---- 输入护栏（刻意不碰 GraphicRaycaster / CanvasGroup）----
    // 【P2-C5 修复】鼎文反馈：「面板弹出时我还在打，容易误触，等发现已经过去了」。
    //   三道防线：
    //     ① 只认「面板打开之后新起的一次按压」（lastPressAt > openedAt）
    //     ② 刚弹出的 ArmDelay 秒内**完全不接受任何选择**（点击和快捷键都不认）
    //     ③ 这段时间遮罩呼吸闪烁 + 提示改为「稍等…」→ 足够显眼让他注意到
    float openedAt = -999f;
    float lastPressAt = -999f;
    const float ArmDelay = 0.8f;   // 【P2-C5b】1.2 → 0.8（鼎文反馈等太久；配合卡片变亮提示）

    void ArmPanel()
    {
        openedAt = Time.unscaledTime;
    }

    bool CanClick()
    {
        return lastPressAt > openedAt && ArmedNow();
    }

    bool ArmedNow()
    {
        return Time.unscaledTime > openedAt + ArmDelay;
    }

    /// <summary>【P2-C5b】鼠标点击闸门：要求「这次按压的**按下时刻**」本身就在解锁之后。
    ///   既能挡住「面板刚弹还在连点射击」，又不会因为同帧抢跑而漏掉正常点击。</summary>
    bool ClickOk(GameObject go)
    {
        if (!ArmedNow())
            return false;
        ClickStamp cs = go != null ? go.GetComponent<ClickStamp>() : null;
        if (cs == null)
            return CanClick();      // 兜底（没有 ClickStamp 时退回旧逻辑）
        return cs.downAt > openedAt + ArmDelay;
    }

    void HandleKeys()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            Choose(0);
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            Choose(1);
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            Choose(2);
        else if (Input.GetKeyDown(KeyCode.Space))
            Skip();

        // 【v0.2de】手柄：LB/RB 换选、A 确认、B 跳过
        bool changed = false;
        if (InputHub.PadDown(InputHub.PadLB)) { padSel = (padSel < 0) ? 2 : (padSel + 2) % 3; changed = true; }
        if (InputHub.PadDown(InputHub.PadRB)) { padSel = (padSel < 0) ? 0 : (padSel + 1) % 3; changed = true; }
        if (changed) { ApplyPadHighlight(); UiSfx.Click(); }

        if (padSel >= 0 && InputHub.PadDown(InputHub.PadA))
        {
            if (CanClick()) { Debug.Log("[BUFF·来源] 手柄 A → " + padSel); Choose(padSel); }
            else UiSfx.Error();
        }
        if (InputHub.PadDown(InputHub.PadB)) Skip();
    }

    void ApplyPadHighlight()
    {
        for (int i = 0; i < cardOutlines.Length; i++)
        {
            if (cardOutlines[i] == null) continue;
            cardOutlines[i].effectColor = (i == padSel)
                ? new Color(1f, 0.89f, 0.55f, 1f)
                : new Color(0.45f, 0.75f, 1f, 0.7f);
            cardOutlines[i].effectDistance = (i == padSel) ? new Vector2(5f, -5f) : new Vector2(3f, -3f);
        }
    }


    public static void EnsureExists()
    {
        if (instance != null)
            return;

        var go = new GameObject("BuffChoiceUI");
        instance = go.AddComponent<BuffChoiceUI>();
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
        if (!built)
            TryBuild();

        if (!built || panel == null)
            return;

        if (panel.activeSelf)
        {
            if (Input.GetMouseButtonDown(0))
                lastPressAt = Time.unscaledTime;

            // 【P2-C5b】刚弹出：遮罩呼吸 + 卡片压暗 + 提示「稍等」
            bool armed = ArmedNow();
            if (overlayImg != null)
            {
                float a = armed
                    ? 0.72f
                    : Mathf.Lerp(0.58f, 0.94f, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f));
                overlayImg.color = new Color(0f, 0f, 0f, a);
            }
            // 锁定期间卡片明显压暗，解锁后恢复 → 一眼能看出「现在能不能点」
            for (int i = 0; i < cardImgs.Length; i++)
            {
                if (cardImgs[i] == null)
                    continue;
                Color c = cardImgs[i].color;
                c.a = armed ? 0.96f : 0.45f;
                cardImgs[i].color = c;
            }
            if (hintText != null)
                hintText.text = armed
                    ? "鼠标点卡片 / 手柄 LB·RB 选择 · A 确认（也可按 1/2/3）"
                    : "稍等…（防止误触）　　马上就能点了";

            if (armed)
                HandleKeys();
            return;
        }

        if (BuffRuntime.pendingOffers <= 0)
            return;

        if (OtherMenuOpen())
            return;

        var player = FindObjectOfType<PlayerHealth>();
        if (player != null && player.ispd)
            return;

        ShowOffers();
    }

    bool OtherMenuOpen()
    {
        if (CoverUI.IsShowing || PauseMenu.isOpen || GunSelectUI.IsShowing)
            return true;

        if (UpgradeManager.instance == null)
            return false;

        if (UpgradeManager.instance.chooseGunPanel != null &&
            UpgradeManager.instance.chooseGunPanel.activeInHierarchy)
            return true;

        if (UpgradeManager.instance.secondSelectPanel != null &&
            UpgradeManager.instance.secondSelectPanel.activeInHierarchy)
            return true;

        return false;
    }

    void TryBuild()
    {
        Canvas canvas = UiScaler.Main();
        if (canvas == null)
            return;

        uiFont = LoadChineseFont();
        whiteSprite = MakeWhiteSprite();
        Build(canvas.transform);
        built = true;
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

    void Build(Transform canvas)
    {
        panel = CreateUI("BuffChoicePanel", canvas, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        var overlay = panel.AddComponent<Image>();
        overlay.sprite = whiteSprite;
        overlay.color = new Color(0f, 0f, 0f, 0.72f);
        overlay.raycastTarget = true;
        overlayImg = overlay;   // 【P2-C5】给「刚弹出时呼吸闪烁」用

        var nestedCanvas = panel.AddComponent<Canvas>();
        nestedCanvas.overrideSorting = true;
        nestedCanvas.sortingOrder = 200;
        panel.AddComponent<GraphicRaycaster>();

        var title = CreateLabel(panel.transform, "Title", "选择一项增益", 40, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(900f, 56f));

        var hint = CreateLabel(panel.transform, "Hint", "玩家增益会永久保留，同时会强化一种敌人", 20, FontStyle.Normal, new Color(0.85f, 0.85f, 0.85f), TextAnchor.MiddleCenter);
        SetRect(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -100f), new Vector2(1200f, 36f));
        hintText = hint;

        float[] xs = { -430f, 0f, 430f };
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            cards[i] = CreateCard(panel.transform, xs[i], out playerTitles[i], out playerDescs[i],
                                  out enemyNames[i], out enemyTexts[i], out enemyStacks[i]);
            cardImgs[i] = cards[i].GetComponent<Image>();
            cards[i].AddComponent<ClickStamp>();
            var btn = cards[i].GetComponent<Button>();
            btn.onClick.AddListener(() => { if (ClickOk(cards[index])) Choose(index); else UiSfx.Error(); });   // 【P2.5-80】被挡=错误音
        }

        var skip = CreateButton(panel.transform, "跳过（+" + skipMaterialReward + " 材料）", new Vector2(0f, 70f), new Vector2(340f, 64f), new Color(0.25f, 0.25f, 0.28f, 0.95f));
        skip.gameObject.AddComponent<ClickStamp>();
        GameObject skipGo = skip.gameObject;
        skip.onClick.AddListener(() => { UiSfx.Click(); if (ClickOk(skipGo)) Skip(); else UiSfx.Error(); });   // 【P2.5-80】

        panel.SetActive(false);
    }

    GameObject CreateCard(Transform parent, float x, out Text pTitle, out Text pDesc,
                          out Text enemyName, out Text enemyText, out Text enemyStack)
    {
        var card = CreateUI("BuffCard", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 10f), new Vector2(380f, 500f));
        var img = card.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = new Color(0.12f, 0.14f, 0.18f, 0.96f);

        var btn = card.AddComponent<Button>();
        var colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.97f, 1f, 1f);
        colors.pressedColor = new Color(0.75f, 0.85f, 0.95f, 1f);
        colors.selectedColor = Color.white;
        btn.colors = colors;
        btn.targetGraphic = img;

        var outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.75f, 1f, 0.7f);
        outline.effectDistance = new Vector2(3f, -3f);

        var layout = card.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(22, 22, 22, 22);
        layout.spacing = 10;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        pTitle = CreateLabel(card.transform, "PTitle", "玩家增益", 26, FontStyle.Bold, new Color(0.45f, 0.95f, 0.7f), TextAnchor.MiddleCenter);
        AddLayout(pTitle.gameObject, 40);

        pDesc = CreateLabel(card.transform, "PDesc", "", 20, FontStyle.Normal, Color.white, TextAnchor.UpperCenter);
        AddLayout(pDesc.gameObject, 84);

        var line = CreateUI("Line", card.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 3f));
        var lineImg = line.AddComponent<Image>();
        lineImg.sprite = whiteSprite;
        lineImg.color = new Color(1f, 1f, 1f, 0.22f);
        lineImg.raycastTarget = false;
        AddLayout(line, 4);

        // 【P2-C2】敌人区改**三段式**（原来只有一句 “该敌人生命增加 35%”，
        //   玩家根本不知道这个代价已经叠了几层、自己上次是不是也强化过它）：
        //     ① 敌人名 + 层数——“兔子 (Bunny) 变强　Lv.2 → Lv.3”（颜色跟随场上染色）
        //     ② 本次强化项 ——“本次：该敌人生命增加 35%”
        //     ③ 已有累计  ——“已有：生命 +82% ×2 · 速度 +18% ×1”
        enemyName = CreateLabel(card.transform, "EName", "", 22, FontStyle.Bold, new Color(1f, 0.55f, 0.4f), TextAnchor.MiddleCenter);
        AddLayout(enemyName.gameObject, 30);

        enemyText = CreateLabel(card.transform, "EDesc", "", 20, FontStyle.Normal, new Color(1f, 0.82f, 0.78f), TextAnchor.UpperCenter);
        AddLayout(enemyText.gameObject, 92);

        enemyStack = CreateLabel(card.transform, "EStack", "", 17, FontStyle.Normal, new Color(0.74f, 0.76f, 0.82f), TextAnchor.UpperCenter);
        AddLayout(enemyStack.gameObject, 96);

        return card;
    }

    /// <summary>【P2.5-78】按文字实际高度撑开标签框。
    ///   原来 Box 高度写死 + verticalOverflow=Overflow ⇒ 长文案会溢出到下一个元素上（「自动回复 15%」那张牌的字重叠）。</summary>
    static void FitLabel(Text t, float minH)
    {
        if (t == null)
            return;
        var le = t.GetComponent<LayoutElement>();
        if (le == null)
            return;
        float h = Mathf.Max(minH, t.preferredHeight);
        le.minHeight = h;
        le.preferredHeight = h;
    }

    void FitCard(int i)
    {
        if (cards[i] == null)
            return;
        var rt = cards[i].GetComponent<RectTransform>();
        // 先让宽度定下来（VerticalLayoutGroup 会改子物体宽度），preferredHeight 才准
        LayoutRebuilder.ForceRebuildLayoutImmediate(rt);

        FitLabel(playerTitles[i], 40f);
        FitLabel(playerDescs[i], 84f);
        FitLabel(enemyNames[i], 30f);
        FitLabel(enemyTexts[i], 92f);
        FitLabel(enemyStacks[i], 96f);

        float need = 44f + 10f * 5f + 4f
            + playerTitles[i].GetComponent<LayoutElement>().preferredHeight
            + playerDescs[i].GetComponent<LayoutElement>().preferredHeight
            + enemyNames[i].GetComponent<LayoutElement>().preferredHeight
            + enemyTexts[i].GetComponent<LayoutElement>().preferredHeight
            + enemyStacks[i].GetComponent<LayoutElement>().preferredHeight;
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, Mathf.Clamp(need, 500f, 620f));
        LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
    }

    static void AddLayout(GameObject go, float height)
    {
        var le = go.AddComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0;
    }

    Button CreateButton(Transform parent, string label, Vector2 anchored, Vector2 size, Color color)
    {
        var go = CreateUI("SkipButton", parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), anchored, size);
        var img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.highlightedColor = new Color(0.45f, 0.45f, 0.5f, 1f);
        colors.pressedColor = new Color(0.2f, 0.2f, 0.22f, 1f);
        btn.colors = colors;

        var text = CreateLabel(go.transform, "Text", label, 28, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;

        return btn;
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
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    void ShowOffers()
    {
        currentOffers = BuffRuntime.RollThreeOffers();
        for (int i = 0; i < 3; i++)
        {
            if (currentOffers == null || i >= currentOffers.Length)
                continue;

            var o = currentOffers[i];
            playerTitles[i].text = o.playerTitle;
            playerDescs[i].text = o.playerDesc;

            // 【P2-C2】敌人名 + 强化项 + 当前层数。层数**另起一行** ——
            //   实测「大象 (Elephant) 变强　Lv.27 → Lv.28」= 393px > 卡片可用 336px，
            //   硬塞在同一行会把卡面撑破。
            int nowLayers = BuffRuntime.Get(o.enemyKind).buffLayers;
            string lv = nowLayers <= 0
                ? "首次强化（Lv.0 → Lv.1）"
                : ("Lv." + nowLayers + " → Lv." + (nowLayers + 1));

            enemyNames[i].text = o.enemyTitle;   // "兔子 (Bunny) 变强"
            // 颜色跟场上染色一致；未被强化过时退成橙红，保住“这是代价”的提示
            enemyNames[i].color = nowLayers > 0 ? BuffRuntime.EnemyTint(o.enemyKind)
                                               : new Color(1f, 0.55f, 0.4f);

            enemyTexts[i].text = "本次 " + lv + "\n" + o.enemyDesc;
            // 336px 里 "已有：" 本身占 ~51px，摘要按剩余 285px 预算裁
            enemyStacks[i].text = "已有：" + BuffRuntime.EnemyBuffSummary(o.enemyKind, 672, 17);   // 【P2.5-78】285->672：由「裁成一行省略号」改成两行
        }

        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        // 【P2.5-78】适配必须放在「面板激活之后」：面板 inactive 时布局不参与计算，
        //   量到的宽度是 RectTransform 默认的 100 ⇒ preferredHeight 全错（实测框高恒为 100）。
        for (int i = 0; i < 3; i++)
            FitCard(i);
        UiSfx.Open();   // 【P2.5-80】
        BuffRuntime.uiOpen = true;
        PauseHub.Acquire("buff");
        ArmPanel();
    }

    /// <summary>【P2.5-82】无头试玩专用：直接选第 index 张。
    ///   跳过"防误触"的解锁延迟（AutoDelay 是给人手的，机器不需要）。</summary>
    public void AutoChoose(int index)
    {
        if (panel == null || !panel.activeSelf)
            return;
        Choose(index);
    }

    void Choose(int index)
    {
        if (currentOffers == null || index < 0 || index >= currentOffers.Length)
            return;

        BuffRuntime.ApplyOffer(currentOffers[index]);
        SoundLibrary.Play("SFX_Upgrade_Choose");   // 【P2.5-80】
        Close();
    }

    void Skip()
    {
        // 【P2-A5-③ · 2026-10-02】「跳过」原来 = 白丢一次成长（不拿增益、也不吃敌人代价），
        // 在"代价本来就看不见"的前提下它严格劣于随便选一个 -> 玩家永远不该点。
        // 改成"用跳过换材料"：跳过得材料，是真正可权衡的第三个选项。
        MaterialWallet.mat += skipMaterialReward;
        Close();
    }

    public void HideImmediate()
    {
        if (panel != null)
            panel.SetActive(false);
        BuffRuntime.uiOpen = false;
        currentOffers = null;
    }

    void Close()
    {
        if (BuffRuntime.pendingOffers > 0)
            BuffRuntime.pendingOffers--;

        if (panel != null)
            panel.SetActive(false);
        UiSfx.Close();   // 【P2.5-80】

        BuffRuntime.uiOpen = false;
        currentOffers = null;

        if (BuffRuntime.pendingOffers <= 0)
            PauseHub.Release("buff");
        else
            ShowOffers();
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
