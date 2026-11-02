using UnityEngine;
using UnityEngine.UI;

/// <summary>【F 包 · 2026-11-01】首次遇敌提示：右下角一条，4 秒淡出。
///
/// 为什么要它：敌人打法原来只写在图鉴里，而图鉴要主动打开 —— 玩家是在
/// "被象撞死的那一秒"才需要这句"免疫控制，换高单发"，不是事后去查。
///
/// 硬约束：**不许压到任何 HUD**。每次显示都会把自身矩形和所有低层画布的
/// 可见图形求交，重叠数写进日志（验收判据 = 0）。
/// </summary>
public class TipToast : MonoBehaviour
{
    public static TipToast instance;

    // 【修·2026-11-01】"第一次遇到"必须按**每局**算。
    //   上一版用的是存档级 MetaProgress.EnemySeen()，老档早就记过兔/熊/象 ⇒ 一次都不弹。
    static readonly System.Collections.Generic.HashSet<EnemyKind> seenThisRun =
        new System.Collections.Generic.HashSet<EnemyKind>();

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

    GameObject root;
    Text label;
    Image bg;
    float hideAt;
    bool showing;

    /// <summary>【v0.2cw】需要排队显示的提示（旧的会被新的顶掉 → 交火中还没看清就没了）。</summary>
    readonly System.Collections.Generic.Queue<string> pending =
        new System.Collections.Generic.Queue<string>();

    const float BaseHold = 6f;
    const float PerChar = 0.08f;
    const float MinHold = 6f;
    const float MaxHold = 9f;
    static readonly Color BgColor = new Color(0.05f, 0.06f, 0.08f, 0.82f);
    static readonly Color TextColor = new Color(0.98f, 0.92f, 0.78f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; }

    public static void EnsureExists()
    {
        if (instance != null) return;
        var go = new GameObject("TipToast");
        instance = go.AddComponent<TipToast>();
    }

    /// <summary>每局第一次遇到该类敌人才提示。</summary>
    public static void ShowEnemyTipOnce(EnemyKind k)
    {
        if (!seenThisRun.Add(k)) return;
        ShowEnemyTip(k);
    }

    public static void ShowEnemyTip(EnemyKind k)
    {
        string text;
        if (k == EnemyKind.Bunny) text = "突袭兵：成群的快怪，先清边缘别被绕后";
        else if (k == EnemyKind.Bear) text = "盾卫：正面减伤 60%，绕到侧后打才痛";
        else text = "巨像：免疫控制（冰冻/减速无效）+ 骨甲，换高单发或穿透";
        Show(text);
    }

    public static void Show(string text)
    {
        EnsureExists();
        if (instance != null) instance.Enqueue(text);
    }

    /// <summary>【v0.2cw】正在显示就先排队，不再直接顶掉上一条。</summary>
    void Enqueue(string text)
    {
        if (root == null) Build();
        if (root == null) return;

        if (showing || pending.Count > 0)
        {
            pending.Enqueue(text);
            Debug.Log("[提示条] 排队（前一条还没看完）→ 队列 " + pending.Count + " 条");
            return;
        }
        Present(text);
    }

    /// <summary>【v0.2cw】停留时长按字数算：6s + 0.08s × 字数，夹在 6~9s。
    ///   巨像那条 31 字 → 8.5s；短的 19 字 → 7.5s。</summary>
    void Present(string text)
    {
        label.text = text;
        bg.color = BgColor;
        label.color = TextColor;
        root.SetActive(true);
        showing = true;

        int chars = string.IsNullOrEmpty(text) ? 0 : text.Length;
        float hold = Mathf.Clamp(BaseHold + PerChar * chars, MinHold, MaxHold);
        hideAt = Time.unscaledTime + hold;

        Debug.Log("[提示条] 显示 " + chars + " 字 → 停留 " + hold.ToString("F1") + "s"
            + (pending.Count > 0 ? "（后面还排着 " + pending.Count + " 条）" : ""));
        LogOverlap();
    }

    void Build()
    {
        Canvas canvas = gameObject.GetComponent<Canvas>();
        if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 2600;   // HUD(0)之上，选卡(200)/图鉴(6600)/结算(6000)之下

        var sc = gameObject.GetComponent<CanvasScaler>();
        if (sc == null) sc = gameObject.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1600f, 900f);
        sc.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        sc.matchWidthOrHeight = 0.5f;

        root = new GameObject("TipRoot", typeof(RectTransform));
        var rt = root.GetComponent<RectTransform>();
        rt.SetParent(transform, false);
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-40f, 120f);   // 右下角，离底 120（避开底部 HUD）
        rt.sizeDelta = new Vector2(560f, 56f);

        bg = root.AddComponent<Image>();
        bg.color = new Color(0.05f, 0.06f, 0.08f, 0.82f);
        bg.raycastTarget = false;

        label = new GameObject("T", typeof(RectTransform)).AddComponent<Text>();
        var lrt = label.GetComponent<RectTransform>();
        lrt.SetParent(root.transform, false);
        lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(18f, 4f); lrt.offsetMax = new Vector2(-18f, -4f);
        label.font = CjkFont.Get();
        label.fontSize = 19;
        label.color = new Color(0.98f, 0.92f, 0.78f);
        label.alignment = TextAnchor.MiddleLeft;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.supportRichText = true;

        root.SetActive(false);
    }

    void Update()
    {
        if (root == null || !root.activeSelf) return;
        if (Time.unscaledTime < hideAt) return;

        float k = (Time.unscaledTime - hideAt) / 0.5f;
        if (k < 1f)
        {
            var c = bg.color; c.a = 0.82f * (1f - k); bg.color = c;
            var t = label.color; t.a = 1f - k; label.color = t;
            return;
        }

        // 【v0.2cw】一条看完 → 把排队里的下一条放出来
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
