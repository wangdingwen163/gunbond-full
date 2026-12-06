using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P2-A2 · 2026-10-02】敌人头顶血条。
///
/// 目的：让「生命强化」这类体感型副作用在战局里看得见。
///   玩测发现：选了"熊 · 生命 +35%"之后，场上老怪"没感觉变厚"——
///   根本原因是**游戏里压根没有敌人血条，血量变化没有任何观测通道**。
///
/// 做法：一个 Screen-Space Overlay Canvas + 血条池，每帧把活着的敌人头顶
///   （世界坐标 + worldOffset）投影到屏幕坐标，摆好血条。
///   * 条「填充」= 当前血量比例
///   * 条「宽度」= 最大生命 / 基准生命  → 所以「生命 +35%」会让条直接变宽
///   * 条「颜色」= 被强化过的敌人用更深的红（和 EnemyHealth 的红色标记呼应）
///
/// 与现有 UI 的关系：独立 Canvas，sortingOrder = -5（排在主 HUD 下面），
///   不碰 CanvasGroup / GraphicRaycaster，raycastTarget 全部关掉。
/// </summary>
public class EnemyHealthBarUI : MonoBehaviour
{
    public static EnemyHealthBarUI instance;

    [Header("尺寸")]
    public float barHeight = 7f;
    public float baseWidth = 44f;
    [Tooltip("最宽 = baseWidth * 此值（防止被强化太多次后条长到离谱）")]
    public float maxWidthMul = 2.5f;
    [Tooltip("血条相对敌人原点的世界偏移（抬高到头顶）")]
    public Vector3 worldOffset = new Vector3(0f, 1.68f, 0f);   // 【P4-13】鼎文选定 1.68

    [Header("颜色")]
    public Color bgColor = new Color(0f, 0f, 0f, 0.55f);
    public Color fillColor = new Color(1f, 0.35f, 0.25f, 1f);
    public Color buffedFillColor = new Color(1f, 0.12f, 0.06f, 1f);

    [Header("行为")]
    [Tooltip("满血时也显示血条（默认关：小杂兵一枪就死，挂条太杂乱）")]
    public bool showWhenFull = false;
    [Tooltip("被强化过的敌人即使满血也显示（它是风险标签，值得提示）")]
    public bool alwaysShowIfBuffed = true;
    public int maxBars = 128;

    Canvas canvas;
    Camera cam;
    static Sprite whiteSprite;

    class Bar
    {
        public GameObject go;
        public RectTransform rt;
        public RectTransform fillRt;
        public Image fill;
        public Outline rim;
        public EnemyHealth target;
    }

    readonly List<Bar> pool = new List<Bar>();

    int bossTestIdx = -1;      // 【验收用】GB_BOSSTEST=1 → 0（把第 1 只敌人当首领）
    bool previewBars;          // 【验收用】GB_BARPREVIEW=1 → 画两条静态对照条
    bool previewLogged;
    bool bossLogged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
        whiteSprite = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBoot()
    {
        EnsureExists();
    }

