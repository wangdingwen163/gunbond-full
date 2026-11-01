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
            Vector2.zero, new Vector2(640f, 680f));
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

        CreateMenuButton(card.transform, "再战一局", new Vector2(0f, 168f),
            new Color(0.72f, 0.28f, 0.08f, 0.95f), Restart);
        CreateMenuButton(card.transform, "返回初始界面", new Vector2(0f, 88f),
            new Color(0.22f, 0.22f, 0.24f, 0.95f), ReturnToCover);
    }

    public void Show(RunStats st)
    {
        if (!built) TryBuild();
        if (st == null) return;

        titleText.text = st.win ? "胜  利" : "阵  亡";
        titleText.color = st.win ? new Color(1f, 0.86f, 0.4f) : new Color(0.95f, 0.35f, 0.3f);
        subText.text = st.subtitle;

        rowValues[0].text = st.kills + "";
        rowValues[1].text = FmtTime(st.seconds);
        rowValues[2].text = st.upgrades + " 次";
        rowValues[3].text = st.newFusions + " 种   （图鉴 " + st.codexFound + " / " + st.codexTotal + "）";
        rowValues[4].text = st.peakMaterial + "";
        // 【P4-5c】残响：本局 +N（累计 M）
        rowValues[5].text = "+" + st.echo + "   （累计 " + SaveSystem.Data.echo + "）";
        rowValues[5].color = new Color(1f, 0.82f, 0.35f);

        rowValues[3].fontSize = 24;

        isOpen = true;
        panel.transform.SetAsLastSibling();
        panel.SetActive(true);
        UiSfx.Open();
        Time.timeScale = 0f;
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
        Debug.Log("[RUN] again src=result");
        GameAudio.Save();
        isOpen = false;
        if (panel != null) panel.SetActive(false);
        CoverUI.skipToGunSelect = false;
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        BuffRuntime.Reset();
        Time.timeScale = 1f;
        SceneManager.LoadScene(0);
    }

    void ReturnToCover()
    {
        Debug.Log("[RUN] back");
        GameAudio.Save();
        UiSfx.Back();
        isOpen = false;
        if (panel != null) panel.SetActive(false);
        CoverUI.skipToGunSelect = false;
        MaterialWallet.mat = MaterialWallet.StartMaterial;
        ScoreBoard.scroes = 0;
        BuffRuntime.Reset();
        Time.timeScale = 1f;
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
