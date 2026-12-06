using UnityEngine;
using UnityEngine.UI;

/// <summary>【v0.2e P0-a】准星。
///
/// 【为什么必须有】原工程里 `CrosshairUI.prefab` 存在，但在 Gunbond_Main.unity 里
///   **引用 0 次** —— 也就是说打枪时屏幕上没有任何瞄准标记；而 `GameCursor` 又把系统
///   光标藏了。玩家唯一能参照的是「角色身体朝哪」。
///   试玩 6 人里 3 人用文字点名了这个问题（「人物转向转不过来」「经常瞄不准」）。
///
/// 【做什么】运行时建一个 Overlay 画布，画一个十字准星，每帧贴到鼠标位置。
///   不接 GraphicRaycaster、所有 Image 的 raycastTarget=false —— 绝不挡 UI 点击。
///   开火时轻微放大（读 WeaponRuntime.ShotsFired），给一点「打出去了」的反馈。
///
/// 【不碰什么】不改任何数值、不改射击逻辑、不改光标状态。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(500)]
public class CrosshairUI : MonoBehaviour
{
    public static CrosshairUI instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { Ensure(); }

    public static void Ensure()
    {
        if (instance != null) return;
        var go = new GameObject("CrosshairUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<CrosshairUI>();
    }

    // ---- 尺寸（屏幕像素，1:1 贴鼠标，不受 Canvas 缩放影响）----
    // 【R4 2026-10-22】降级：测认员说「不需要准星，只有狙击才用」。
    //   保留（命中真值就在这），但把它压成「背景信息」：更细、更短、更淡。
    // 【R11 2026-10-23】鼎文：「准星还是太大」→ 再降一档（十字外径 19px / 线宽 1px / 点 1.8px）
    // 【v0.2ge】中心点回退 1.4px（鼎文：改回之前准星的样子）；命中四角保留
    const float TickLen = 3.5f, TickThick = 0.8f, Gap = 3.5f, Dot = 1.4f, Outline = 0.6f;
    const float RingPx = 20f;   // 地面落点圈直径

    // 【v0.2gc】命中四角：只在「这一枪真的打到怪」时闪 0.16s。
    //   原来只有开火 pop（读 ShotsFired）—— 打空和打中长得一模一样，玩家没法确认
    //   「准星这个点 = 子弹落点」。现在点自己会回应命中。
    const float MarkLen = 4.2f, MarkThick = 1.2f, MarkGap = 7.5f, MarkSec = 0.16f;
    Image[] markTicks;

    RectTransform root;
    RectTransform ring;
    CanvasGroup group;
    Canvas canvas;
    int lastShots;
    float pop;

    // ---- 探针用只读口 ----
    public static bool IsBuilt { get { return instance != null && instance.root != null; } }
    public static bool IsVisible { get { return instance != null && instance.group != null && instance.group.alpha > 0.5f; } }
    public static Vector2 ReticlePos
    {
        get
        {
            if (instance == null || instance.root == null) return Vector2.zero;
            float w = instance.canvas != null ? instance.canvas.pixelRect.width : Screen.width;
            float h = instance.canvas != null ? instance.canvas.pixelRect.height : Screen.height;
            Vector2 c = new Vector2(w * 0.5f, h * 0.5f);
            return instance.root.anchoredPosition + c;
        }
    }
    public static int ChildCount { get { return instance == null || instance.root == null ? 0 : instance.root.childCount; } }
    /// <summary>【R11】地面落点圈是否在画（验收「白圈不该透到面板上」用）。</summary>
    public static bool RingVisible { get { return instance != null && instance.ring != null && instance.ring.gameObject.activeSelf; } }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Build()
    {
        var canvasGO = new GameObject("CrosshairCanvas", typeof(Canvas));
        canvasGO.transform.SetParent(transform, false);
        canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;              // 高于 HUD(20)，低于弹窗
        // 故意不加 CanvasScaler / GraphicRaycaster：像素坐标、不拦截点击

        var rgo = new GameObject("Reticle", typeof(RectTransform));
        rgo.transform.SetParent(canvasGO.transform, false);
        root = rgo.GetComponent<RectTransform>();
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(64f, 64f);
        group = rgo.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        // 四根短线 + 中心点；每根先画一圈深色描边再叠白色，保证在任何背景上都看得见
        AddTick(new Vector2(0f, Gap + TickLen * 0.5f), new Vector2(TickThick, TickLen));    // 上
        AddTick(new Vector2(0f, -(Gap + TickLen * 0.5f)), new Vector2(TickThick, TickLen));  // 下
        AddTick(new Vector2(-(Gap + TickLen * 0.5f), 0f), new Vector2(TickLen, TickThick));  // 左
        AddTick(new Vector2(Gap + TickLen * 0.5f, 0f), new Vector2(TickLen, TickThick));     // 右
        AddTick(Vector2.zero, new Vector2(Dot, Dot));                                        // 中心点

        // 【v0.2gc】命中四角（斜 45°，初始全透明）
        markTicks = new Image[4];
        for (int i = 0; i < 4; i++)
        {
            Image mk = NewImage("hit" + i, new Color(1f, 0.95f, 0.55f, 0f));
            mk.rectTransform.sizeDelta = new Vector2(MarkThick, MarkLen);
            mk.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            float a = Mathf.Deg2Rad * (45f + 90f * i);
            mk.rectTransform.anchoredPosition = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * MarkGap;
            markTicks[i] = mk;
        }

        // 【R4】地面落点圈：俯视射击里「我在打哪」最自然的表达是地上的圈，不是屏幕上的十字
        var rgo2 = new GameObject("GroundRing", typeof(RectTransform), typeof(Image));
        rgo2.transform.SetParent(canvasGO.transform, false);
        ring = rgo2.GetComponent<RectTransform>();
        ring.anchorMin = ring.anchorMax = new Vector2(0.5f, 0.5f);
        ring.pivot = new Vector2(0.5f, 0.5f);
        ring.sizeDelta = new Vector2(RingPx, RingPx);
        var rimg = rgo2.GetComponent<Image>();
        rimg.sprite = MakeRingSprite(64, 5f);
        rimg.raycastTarget = false;
        rimg.color = new Color(1f, 1f, 1f, 0.25f);
        rgo2.SetActive(false);
    }

    /// <summary>程序化生成一个环图（避免额外资源 / IL2CPP 剥离）。</summary>
    static Sprite MakeRingSprite(int size, float thick)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        float c = size * 0.5f;
        float rad = c - thick * 0.6f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - rad) / thick);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
    }

    void AddTick(Vector2 pos, Vector2 size)
    {
        // 描边（放大 Outline 像素，近黑半透明）
        var back = NewImage("o", new Color(0f, 0f, 0f, 0.40f));   // 【R4】0.75 -> 0.45
        back.rectTransform.anchoredPosition = pos;
        back.rectTransform.sizeDelta = size + new Vector2(Outline * 2f, Outline * 2f);
        // 前景白
        var front = NewImage("f", new Color(1f, 1f, 1f, 0.55f));   // 【R4】0.95 -> 0.60，不再抢眼
        front.rectTransform.anchoredPosition = pos;
        front.rectTransform.sizeDelta = size;
    }

    Image NewImage(string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(root, false);
        var img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        return img;
    }

    /// <summary>正在玩 = Playing 且没有被面板挡住（与 GameCursor 同口径）。</summary>
    static bool IsActuallyPlaying()
    {
        if (GameManager.State != GameState.Playing) return false;
        if (PauseMenu.isOpen || BuffRuntime.uiOpen) return false;
        if (CoverUI.IsShowing || GunSelectUI.IsShowing) return false;
        if (ResultScreenUI.isOpen) return false;
        return true;
    }

    void Update()
    {
        UiSnapshot.Tick();   // 【R18】GUNBOND_UICAP=1 时的 UI 自检截图（正常游戏里是空操作）
        if (root == null) return;

        bool show = IsActuallyPlaying();
        if (group != null) group.alpha = show ? 1f : 0f;
        // 【R11 2026-10-23】白圈透屏：ring 是独立 GameObject，不在 group 里，
        //   这里原来直接 return，落点圈就冻结在「上一帧亮着」→
        //   选枪卡 / 关卡完成面板上都能看到一个白圈。必须在 return 之前显式关掉。
        if (!show)
        {
            if (ring != null) ring.gameObject.SetActive(false);
            return;
        }

        AimSolver.EnsureSolved();

        // 按画布中心算 anchoredPosition —— 直接写 .position 会被 UGUI 的锚点布局盖回去
        float w = canvas != null && canvas.pixelRect.width > 1f ? canvas.pixelRect.width : Screen.width;
        float h = canvas != null && canvas.pixelRect.height > 1f ? canvas.pixelRect.height : Screen.height;
        // 与 AimSolver 同一个屏幕点：探针覆盖时准星也一起走，才能量「准星 vs 世界」的差
        Vector2 mp = AimSolver.HasSolution ? AimSolver.ScreenPoint : (Vector2)Input.mousePosition;
        root.anchoredPosition = mp - new Vector2(w * 0.5f, h * 0.5f);

        // 开火反馈：打出去的那一帧弹一下
        int shots = WeaponRuntime.ShotsFired;
        if (shots != lastShots && shots > lastShots) pop = 1f;
        lastShots = shots;
        pop = Mathf.MoveTowards(pop, 0f, Time.unscaledDeltaTime * 6f);
        root.localScale = Vector3.one * (1f + 0.12f * pop);

        // 【v0.2gc】命中四角：LastHitAt 由 WeaponRuntime 在「真的打到怪」时写
        float hitAge = Time.unscaledTime - WeaponRuntime.LastHitAt;
        float mkA = (hitAge >= 0f && hitAge < MarkSec) ? (1f - hitAge / MarkSec) : 0f;
        if (markTicks != null)
            for (int i = 0; i < markTicks.Length; i++)
                if (markTicks[i] != null)
                {
                    Color mc = markTicks[i].color;
                    mc.a = 0.95f * mkA;
                    markTicks[i].color = mc;
                }

        // 【R4】地面落点圈：只有射线打到地面时才画（打到敌人就交给命中火花）
        if (ring != null)
        {
            Vector3 hp = AimSolver.HitPoint;
            // 【v0.2gc】命中点吸到可见地板顶面后 y≈0.19，阈值 0.2 太贴边 → 放到 0.35
            bool onGround = AimSolver.HasSolution && hp.y < 0.35f && Camera.main != null;
            ring.gameObject.SetActive(onGround);
            if (onGround)
            {
                Vector3 sp3 = Camera.main.WorldToScreenPoint(hp);
                Vector2 sp2 = new Vector2(sp3.x, sp3.y);
                ring.anchoredPosition = sp2 - new Vector2(w * 0.5f, h * 0.5f);
            }
        }
    }
}
