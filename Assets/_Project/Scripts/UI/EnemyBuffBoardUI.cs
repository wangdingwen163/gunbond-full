using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P2-C2】敌人进化板 —— 把「敌人也在变强」变成战局里**随时可见、可复核**的一块状态栏。
///
/// 为什么还需要它（P2-A2 不是已经变红了吗）：
///   变红/血条变宽是"**单个怪身上**"的信息 —— 玩家看得见"这只红了"，
///   却看不见"**哪一类**敌人、被加强了**什么**、已经叠了**几层**"。
///   而动态平衡的乐趣恰好在于"我这次选的东西，会让它们往哪个方向长"。
///   缺了这块，取舍仍然是盲选（验收标准就是"陌生人 3 分钟后能自己说出敌人也在变强"）。
///
/// 内容（全部从 BuffRuntime.Enemies[] 读，本组件**不持有任何游戏状态**）：
///   * 收起态（默认）：3 行，每行「敌人名 + Lv.层数 + 各项累计」—— 一眼扫完
///   * 展开态（Tab）：每类敌人逐项列出被加强过的副作用 + 各自层数 + 累计数值
///   * 层数刚变化的那一行会闪一下（纯视觉，不弹窗、不打断）
///
/// 设计约束（沿用本工程已有约定）：
///   * 只读展示：所有 Text `raycastTarget = false`，不碰任何 CanvasGroup / GraphicRaycaster
///   * 嵌套 Canvas sortingOrder = 100：压在主 HUD(0) 之上，选卡(200)/弹窗(900)/暂停(5000) 之下
///   * 布局全用显式 anchoredPosition（本工程吃过 LayoutGroup 在"未完成布局时读到 0"的亏），
///     并自动纳入 DebugPanel 的「UI 出界自查」（它是 FindObjectsOfType&lt;RectTransform&gt; 动态扫的）
/// </summary>
public class EnemyBuffBoardUI : MonoBehaviour
{
    public static EnemyBuffBoardUI instance;

    /// <summary>展开/收起。Tab 已全局确认未被任何系统占用。</summary>
    public KeyCode toggleKey = KeyCode.Tab;

    const int RowCount = 3;
    const float WidthCompact = 452f;
    const float WidthDetail = 486f;
    const float TitleH = 30f;
    const float RowHCompact = 28f;
    const float RowHDetail = 104f;
    const float PadTop = 8f;
    const float PadBottom = 8f;
    const float NameColW = 112f;

    static readonly EnemyKind[] Kinds =
    {
        EnemyKind.Bunny, EnemyKind.Bear, EnemyKind.Elephant
    };

    GameObject root;
    Text title;
    Text[] nameTexts = new Text[RowCount];
    Text[] bodyTexts = new Text[RowCount];

    Font font;
    Sprite white;
    bool built;
    bool detailed;

