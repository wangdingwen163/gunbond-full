using UnityEngine;
using UnityEngine.UI;

/// <summary>【F 包 · 2026-11-01】首次遇敌提示：右下角一条卡片。
///
/// 为什么要它：敌人打法原来只写在图鉴里，而图鉴要主动打开 —— 玩家是在
/// "被象撞死的那一秒"才需要这句"免疫控制，换高单发"，不是事后去查。
///
/// 【v0.2cx】外观重做（鼎文：黑框框十分不好看）：
///   - 圆角卡片（运行时生成 9-slice 圆角贴图，不新增美术资源）+ 外投影
///   - 左侧 4px 类型色条：突袭兵橙 / 盾卫蓝 / 巨像红
///   - 淡入 0.12s、淡出 0.5s（CanvasGroup 统一控制）
/// 【v0.2cw】停留按字数 + 排队（新提示不再顶掉上一条）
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
    Image bg, accentBar, shadow;
    Text label;
    float hideAt;
    bool showing;

    readonly System.Collections.Generic.Queue<Tip> pending =
        new System.Collections.Generic.Queue<Tip>();

    const float BaseHold = 6f;
    const float PerChar = 0.08f;
    const float MinHold = 6f;
    const float MaxHold = 9f;
    const float FadeIn = 0.12f;
    const float FadeOut = 0.5f;

    static readonly Color BgColor = new Color(0.055f, 0.070f, 0.090f, 0.93f);
    static readonly Color TextColor = new Color(0.97f, 0.93f, 0.84f);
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
            text = "突袭兵：成群的快怪，先清边缘别被绕后";            accent = new Color(0.95f, 0.55f, 0.22f);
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
        label.text = tip.text;
        accentBar.color = tip.accent;

        int chars = string.IsNullOrEmpty(tip.text) ? 0 : tip.text.Length;
        float hold = Mathf.Clamp(BaseHold + PerChar * chars, MinHold, MaxHold);

        shadow.color = new Color(0f, 0f, 0f, 0.38f);
        bg.color = BgColor;
        label.color = TextColor;
        group.alpha = 0f;
        root.SetActive(true);
        showing = true;
        fadeT = 0f;
        hideAt = Time.unscaledTime + hold;

        Debug.Log("[提示条] 显示 " + chars + " 字 → 停留 " + hold.ToString("F1") + "s"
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

    static Image Card(Transform parent, string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = Rounded();
        img.type = Image.Type.Sliced;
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
        rt.sizeDelta = new Vector2(400f, 40f);

        // 投影（比卡片低 4px）
        shadow = Card(root.transform, "Shadow", new Color(0f, 0f, 0f, 0.38f));
        var srt = shadow.rectTransform;
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = Vector2.one;
        srt.offsetMin = new Vector2(2f, -5f);
        srt.offsetMax = new Vector2(2f, -7f);

        // 卡片底
        bg = Card(root.transform, "BG", BgColor);
        var brt = bg.rectTransform;
        brt.anchorMin = Vector2.zero;
        brt.anchorMax = Vector2.one;
        brt.offsetMin = Vector2.zero;
        brt.offsetMax = Vector2.zero;

        // 【v0.2dr】卡面换成「圆角 12 + 垂直渐变 + 顶部 1px 高光」的一张贴图，不再是纯色板
        bg.sprite = ToastBgSprite();
        bg.color = Color.white;
        bg.type = Image.Type.Simple;

        // 左侧类型色条（圆角、贴边）
        accentBar = Card(root.transform, "Accent", GoldColor);
        var art = accentBar.rectTransform;
        art.anchorMin = new Vector2(0f, 0f);
        art.anchorMax = new Vector2(0f, 1f);
        art.pivot = new Vector2(0f, 0.5f);
        art.offsetMin = new Vector2(10f, 8f);
        art.offsetMax = new Vector2(14f, -8f);

        label = new GameObject("T", typeof(RectTransform)).AddComponent<Text>();
        var lrt = label.GetComponent<RectTransform>();
        lrt.SetParent(root.transform, false);
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(24f, 0f);
        lrt.offsetMax = new Vector2(-12f, 0f);
        label.font = CjkFont.Get();
        label.fontSize = 13;
        label.color = TextColor;
        label.alignment = TextAnchor.MiddleLeft;
        // 【v0.2dp】必须一行：Wrap 会在 400 宽里折行 → 改用 Overflow（文案已按宽度卡过）
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.raycastTarget = false;
        label.supportRichText = true;

        // 文字投影：浅色小字压在深底上本来就糊，加一层偏移阴影拉出层次
        var sh = label.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.65f);
        sh.effectDistance = new Vector2(1f, -1f);

        root.SetActive(false);
    }

    /// <summary>【v0.2dr】提示框底：400x40、圆角 12、上亮下暗渐变、顶部 1px 高光。</summary>
    static Sprite ToastBgSprite()
    {
        if (s_bg != null) return s_bg;
        const int W = 400, H = 40;
        var px = new Color32[W * H];
        Color top = new Color(0.152f, 0.168f, 0.203f);
        Color bot = new Color(0.094f, 0.102f, 0.125f);
        for (int y = 0; y < H; y++)
        {
            Color baseC = Color.Lerp(bot, top, (float)y / (H - 1));
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - W * 0.5f) - (W * 0.5f - 12f);
                float qy = Mathf.Abs(y + 0.5f - H * 0.5f) - (H * 0.5f - 12f);
                float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                float d = -(Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - 12f);
                if (d <= -1.2f) { px[row + x] = new Color32(0, 0, 0, 0); continue; }
                Color c = baseC;
                // 顶部内侧 1px 高光
                if (y > H - 3.2f && y < H - 1.2f) c = Color.Lerp(c, Color.white, 0.10f);
                px[row + x] = new Color(c.r, c.g, c.b, Mathf.Clamp01(d + 0.6f));
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        s_bg = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        return s_bg;
    }

    static Sprite s_bg;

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
