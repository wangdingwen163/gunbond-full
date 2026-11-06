using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>【P2.5-82 · P3-02】结算屏：一局打完（胜利 / 阵亡）后的成绩单。
///
/// 为什么新写一个：原来死亡走的是**旧教程面板** GameOverManager(gameOverPanel = Paneldie)，
/// 上面只有一行 "score : N"，既没有用时、强化、融合，也没有「再战一局」以外的选择。
///
/// 现在：
///   * 胜利（打完 3 波 + 首领）和失败（阵亡）**用同一块面板**，只有标题/副标题不同
///   * 5 项成绩：击杀 / 用时 / 强化次数 / 新发现融合 / 材料峰值
///   * 两个出口：再战一局 / 返回初始界面
/// </summary>
public class ResultScreenUI : MonoBehaviour
{
    public static ResultScreenUI instance;
    public static bool isOpen;

    public class RunStats
    {
        public bool win;
        public bool bossTimeout;   // 【v0.2do】首领超时判负 —— 玩家还活着，不能写「阵亡」
        public string subtitle = "";
        public int kills;
        public float seconds;
        public int upgrades;
        public int newFusions;
        public int codexFound;
        public int codexTotal;
        public int peakMaterial;
        // 【P4-5a】本局残响（结算屏展示用；P4-5c 再排版）
        public int echo;
    }

    GameObject panel;
    Text titleText;
    Text subText;
    Text[] rowValues = new Text[6];
    Text echoNote, unlockText, codexLink;   // 【B 包】
    Button unlockBtn;
    static readonly string[] RowNames = new string[]
    { "击杀数", "存活用时", "强化次数", "新发现融合", "材料峰值", "本局残响" };

