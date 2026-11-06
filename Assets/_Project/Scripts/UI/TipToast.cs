using UnityEngine;
using UnityEngine.UI;

/// <summary>【F 包 · 2026-11-01】首次遇敌提示：右下角一条名牌。
///
/// 为什么要它：敌人打法原来只写在图鉴里，而图鉴要主动打开 —— 玩家是在
/// "被象撞死的那一秒"才需要这句"免疫控制，换高单发"，不是事后去查。
///
/// 【v0.2ds】改成 Hades 式敌人名牌（鼎文选定方案 A）：
///   - **整块矩形底板删掉** —— 保留底板就还是"通知弹窗"，不像游戏内信息
///   - 左侧 3px 类型色竖条（突袭兵橙 / 盾卫蓝 / 巨像红）
///   - 名字 14px 粗白 + 1px 竖分隔 + 说明 12px 灰
///   - 底部 1px 从左向右渐隐发丝线，收住视觉重量
///   - 宽自适应文字（按真实字宽算，不写死 400），高 30
///   - 淡入 0.15s、淡出 0.35s
///
/// 硬约束：**不许压到任何 HUD**。每次显示都会把自身矩形和所有低层画布的
/// 可见图形求交，重叠数写进日志（验收判据 = 0）。
/// </summary>
public class TipToast : MonoBehaviour
{
    public static TipToast instance;

    // 每局第一次遇到才提示（存档级会漏弹，见 v0.2cd）
    static readonly System.Collections.Generic.HashSet<EnemyKind> seenThisRun =
        new System.Collections.Generic.HashSet<EnemyKind>();

    struct Tip
    {
        public string text;
        public Color accent;
    }

    GameObject root;
    CanvasGroup group;
    Image accentBar, divider, hairline;
    Text nameText, descText;
    float hideAt;
    bool showing;

    readonly System.Collections.Generic.Queue<Tip> pending =
        new System.Collections.Generic.Queue<Tip>();

    const float BarH = 30f;
    const float BaseHold = 6f;
    const float PerChar = 0.08f;
    const float MinHold = 6f;
    const float MaxHold = 9f;
    const float FadeIn = 0.15f;
    const float FadeOut = 0.35f;

    static readonly Color TextColor = new Color(0.97f, 0.95f, 0.91f);
    static readonly Color DescColor = new Color(0.63f, 0.66f, 0.72f);
    static readonly Color GoldColor = new Color(0.85f, 0.72f, 0.45f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; }