    public static void EnsureExists()
    {
        if (instance != null)
            return;
        var go = new GameObject("EnemyHealthBarUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<EnemyHealthBarUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        // 【P4-13 · 取证】GB_BARFULL=1：满血也显示血条，方便截图看血条形状
        if (System.Environment.GetEnvironmentVariable("GB_BARFULL") == "1") showWhenFull = true;
        // 【P4-13 取证】GB_BAROFF=1.68|1.72|1.76 三档高度对比
        string bo = System.Environment.GetEnvironmentVariable("GB_BAROFF");
        if (!string.IsNullOrEmpty(bo))
        {
            float y; if (float.TryParse(bo, out y)) worldOffset = new Vector3(0f, y, 0f);
        }
        if (System.Environment.GetEnvironmentVariable("GB_BOSSTEST") == "1") bossTestIdx = 0;
        if (System.Environment.GetEnvironmentVariable("GB_BARPREVIEW") == "1") previewBars = true;
        BuildCanvas();
    }

    void BuildCanvas()
    {
        var cgo = new GameObject("EnemyBarCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        cgo.transform.SetParent(transform, false);

        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -5;   // 排在主 HUD 之下，不遮住现有界面

        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    static Sprite White
    {
        get
        {
            if (whiteSprite == null)
            {
                var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 100f);
            }
            return whiteSprite;
        }
    }

    /// <summary>【A2b · 验收用】两条静态对照条：左杂兵（白 1px 边）/ 右首领（金 2px 边）。
    ///   走的是和实战**完全相同**的上色路径（GetBar + rim），只是位置写死。</summary>
    int DrawPreview(int used)
    {
        used = DrawStatic(used, Screen.width * 0.36f, Screen.height * 0.50f, 150f, 0.62f, false);
        used = DrawStatic(used, Screen.width * 0.64f, Screen.height * 0.50f, 150f, 0.62f, true);
        if (!previewLogged)
        {
            previewLogged = true;
            // 血条画布平时 sortingOrder = -5（压在 HUD 下）。截图时被上层暗底盖住 → 临时顶到最上
            canvas.sortingOrder = 9500;
            Debug.Log("[A2b] 预览条：左 = 杂兵（白 1px α0.10）· 右 = 首领（金 2px α0.95）");
        }
        return used;
    }

    int DrawStatic(int used, float sx, float sy, float w, float ratio, bool boss)
    {
        Bar b = GetBar(used);
        if (!b.go.activeSelf) b.go.SetActive(true);
        b.rt.sizeDelta = new Vector2(w, barHeight);
        b.rt.position = new Vector3(sx, sy, 0f);
        b.fillRt.sizeDelta = new Vector2(Mathf.Max(0f, w * ratio - 2f), barHeight - 2f);
        b.fill.color = boss ? buffedFillColor : fillColor;
        if (b.rim != null)
        {
            b.rim.effectColor = boss ? new Color(0.91f, 0.76f, 0.42f, 0.95f)
                                     : new Color(1f, 1f, 1f, 0.10f);
            b.rim.effectDistance = boss ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
        }
        return used + 1;
    }

    Bar GetBar(int index)
    {
        while (pool.Count <= index)
        {
            var b = new Bar();

            b.go = new GameObject("EnemyBar" + pool.Count, typeof(RectTransform), typeof(Image));
            b.go.transform.SetParent(canvas.transform, false);
            b.rt = b.go.GetComponent<RectTransform>();
            b.rt.anchorMin = Vector2.zero;
            b.rt.anchorMax = Vector2.zero;
            b.rt.pivot = new Vector2(0.5f, 0f);

            // 【P4-13 · A2】底槽改圆角深板 + 1px 描边（原来是一条纯色方块）
            var bg = b.go.GetComponent<Image>();
            bg.sprite = UITheme.Rounded(64, 16, 4f);
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0f, 0f, 0f, 0.62f);
            bg.raycastTarget = false;

            var rim = b.go.AddComponent<Outline>();
            rim.effectColor = new Color(1f, 1f, 1f, 0.10f);
            rim.effectDistance = new Vector2(1f, -1f);
            b.rim = rim;

            var fgo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fgo.transform.SetParent(b.go.transform, false);
            b.fillRt = fgo.GetComponent<RectTransform>();
            b.fillRt.anchorMin = new Vector2(0f, 0.5f);
            b.fillRt.anchorMax = new Vector2(0f, 0.5f);
            b.fillRt.pivot = new Vector2(0f, 0.5f);
            b.fillRt.anchoredPosition = Vector2.zero;
            b.fill = fgo.GetComponent<Image>();
            b.fill.sprite = UITheme.Rounded(64, 12, 3f);
            b.fill.type = Image.Type.Sliced;
            b.fill.color = fillColor;
            b.fill.raycastTarget = false;

            // 填充内缩 1px，让底槽露一圈黑边（否则整条像一块实心色）
            b.fillRt.anchoredPosition = new Vector2(1f, 0f);

            b.go.SetActive(false);
            pool.Add(b);
        }
        return pool[index];
    }

    void LateUpdate()
    {
        if (canvas == null)
            return;
        if (cam == null)
            cam = Camera.main;
        if (cam == null)
            return;

        var list = EnemyHealth.All;
        int used = 0;

        for (int i = 0; i < list.Count && used < maxBars; i++)
        {
            var e = list[i];
            if (e == null || e.isdead)
                continue;

            float ratio = e.HpRatio;

            // 【2026-10-02 鼎文反馈】满血的小杂兵不挂条（一枪就死，挂了太杂乱）；
            // 但"被强化过"的敌人例外 —— 它是风险标签，要能看见。
            bool buffed = e.BuffLayers > 0;

            // 【A2b】首领金边：BossPhase 在身上的就是真 Boss（第 2 层巨像三阶段）
            bool boss = e.GetComponent<BossPhase>() != null;
            if (!boss && bossTestIdx == used)
            {
                boss = true;   // 【验收用】GB_BOSSTEST=1：把第 1 只敌人当首领画金边
            }

            // 首领的血条**永远显示**（满血也挂），它是"这条命值得盯"的信号
            if (!boss && !showWhenFull && ratio >= 0.999f && !(alwaysShowIfBuffed && buffed))
                continue;

            Vector3 sp = cam.WorldToScreenPoint(e.transform.position + worldOffset);
            if (sp.z <= 0f)
                continue;

            // 生命强化的可见化：条宽随「最大生命 / 基准生命」增长
            float wMul = Mathf.Clamp(e.MaxHpWidthMul, 1f, maxWidthMul);
            float w = baseWidth * wMul;

            // 【P4-2 · B3 修】屏幕外不画条：血条是「世界锚点 + 屏幕投影」，敌人一出屏就落到负坐标，
            //   实机根本看不见，但 DebugPanel 的自查会把它一直记成「UI 出界」（永远挂在清单里）。
            //   pivot = (0.5, 0)：底边中点 = sp，所以横向要留半个条宽，纵向要从底到顶都进屏。
            //   半条压边也不画 —— 切一半比不画更难看。
            if (sp.x - w * 0.5f < 0f || sp.x + w * 0.5f > Screen.width
                || sp.y < 0f || sp.y + barHeight > Screen.height)
                continue;

            Bar b = GetBar(used);
            b.target = e;
            if (!b.go.activeSelf)
                b.go.SetActive(true);

            b.rt.sizeDelta = new Vector2(w, barHeight);
            b.rt.position = new Vector3(sp.x, sp.y, 0f);

            b.fillRt.sizeDelta = new Vector2(Mathf.Max(0f, w * ratio - 2f), barHeight - 2f);
            b.fill.color = buffed ? buffedFillColor : fillColor;

            // 【A2b】描边换金：2px 金边 + 更亮的边距，和杂兵的 1px 白 α0.10 一眼分得开
            if (b.rim != null)
            {
                b.rim.effectColor = boss ? new Color(0.91f, 0.76f, 0.42f, 0.95f)
                                         : new Color(1f, 1f, 1f, 0.10f);
                b.rim.effectDistance = boss ? new Vector2(2f, -2f) : new Vector2(1f, -1f);
            }
            if (boss && !bossLogged)
            {
                bossLogged = true;
                Debug.Log("[A2b] 首领血条金边生效 · 对象=" + e.name
                    + (bossTestIdx >= 0 ? "（GB_BOSSTEST 预览）" : ""));
            }

            used++;
        }

        if (previewBars)
            used = DrawPreview(used);

        for (int i = used; i < pool.Count; i++)
        {
            if (pool[i].go != null && pool[i].go.activeSelf)
                pool[i].go.SetActive(false);
        }
    }
}