    Font uiFont;
    Sprite whiteSprite;
    bool built;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; isOpen = false; }

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("ResultScreenUI");
        instance = go.AddComponent<ResultScreenUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        isOpen = false;
        TryBuild();
        if (panel != null) panel.SetActive(false);
    }

    void TryBuild()
    {
        if (built) return;
        uiFont = CjkFont.Get();
        whiteSprite = MakeWhiteSprite();
        SetupCanvas();
        Build();
        built = true;
    }

    void SetupCanvas()
    {
        Canvas canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 6000;      // 压过暂停菜单(5000)
        canvas.pixelPerfect = false;

        CanvasScaler scaler = gameObject.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        if (gameObject.GetComponent<GraphicRaycaster>() == null)
            gameObject.AddComponent<GraphicRaycaster>();
    }

    void Build()
    {
        panel = CreateUI("ResultPanel", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image dim = panel.AddComponent<Image>();
        dim.sprite = whiteSprite;
        dim.color = new Color(0f, 0f, 0f, 0.82f);
        dim.raycastTarget = true;

        var card = CreateUI("ResultCard", panel.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(640f, 760f));
        Image cardImg = card.AddComponent<Image>();
        cardImg.sprite = whiteSprite;
        cardImg.color = new Color(0.13f, 0.13f, 0.15f, 0.99f);
        Outline outline = card.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.42f, 0.12f, 0.75f);
        outline.effectDistance = new Vector2(2f, -2f);

        titleText = CreateLabel(card.transform, "Title", "胜利", 48, FontStyle.Bold,
            new Color(1f, 0.86f, 0.4f), TextAnchor.MiddleCenter);
        SetRect(titleText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -58f), new Vector2(560f, 60f));

        subText = CreateLabel(card.transform, "Sub", "", 22, FontStyle.Normal,
            new Color(0.85f, 0.83f, 0.8f), TextAnchor.MiddleCenter);
        SetRect(subText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -110f), new Vector2(560f, 32f));

        for (int i = 0; i < RowNames.Length; i++)
        {
            float y = -176f - i * 58f;

            var lab = CreateLabel(card.transform, "Row" + i, RowNames[i], 24, FontStyle.Normal,
                new Color(0.72f, 0.71f, 0.69f), TextAnchor.MiddleLeft);
            SetRect(lab.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(250f, y), new Vector2(200f, 34f));

            rowValues[i] = CreateLabel(card.transform, "Val" + i, "-", 26, FontStyle.Bold,
                Color.white, TextAnchor.MiddleRight);
            SetRect(rowValues[i].rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-250f, y), new Vector2(260f, 34f));
        }

        // 【B 包】残响一句话解释（第一次看到 +120 的地方就在这）
        echoNote = CreateLabel(card.transform, "EchoNote",
            "残响 = 每局按进度折算，只能用来解锁（不会消失）", 16, FontStyle.Normal,
            new Color(0.62f, 0.60f, 0.56f), TextAnchor.MiddleCenter);
        SetRect(echoNote.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -500f), new Vector2(560f, 24f));

        // 【B 包】可解锁提示（可点 -> 直达军械库，不用先回封面）
        unlockText = CreateLabel(card.transform, "Unlock", "", 20, FontStyle.Bold,
            new Color(0.98f, 0.84f, 0.42f), TextAnchor.MiddleCenter);
        SetRect(unlockText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -532f), new Vector2(580f, 30f));
        // 【修1】Text 默认 raycastTarget=false，Button 挂上去也点不到 → 必须开
        unlockText.raycastTarget = true;
        unlockBtn = unlockText.gameObject.AddComponent<Button>();
        unlockBtn.targetGraphic = null;
        unlockBtn.transition = Selectable.Transition.None;
        unlockBtn.onClick.AddListener(OpenArmory);

        // 【B 包】图鉴入口：死亡后才是最有动机回查的时刻（不用记快捷键）
        codexLink = CreateLabel(card.transform, "CodexLink", "打不过？看看它怎么打 → 图鉴",
            18, FontStyle.Normal, new Color(0.66f, 0.74f, 0.82f), TextAnchor.MiddleCenter);
        SetRect(codexLink.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -562f), new Vector2(520f, 26f));
        codexLink.raycastTarget = true;   // 【修1】同上
        var cbtn = codexLink.gameObject.AddComponent<Button>();
        cbtn.targetGraphic = null;
        cbtn.transition = Selectable.Transition.None;
        cbtn.onClick.AddListener(OpenCodex);

        // 主：再战（真的跳过封面直接进选枪）；次：返回封面
        // 【修2】图鉴链接下沿 -575，按钮上沿原为 -570 → 重叠 5px。按钮下移到距底 120/56
        ResultButton(card.transform, "再战一局", new Vector2(0f, 120f), 360f, 64f,
            new Color(0.72f, 0.28f, 0.08f, 0.95f), Restart);
        ResultButton(card.transform, "返回封面", new Vector2(0f, 56f), 240f, 46f,
            new Color(0.22f, 0.22f, 0.24f, 0.95f), ReturnToCover);
    }

    Button ResultButton(Transform parent, string label, Vector2 anchored, float w, float h, Color color,
        UnityEngine.Events.UnityAction onClick)
    {
        var go = CreateUI(label, parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), anchored, new Vector2(w, h));
        Image img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(onClick);
        var t = CreateLabel(go.transform, "T", label, 24, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(t.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return btn;
    }

    void OpenArmory()
    {
        ArmoryUI.EnsureExists();
        if (ArmoryUI.instance != null) ArmoryUI.instance.Show();
    }

    void OpenCodex()
    {
        CodexUI.EnsureExists();
        if (CodexUI.instance != null) CodexUI.instance.Show();
    }

    public void Show(RunStats st)
    {
        if (!built) TryBuild();
        if (st == null) return;

        // 【v0.2do】阵亡 / 超时分开：玩家有血有弹被写「阵亡」是误导
        if (st.win) { titleText.text = "胜  利"; titleText.color = new Color(1f, 0.86f, 0.4f); }
        else if (st.bossTimeout) { titleText.text = "未  通  关"; titleText.color = new Color(0.95f, 0.75f, 0.35f); }
        else { titleText.text = "阵  亡"; titleText.color = new Color(0.95f, 0.35f, 0.3f); }
        subText.text = st.subtitle;

        rowValues[0].text = st.kills + "";
        rowValues[1].text = FmtTime(st.seconds);
        rowValues[2].text = st.upgrades + " 次";
        rowValues[3].text = st.newFusions + " 种   （图鉴 " + st.codexFound + " / " + st.codexTotal + "）";
        rowValues[4].text = st.peakMaterial + "";
        // 【P4-5c】残响：本局 +N（累计 M）
        rowValues[5].text = "+" + st.echo + "   （累计 " + SaveSystem.Data.echo + "）";
        rowValues[5].color = new Color(1f, 0.82f, 0.35f);

        // 【B 包】「还差 N」只在差值 <= 150（约 2 局收益）时才喊 —— 差 400 是打击不是激励
        if (unlockText != null)
        {
            bool has = false;
            MetaUnlock.NodeInfo best = default(MetaUnlock.NodeInfo);
            for (int i = 0; i < MetaUnlock.Nodes.Length; i++)
            {
                if (MetaUnlock.IsUnlocked(MetaUnlock.Nodes[i].node)) continue;
                if (!has || MetaUnlock.Nodes[i].cost < best.cost) { best = MetaUnlock.Nodes[i]; has = true; }
            }
            // 【v0.2di】入口常驻。原来的 else 分支直接 SetActive(false)：
            //   全部解锁后，这行文字连同点击区一起消失 —— 全解锁的玩家反而点不进
            //   结算屏上唯一的军械库入口。现在四种状态都保留这行，只是文案不同。
            unlockText.gameObject.SetActive(true);
            if (!has)
            {
                unlockText.text = "▸ 军械库：已全部解锁　点这里去看看";
            }
            else
            {
                int diff = best.cost - SaveSystem.Data.echo;
                if (diff <= 0)
                    unlockText.text = "▸ 可解锁：" + best.title + "（现在就能买）　点这里去军械库";
                else if (diff <= 150)
                    unlockText.text = "▸ 可解锁：" + best.title + "（还差 " + diff + "）　点这里去军械库";
                else
                    unlockText.text = "▸ 下一个解锁项：" + best.title + "（还差 " + diff + "）　点这里去军械库";
            }
        }

        Debug.Log("[RESULT] 解锁行：" + (unlockText != null ? unlockText.text : "(空)"));

        rowValues[3].fontSize = 24;

        isOpen = true;
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        UiSfx.Open();
        PauseHub.Acquire("result");
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    static string FmtTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.RoundToInt(seconds));
        return (s / 60) + " 分 " + (s % 60).ToString("00") + " 秒";
    }

    void Restart()
    {
        // 【B 包】真的"再战"：跳过封面，直接进选枪（旧版和「返回封面」行为完全一样）
        GameAudio.Save();
        isOpen = false;
        CoverUI.skipToGunSelect = true;
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        BuffRuntime.Reset();
        PauseHub.ForceResume("结算·再战");
        SceneManager.LoadScene(0);
    }

    void ReturnToCover()
    {
        GameAudio.Save();
        isOpen = false;
        CoverUI.skipToGunSelect = false;
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        BuffRuntime.Reset();
        PauseHub.ForceResume("结算·回封面");
        AmbientDirector.StopAll();   // 【2026-11-01】回封面停环境音（同 PauseMenu 那条）
        SceneManager.LoadScene(0);
    }

    // ---- 小工具（抄 PauseMenu 的排版手法，保证同一套观感）----
    Button CreateMenuButton(Transform parent, string label, Vector2 anchored, Color color,
        UnityEngine.Events.UnityAction onClick)
    {
        var go = CreateUI(label, parent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            anchored, new Vector2(360f, 64f));
        Image img = go.AddComponent<Image>();
        img.sprite = whiteSprite;
        img.color = color;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.95f, 0.72f, 0.28f, 0.55f);
        outline.effectDistance = new Vector2(2f, -2f);

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.9f, 0.85f, 1f);
        colors.pressedColor = new Color(0.7f, 0.68f, 0.64f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(onClick);
        btn.onClick.AddListener(UiSfx.Click);

        Text text = CreateLabel(go.transform, "Text", label, 28, FontStyle.Bold, Color.white, TextAnchor.MiddleCenter);
        SetRect(text.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        return btn;
    }

    static Sprite MakeWhiteSprite()
    {
        Texture2D tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    GameObject CreateUI(string name, Transform parent, Vector2 amin, Vector2 amax, Vector2 anchored, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = amin;
        rt.anchorMax = amax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
        return go;
    }

    static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 anchored, Vector2 size)
    {
        rt.anchorMin = amin;
        rt.anchorMax = amax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
    }

    Text CreateLabel(Transform parent, string name, string content, int size, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.text = content;
        t.font = uiFont;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    void OnDestroy()
    {
        if (instance == this) { instance = null; isOpen = false; }
    }
}