    // ---------------------------------------------------------------- 对外

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("TipToast");
        instance = go.AddComponent<TipToast>();
    }

    /// <summary>新一局开始：清空本局的"已提示"记录（`LevelDirector.StartRun` 调）。</summary>
    public static void ResetRun()
    {
        seenThisRun.Clear();
        if (instance != null) instance.ClearQueue();
        Debug.Log("[提示条] 本局记录已清空（每局第一次遇敌才会提示）");
    }

    void ClearQueue()
    {
        pending.Clear();
        showing = false;
        if (root != null) root.SetActive(false);
    }

    public static void ShowEnemyTipOnce(EnemyKind k)
    {
        if (!seenThisRun.Add(k)) return;
        ShowEnemyTip(k);
    }

    public static void ShowEnemyTip(EnemyKind k)
    {
        string text;
        Color accent;
        if (k == EnemyKind.Bunny)
        {
            text = "突袭兵：成群的快怪，先清边缘别被绕后";
            accent = new Color(0.95f, 0.55f, 0.22f);
        }
        else if (k == EnemyKind.Bear)
        {
            text = "盾卫：正面减伤 60%，绕到侧后打才痛";
            accent = new Color(0.42f, 0.64f, 0.90f);
        }
        else
        {
            text = "巨像：免疫控制与骨甲，换高单发或穿透";
            accent = new Color(0.88f, 0.36f, 0.30f);
        }
        Show(text, accent);
    }

    public static void Show(string text)
    {
        Show(text, GoldColor);
    }

    public static void Show(string text, Color accent)
    {
        EnsureExists();
        if (instance != null) instance.Enqueue(text, accent);
    }

    // ---------------------------------------------------------------- 排队

    void Enqueue(string text, Color accent)
    {
        if (root == null) Build();
        if (root == null) return;

        var tip = new Tip { text = text, accent = accent };

        if (showing || pending.Count > 0)
        {
            pending.Enqueue(tip);
            Debug.Log("[提示条] 排队（前一条还没看完）→ 队列 " + pending.Count + " 条");
            return;
        }
        Present(tip);
    }

    void Present(Tip tip)
    {
        string text = tip.text ?? "";
        string name = text, desc = "";
        int cut = text.IndexOf('：');
        if (cut < 0) cut = text.IndexOf(':');
        if (cut > 0)
        {
            name = text.Substring(0, cut);
            desc = text.Substring(cut + 1);
        }

        accentBar.color = tip.accent;
        nameText.text = name;
        descText.text = desc;

        // 宽度按真实字宽算（原来写死 400，短文案会留一大片空）
        nameText.fontSize = 14;
        descText.fontSize = 12;
        float nameW = nameText.preferredWidth;
        float descW = desc.Length > 0 ? descText.preferredWidth : 0f;
        float W = 10f + 3f + 9f + nameW + 10f;
        if (desc.Length > 0) W += 8f + 1f + 8f + descW;

        // 太宽就压说明字号（不折行：名牌必须是一行）
        for (int fs = 12; fs >= 10 && W > 600f; fs--)
        {
            descText.fontSize = fs;
            descW = descText.preferredWidth;
            W = 10f + 3f + 9f + nameW + 10f + 8f + 1f + 8f + descW;
        }

        var rt = root.transform as RectTransform;
        rt.sizeDelta = new Vector2(Mathf.Ceil(W), BarH);

        // 名字 / 分隔 / 说明 依次排
        var nrt = nameText.rectTransform;
        nrt.anchoredPosition = new Vector2(22f, 0f);
        nrt.sizeDelta = new Vector2(Mathf.Ceil(nameW) + 2f, BarH);

        bool hasDesc = desc.Length > 0;
        if (divider != null) divider.gameObject.SetActive(hasDesc);
        if (descText != null) descText.gameObject.SetActive(hasDesc);

        if (hasDesc)
        {
            float dx = 22f + nameW + 8f;
            var drt = divider.rectTransform;
            drt.anchoredPosition = new Vector2(dx, 0f);

            var drt2 = descText.rectTransform;
            drt2.anchoredPosition = new Vector2(dx + 9f, 0f);
            drt2.sizeDelta = new Vector2(Mathf.Ceil(descW) + 2f, BarH);
        }

        int chars = text.Length;
        float hold = Mathf.Clamp(BaseHold + PerChar * chars, MinHold, MaxHold);

        group.alpha = 0f;
        fadeT = 0f;
        root.SetActive(true);
        showing = true;
        hideAt = Time.unscaledTime + hold;

        Debug.Log("[提示条] 显示 " + chars + " 字 · 宽 " + Mathf.Ceil(W) + " · 停留 " + hold.ToString("F1") + "s"
            + (pending.Count > 0 ? "（后面还排着 " + pending.Count + " 条）" : ""));
        LogOverlap();
    }

    // ---------------------------------------------------------------- 构建

    /// <summary>【v0.2db】外部组件（层名提示）复用同一张圆角贴图，避免重复生成。</summary>
    public static Sprite RoundedSprite() { return Rounded(); }

    /// <summary>运行时生成 9-slice 圆角贴图（不新增美术资源）。</summary>
    static Sprite s_round;
    static Sprite Rounded()
    {
        if (s_round != null) return s_round;
        const int S = 64, R = 18;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.name = "T_TipRound";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(R - (x + 0.5f), (x + 0.5f) - (S - R)));
                float dy = Mathf.Max(0f, Mathf.Max(R - (y + 0.5f), (y + 0.5f) - (S - R)));
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(R - d + 0.5f);
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        s_round = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(R, R, R, R));
        return s_round;
    }

    static Sprite s_solid;
    static Sprite Solid()
    {
        if (s_solid != null) return s_solid;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.name = "T_TipSolid";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(new Color32[] {
            new Color32(255,255,255,255), new Color32(255,255,255,255),
            new Color32(255,255,255,255), new Color32(255,255,255,255) });
        tex.Apply();
        s_solid = Sprite.Create(tex, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f), 100f);
        return s_solid;
    }

    /// <summary>发丝线：256x1，从左 alpha 90 渐隐到右 0。</summary>
    static Sprite s_hair;
    static Sprite Hairline()
    {
        if (s_hair != null) return s_hair;
        const int W = 256;
        var tex = new Texture2D(W, 1, TextureFormat.RGBA32, false);
        tex.name = "T_TipHair";
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[W];
        for (int x = 0; x < W; x++)
        {
            float t = 1f - (float)x / (W - 1);
            px[x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(90f * t * t));
        }
        tex.SetPixels32(px);
        tex.Apply();
        s_hair = Sprite.Create(tex, new Rect(0, 0, W, 1), new Vector2(0f, 0.5f), 100f);
        return s_hair;
    }

    Image Bar(Transform parent, string name, Color c, Sprite sp, Vector2 size, Vector2 pos, Vector2 pivot)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.sprite = sp;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    void Build()
    {
        Canvas canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 2600;

        var sc = gameObject.GetComponent<CanvasScaler>();
        if (sc == null) sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1600f, 900f);
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        sc.matchWidthOrHeight = 0.5f;

        group = gameObject.GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        root = new GameObject("TipRoot", typeof(RectTransform));
        var rt = root.GetComponent<RectTransform>();
        rt.SetParent(transform, false);
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-40f, 120f);
        rt.sizeDelta = new Vector2(320f, BarH);

        // 左侧类型色条：3 x 18，垂直居中
        accentBar = Bar(root.transform, "Accent", GoldColor, Solid(), new Vector2(3f, 18f),
            Vector2.zero, new Vector2(0f, 0.5f));

        // 名字
        nameText = Label("Name", 14, FontStyle.Bold, TextColor);
        // 竖分隔
        divider = Bar(root.transform, "Div", new Color(1f, 1f, 1f, 0.16f), Solid(),
            new Vector2(1f, 16f), new Vector2(0f, 0f), new Vector2(0f, 0.5f));
        // 说明
        descText = Label("Desc", 12, FontStyle.Normal, DescColor);

        // 底部发丝线（横向拉伸到整条）
        var hairGo = new GameObject("Hair", typeof(RectTransform));
        var hrt = hairGo.GetComponent<RectTransform>();
        hrt.SetParent(root.transform, false);
        hrt.anchorMin = new Vector2(0f, 0f);
        hrt.anchorMax = new Vector2(1f, 0f);
        hrt.pivot = new Vector2(0f, 0f);
        hrt.anchoredPosition = Vector2.zero;
        hrt.sizeDelta = new Vector2(0f, 1f);
        hairline = hairGo.AddComponent<Image>();
        hairline.sprite = Hairline();
        hairline.color = Color.white;
        hairline.raycastTarget = false;

        root.SetActive(false);
    }

    Text Label(string name, int size, FontStyle style, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(root.transform, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(100f, BarH);

        var t = go.AddComponent<Text>();
        t.font = CjkFont.Get();
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAnchor.MiddleLeft;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        t.raycastTarget = false;
        t.supportRichText = true;

        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
        sh.effectDistance = new Vector2(1f, -1f);
        return t;
    }

    // ---------------------------------------------------------------- 每帧

    float fadeT;

    void Update()
    {
        if (root == null || !root.activeSelf) return;

        float now = Time.unscaledTime;
        if (now < hideAt)
        {
            if (fadeT < FadeIn)
            {
                fadeT = Mathf.Min(FadeIn, fadeT + Time.unscaledDeltaTime);
                group.alpha = fadeT / FadeIn;
            }
            return;
        }

        float k = (now - hideAt) / FadeOut;
        if (k < 1f)
        {
            group.alpha = 1f - k;
            return;
        }

        showing = false;
        root.SetActive(false);
        if (pending.Count > 0) Present(pending.Dequeue());
    }

    /// <summary>验收：与所有低层画布的可见图形求交，重叠数应为 0。</summary>
    void LogOverlap()
    {
        var mine = new Vector3[4];
        (root.transform as RectTransform).GetWorldCorners(mine);
        float x0 = Mathf.Min(mine[0].x, mine[2].x), x1 = Mathf.Max(mine[0].x, mine[2].x);
        float y0 = Mathf.Min(mine[0].y, mine[2].y), y1 = Mathf.Max(mine[0].y, mine[2].y);

        int hit = 0;
        string who = "";
        Canvas[] cans = Object.FindObjectsOfType<Canvas>();
        var corners = new Vector3[4];
        for (int i = 0; i < cans.Length; i++)
        {
            Canvas c = cans[i];
            if (c == null || c.sortingOrder >= 2600) continue;
            Graphic[] gs = c.GetComponentsInChildren<Graphic>();
            for (int j = 0; j < gs.Length; j++)
            {
                Graphic g = gs[j];
                if (g == null || !g.isActiveAndEnabled || !g.raycastTarget) continue;
                RectTransform r = g.rectTransform;
                if (r == root.transform) continue;
                r.GetWorldCorners(corners);
                float a0 = Mathf.Min(corners[0].x, corners[2].x), a1 = Mathf.Max(corners[0].x, corners[2].x);
                float b0 = Mathf.Min(corners[0].y, corners[2].y), b1 = Mathf.Max(corners[0].y, corners[2].y);
                if (a1 <= x0 || a0 >= x1 || b1 <= y0 || b0 >= y1) continue;
                hit++;
                if (who.Length < 60) who += g.gameObject.name + " ";
            }
        }
        Debug.Log("[提示条] 显示：右下 " + x0.ToString("F0") + "~" + x1.ToString("F0")
            + " / " + y0.ToString("F0") + "~" + y1.ToString("F0")
            + " · 与 HUD 重叠 " + hit + " 个" + (hit == 0 ? " OK" : "（" + who + "）"));
    }
}
