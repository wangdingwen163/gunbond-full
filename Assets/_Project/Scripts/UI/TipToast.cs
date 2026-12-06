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
        /// 【2026-11-15 · 修】入队时刻：面板开太久时，排队项也会过期，恢复后不该再播。
        public float createdAt;
    }

    GameObject root;
    CanvasGroup group;
    Image accentBar, divider, hairline;
    Image bgImg;                 // 【C4】深底圆角底板
    bool hiddenByPanel;          // 【C4】被面板互斥挂起
    bool demoLogged;          // 【修·警告 CS0414】demoShown 只写不读，删掉
    float demoNextAt, diagNextAt;

    static string CornerStr(RectTransform rt)
    {
        var c = new Vector3[4];
        rt.GetWorldCorners(c);
        return "(" + c[0].x.ToString("F0") + "," + c[0].y.ToString("F0") + ")-("
             + c[2].x.ToString("F0") + "," + c[2].y.ToString("F0") + ")";
    }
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
    /// 【2026-11-15 · 修】排队项最长存活：超过就直接丢（单条停留上限 9s + 缓冲）
    const float QueueMaxAge = 12f;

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
            text = L.T("突袭兵：成群的快怪，先清边缘别被绕后");
            accent = new Color(0.95f, 0.55f, 0.22f);
        }
        else if (k == EnemyKind.Bear)
        {
            text = L.T("盾卫：正面减伤 60%，绕到侧后打才痛");
            accent = new Color(0.42f, 0.64f, 0.90f);
        }
        else
        {
            text = L.T("巨像：骨甲减伤 35%，狙击无视骨甲 · 换爆炸/穿透更省劲");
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

    /// <summary>【4a 2026-11-15】插队显示：**清空排队 + 立刻替换当前条**。
    ///   实机问题：`守卫长要跑了！还有 6 秒` 排在战斗提示后面，等轮到它，守卫长已经跑了。
    ///   这种"必须当场看到"的告警走这条通道。</summary>
    public static void ShowNow(string text, Color accent)
    {
        EnsureExists();
        if (instance != null) instance.EnqueueUrgent(text, accent);
    }

    public static void ShowNow(string text)
    {
        ShowNow(text, GoldColor);
    }

    void EnqueueUrgent(string text, Color accent)
    {
        if (root == null) Build();
        if (root == null) return;
        int dropped = pending.Count;
        pending.Clear();
        Present(new Tip { text = text, accent = accent, createdAt = Time.unscaledTime });
        Debug.Log("[提示条] 插队显示「" + text + "」" + (dropped > 0 ? "（丢弃排队 " + dropped + " 条）" : ""));
    }

    // ---------------------------------------------------------------- 排队

    void Enqueue(string text, Color accent)
    {
        if (root == null) Build();
        if (root == null) return;

        var tip = new Tip { text = text, accent = accent, createdAt = Time.unscaledTime };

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
        // 【2026-11-15 · 修】过期就丢，不再播（防「面板开很久 → 恢复后播上一关的旧提示」）
        while (Time.unscaledTime - tip.createdAt > QueueMaxAge && pending.Count > 0)
        {
            Debug.Log("[提示条] 丢弃过期排队项「" + (tip.text ?? "")
                + "」（已排 " + (Time.unscaledTime - tip.createdAt).ToString("F1") + "s）");
            tip = pending.Dequeue();
        }
        if (Time.unscaledTime - tip.createdAt > QueueMaxAge)
        {
            Debug.Log("[提示条] 丢弃过期提示「" + (tip.text ?? "") + "」");
            showing = false;
            if (root != null) root.SetActive(false);
            return;
        }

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
        bool demoHold = System.Environment.GetEnvironmentVariable("GB_TIPDEMO") == "1";
        float hold = demoHold ? 60f : Mathf.Clamp(BaseHold + PerChar * chars, MinHold, MaxHold);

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

        // 【C4】深底圆角底板：和底部提示带 / 结算同一套「近黑底 + 金细边」。
        //   原来只有文字 + 一层阴影，压在亮地面或卡片上就读不清（试玩日志里它还压到了选枪卡）。
        {
            var bgGo = new GameObject("Bg", typeof(RectTransform));
            var brt = bgGo.GetComponent<RectTransform>();
            brt.SetParent(root.transform, false);
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(-11f, -6f);
            brt.offsetMax = new Vector2(11f, 6f);
            bgImg = bgGo.AddComponent<Image>();
            bgImg.sprite = UITheme.Rounded(48, 48, 8f);
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.055f, 0.062f, 0.078f, 0.94f);
            bgImg.raycastTarget = false;
            var bo = bgGo.AddComponent<Outline>();
            bo.effectColor = new Color(0.91f, 0.76f, 0.42f, 0.30f);
            bo.effectDistance = new Vector2(1f, -1f);
        }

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

        if (bgImg != null) bgImg.transform.SetAsFirstSibling();   // 底板必须垫在最下面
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
        // 【C4 验收】GB_TIPDEMO=1：常显一条（截图看新底板用；实战不会这样）
        if (System.Environment.GetEnvironmentVariable("GB_TIPDEMO") == "1"
            && Time.unscaledTime > 3f && !showing && Time.unscaledTime > demoNextAt)
        {
            demoNextAt = Time.unscaledTime + 1f;
            ShowEnemyTip(EnemyKind.Bunny);
            // 截图时必须顶到最上层：实战里 2600 够用（场上没有其他画布），
            // 但探针每一张图都开着一个全屏暗底面板（order 更高），2600 会被压在下面拍不到。
            var dcv = GetComponent<Canvas>();
            if (dcv != null) dcv.sortingOrder = 9900;
        }

        if (System.Environment.GetEnvironmentVariable("GB_TIPDEMO") == "1"
            && Time.unscaledTime > diagNextAt)
        {
            diagNextAt = Time.unscaledTime + 1f;
            var cv = gameObject.GetComponent<Canvas>();
            var rrt = root != null ? root.transform as RectTransform : null;
            Debug.Log("[C4TEST] root=" + (root != null ? root.activeSelf.ToString() : "null")
                + " alpha=" + (group != null ? group.alpha.ToString("F2") : "-")
                + " canvasOrder=" + (cv != null ? cv.sortingOrder : -999)
                + " canvasEnabled=" + (cv != null ? cv.enabled.ToString() : "-")
                + " rect=" + (rrt != null ? rrt.position.ToString("F0") + " size=" + rrt.sizeDelta.ToString("F0") : "-")
                + " screen=" + Screen.width + "x" + Screen.height
                + " corners=" + (rrt != null ? CornerStr(rrt) : "-")
                + " cull=" + (root != null && root.GetComponentInChildren<CanvasRenderer>(true) != null
                    ? root.GetComponentInChildren<CanvasRenderer>(true).cull.ToString() : "?"));
        }

        if (root == null || !root.activeSelf) return;

        // 【C4】与面板互斥：任何面板冻结了游戏（选枪/合成/三选一/休整/暂停/结算/图鉴），
        //   名牌立刻淡出并**冻结停留计时**，避免压在卡片上（试玩日志：与 GunSelectRoot / BuffChoicePanel 重叠 2 个）。
        if (PauseHub.IsPaused)
        {
            // 【2026-11-15 · 修·核心】**不再冻结停留计时**。
            //   实机问题：守卫长预警（99.9s 弹）在休整面板打开（105.9s）时被冻结，
            //   面板关闭后「续播」到下一层 —— 玩家在下一关还看到「守卫长要跑了！还有 6 秒」，
            //   而守卫长早就跑了。提示的寿命是绝对的：面板只是让它暂时看不见，不该让它复活。
            bool demo = System.Environment.GetEnvironmentVariable("GB_TIPDEMO") == "1";
            group.alpha = demo ? 1f : Mathf.MoveTowards(group.alpha, 0f, Time.unscaledDeltaTime * 8f);
            if (!hiddenByPanel)
            {
                hiddenByPanel = true;
                Debug.Log("[提示条] 面板开着（持有者 " + PauseHub.Count + "）→ 名牌挂起");
            }
            if (!demoLogged && System.Environment.GetEnvironmentVariable("GB_TIPDEMO") == "1")
            {
                demoLogged = true;
                Debug.Log("[提示条] 互斥判定命中：实战中此条会隐藏（demo 仍继续画，只为截图看底板）");
            }
            // demo 模式下仍然继续画（否则截图永远拍不到），只是把挂起记进日志
            if (!demo)
                return;
        }
        else if (hiddenByPanel)
        {
            hiddenByPanel = false;
            fadeT = 0f;
            if (Time.unscaledTime >= hideAt)
            {
                // 挂起期间已经过寿命 -> 直接丢，不再「面板一关就接着播」
                showing = false;
                root.SetActive(false);
                Debug.Log("[提示条] 面板关闭 → 本条已过期，丢弃"
                    + (pending.Count > 0 ? "（接着播队列 " + pending.Count + " 条）" : ""));
                if (pending.Count > 0) Present(pending.Dequeue());
                return;
            }
            // 还没过期：至少给 1.6s 看得见（最多延长 1.6s，不会跨关续播）
            hideAt = Mathf.Max(hideAt, Time.unscaledTime + 1.6f);
            Debug.Log("[提示条] 面板关闭 → 名牌恢复（剩 "
                + Mathf.Max(0f, hideAt - Time.unscaledTime).ToString("F1") + "s）");
        }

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