    readonly int[] lastLayers = new int[RowCount];
    readonly float[] flashUntil = new float[RowCount];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
    }

    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("EnemyBuffBoardUI");
        instance = go.AddComponent<EnemyBuffBoardUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        for (int i = 0; i < RowCount; i++)
            lastLayers[i] = -1;
    }

    void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    void Update()
    {
        if (!built)
            TryBuild();
        if (!built || root == null)
            return;

        // 封面 / 选枪 / 合成面板打开时先藏起来（它们的 sortingOrder 更高，没必要叠着看）
        if (MenuCovered())
        {
            if (root.activeSelf)
                root.SetActive(false);
            return;
        }
        if (!root.activeSelf)
            root.SetActive(true);

        if (Input.GetKeyDown(toggleKey))
        {
            detailed = !detailed;
            Layout();
        }

        Refresh();
    }

    static bool MenuCovered()
    {
        if (CoverUI.IsShowing || GunSelectUI.IsShowing)
            return true;

        UpgradeManager um = UpgradeManager.instance;
        if (um == null)
            return false;

        if (um.chooseGunPanel != null && um.chooseGunPanel.activeInHierarchy)
            return true;
        if (um.secondSelectPanel != null && um.secondSelectPanel.activeInHierarchy)
            return true;

        return false;
    }

    void TryBuild()
    {
        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return;

        font = CjkFont.Get();
        white = MakeWhiteSprite();

        root = new GameObject("EnemyBuffBoardRoot", typeof(RectTransform));
        root.layer = 5;
        root.transform.SetParent(canvas.transform, false);

        var rt = root.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(16f, -16f);

        var nested = root.AddComponent<Canvas>();
        nested.overrideSorting = true;
        nested.sortingOrder = 100;

        var bg = root.AddComponent<Image>();
        bg.sprite = white;
        bg.color = new Color(0.04f, 0.05f, 0.07f, 0.66f);
        bg.raycastTarget = false;

        var outline = root.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.45f, 0.3f, 0.45f);
        outline.effectDistance = new Vector2(2f, -2f);

        title = CreateLabel(root.transform, "Title", "", 19, FontStyle.Bold,
            new Color(0.95f, 0.72f, 0.35f), TextAnchor.MiddleLeft);

        for (int i = 0; i < RowCount; i++)
        {
            nameTexts[i] = CreateLabel(root.transform, "N" + i, "", 19, FontStyle.Bold,
                Color.white, TextAnchor.UpperLeft);
            bodyTexts[i] = CreateLabel(root.transform, "B" + i, "", 18, FontStyle.Normal,
                new Color(0.86f, 0.88f, 0.92f), TextAnchor.UpperLeft);
        }

        detailed = false;
        Layout();
        built = true;
    }

    /// <summary>展开/收起时重排。行高 28 与 104 差太多，必须显式重算。</summary>
    void Layout()
    {
        float w = detailed ? WidthDetail : WidthCompact;
        float rowH = detailed ? RowHDetail : RowHCompact;
        float h = PadTop + TitleH + RowCount * rowH + PadBottom;

        var rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(w, h);

        // 标题：横向拉满，左右各留 10
        SetTopLeft(title.rectTransform, 10f, -PadTop, -20f, TitleH);

        for (int i = 0; i < RowCount; i++)
        {
            float y = -(PadTop + TitleH + i * rowH);
            if (detailed)
            {
                // 展开：名字占一行，明细从下一行开始
                SetTopLeft(nameTexts[i].rectTransform, 10f, y, w - 20f, 24f);
                SetTopLeft(bodyTexts[i].rectTransform, 10f, y - 24f, w - 20f, rowH - 24f);
            }
            else
            {
                SetTopLeft(nameTexts[i].rectTransform, 10f, y, NameColW, rowH);
                SetTopLeft(bodyTexts[i].rectTransform, 10f + NameColW, y,
                           w - NameColW - 20f, rowH);
            }
        }
    }

    void Refresh()
    {
        int buffedKinds = 0;
        int totalLayers = 0;
        for (int i = 0; i < RowCount; i++)
        {
            int l = BuffRuntime.Get(Kinds[i]).buffLayers;
            totalLayers += l;
            if (l > 0)
                buffedKinds++;
        }

        title.text = "敌人进化　共 " + totalLayers + " 层　被强化 " + buffedKinds + "/3　（"
                     + toggleKey + (detailed ? " 收起）" : " 展开）");

        for (int i = 0; i < RowCount; i++)
        {
            EnemyKind k = Kinds[i];
            var s = BuffRuntime.Get(k);

            // 层数刚变化 → 这一行闪 0.9 秒（不弹窗、不打断）
            if (lastLayers[i] >= 0 && s.buffLayers > lastLayers[i])
                flashUntil[i] = Time.unscaledTime + 0.9f;
            lastLayers[i] = s.buffLayers;

            bool flash = Time.unscaledTime < flashUntil[i];

            Color tint = BuffRuntime.EnemyTint(k);
            nameTexts[i].color = flash
                ? Color.Lerp(tint, new Color(1f, 0.95f, 0.5f), 0.7f)
                : tint;

            nameTexts[i].text = BuffRuntime.KindShortName(k) + "　Lv." + s.buffLayers;

            if (detailed)
            {
                string[] lines = BuffRuntime.EnemyBuffLines(k);
                bodyTexts[i].text = lines.Length == 0
                    ? "尚未被强化"
                    : string.Join("\n", lines);
            }
            else
            {
                bodyTexts[i].text = s.buffLayers <= 0
                    ? "未被强化"
                    : BuffRuntime.EnemyBuffSummary(k);
            }

            bodyTexts[i].color = s.buffLayers <= 0
                ? new Color(0.52f, 0.55f, 0.6f)
                : (flash ? new Color(1f, 0.92f, 0.55f) : new Color(0.86f, 0.88f, 0.92f));
        }
    }

    // ---------- 小工具（与工程其它运行时 UI 同一套写法） ----------

    static Sprite MakeWhiteSprite()
    {
        var tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>左上角锚定：x/y 是相对面板左上角的内缩量（向下为负）。</summary>
    void SetTopLeft(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    Text CreateLabel(Transform parent, string name, string content, int size,
                     FontStyle style, Color color, TextAnchor align)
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
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }
}
