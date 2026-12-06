using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P2-A2-③ · 2026-10-02】受击伤害数字。
///
/// 目的（接着 A2-①② 的两条通道）：
///   * 让「伤害」类强化可感知 —— 敌人伤害变高时，玩家自己掉血更狠
///   * 让「首击减伤」可感知 —— 第一次打只掉一点点数字，一眼看出
///   * 让 A3b 的「冰冻易伤」可感知 —— 冻结中的敌人用青色数字区分
///   * 顺带白送打击感（这是最便宜的"打击感"来源）
///
/// 做法：一个 Screen-Space Overlay Canvas（sortingOrder = -4，压在血条 -5 之上、主 HUD 之下）
///   + Text 池。每次受击把世界坐标投影到屏幕，飘字上升 + 淡出。
/// 字体走工程自带的 CjkFont.Get()（随包分发的 Noto Sans SC，不依赖系统字体）。
/// </summary>
public class DamageNumberUI : MonoBehaviour
{
    public static DamageNumberUI instance;

    [Header("外观")]
    public float fontSize = 26f;
    public Color normalColor = new Color(1f, 0.92f, 0.55f, 1f);        // 普通：暖黄
    /// <summary>【C2】重击包（合并窗口攒起来的大数字）：橙红 + 字号跳一档。</summary>
    public Color heavyColor = new Color(1f, 0.60f, 0.26f, 1f);
    [Tooltip("【C2】重击包字号增量（普通 26 → 重击 32）")]
    public int heavyBonusPx = 6;
    public Color vulnerableColor = new Color(0.55f, 0.88f, 1f, 1f);    // 易伤（冰冻中）：青
    public Vector2 riseDistance = new Vector2(0f, 58f);
    public float lifetime = 0.75f;
    [Tooltip("同一时刻多个数字之间的横向随机抖动（像素），避免叠在一起")]
    public float spreadPx = 14f;

    [Header("行为")]
    public int maxNumbers = 96;
    public bool showNumbers = true;

    [Tooltip("全局默认的「合并窗口」（秒）：0 = 不合并。武器可逐把覆盖（WeaponDefinition.damageMergeWindow）")]
    public float mergeWindowDefault = 0f;

    Canvas canvas;
    Camera cam;
    Font font;

    class Num
    {
        public GameObject go;
        public RectTransform rt;
        public Text text;
        public float bornAt;
        public Vector2 startPos;
        public Vector2 rise;
    }

    readonly List<Num> pool = new List<Num>();

    /// <summary>
    /// 【P2-B 追加】高频命中的累加桶。
    /// 火焰喷射 20 次/秒 —— 不合并的话同屏会有十几个 "1" 糊成一团（实测会被误读成 "11"）。
    /// 以「敌人 Transform 的 InstanceID」为键，到达窗口后结算成一个大数字。
    /// </summary>
    class Acc
    {
        public Transform key;
        public int total;
        public float startAt;
        public float window;
        public Vector3 pos;
        public bool vulnerable;
        public bool active;
    }

    readonly Dictionary<int, Acc> accs = new Dictionary<int, Acc>();
    readonly List<int> accDone = new List<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        instance = null;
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
        var go = new GameObject("DamageNumberUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<DamageNumberUI>();
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        font = CjkFont.Get();
        BuildCanvas();
    }

    void BuildCanvas()
    {
        var cgo = new GameObject("DamageCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        cgo.transform.SetParent(transform, false);

        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -4;    // 血条是 -5，主 HUD 默认 0

        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
    }

    Num Create()
    {
        var n = new Num();
        n.go = new GameObject("Dmg" + pool.Count, typeof(RectTransform), typeof(Text), typeof(Outline));
        n.go.transform.SetParent(canvas.transform, false);

        n.rt = n.go.GetComponent<RectTransform>();
        n.rt.anchorMin = Vector2.zero;
        n.rt.anchorMax = Vector2.zero;
        n.rt.pivot = new Vector2(0.5f, 0.5f);
        n.rt.sizeDelta = new Vector2(160f, 44f);

        n.text = n.go.GetComponent<Text>();
        n.text.font = font;
        n.text.fontSize = Mathf.RoundToInt(fontSize);
        n.text.fontStyle = FontStyle.Bold;
        n.text.alignment = TextAnchor.MiddleCenter;
        n.text.horizontalOverflow = HorizontalWrapMode.Overflow;
        n.text.verticalOverflow = VerticalWrapMode.Overflow;
        n.text.raycastTarget = false;

        var outline = n.go.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(1.6f, -1.6f);

        // 【C2】第二层：向下 3px 软投影（Outline 只管四周硬描边，缺一层落地阴影，白字压在亮地上会飘）
        var shadow = n.go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shadow.effectDistance = new Vector2(0f, -3f);

        n.go.SetActive(false);
        pool.Add(n);
        return n;
    }

    Num GetFree()
    {
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].go != null && !pool[i].go.activeSelf)
                return pool[i];
        }
        if (pool.Count < maxNumbers)
            return Create();

        // 池满了：抢最老的那个
        int oldest = 0;
        float best = float.MaxValue;
        for (int i = 0; i < pool.Count; i++)
        {
            if (pool[i].bornAt < best)
            {
                best = pool[i].bornAt;
                oldest = i;
            }
        }
        return pool[oldest];
    }

    /// <summary>在世界坐标 worldPos 处弹一个伤害数字。vulnerable = 是否吃到「冰冻易伤」。</summary>
    public void Show(Vector3 worldPos, int amount, bool vulnerable)
    {
        Show(worldPos, amount, vulnerable, null, 0f);
    }

    /// <summary>
    /// 【P2-B 追加】带合并的版本。
    /// mergeWindow &gt; 0 且 mergeKey != null 时，把窗口内的多次命中累加成一个数字。
    /// mergeKey == null 或 mergeWindow &lt;= 0 时行为与上面**完全一致**（其他武器不受影响）。
    /// </summary>
    public void Show(Vector3 worldPos, int amount, bool vulnerable, Transform mergeKey, float mergeWindow)
    {
        if (!showNumbers || canvas == null)
            return;

        float window = mergeWindow > 0f ? mergeWindow : mergeWindowDefault;

        if (mergeKey == null || window <= 0f)
        {
            Emit(worldPos, amount, vulnerable);
            return;
        }

        int id = mergeKey.GetInstanceID();
        Acc a;
        if (!accs.TryGetValue(id, out a))
        {
            a = new Acc();
            accs[id] = a;
        }

        if (!a.active)
        {
            a.active = true;
            a.key = mergeKey;
            a.startAt = Time.unscaledTime;
            a.window = window;
            a.total = 0;
            a.vulnerable = false;
        }

        a.total += amount;
        a.vulnerable |= vulnerable;   // 窗口内只要吃过一次易伤 => 整包用青色
        a.pos = worldPos;
    }

    /// <summary>真正弹出一个数字（「直达」与「合并结算」都走这里）。</summary>
    void Emit(Vector3 worldPos, int amount, bool vulnerable) { Emit(worldPos, amount, vulnerable, false); }

    /// <summary>【C2】heavy = 合并窗口结算出来的重击包。</summary>
    void Emit(Vector3 worldPos, int amount, bool vulnerable, bool heavy)
    {
        if (canvas == null)
            return;
        if (cam == null)
            cam = Camera.main;
        if (cam == null)
            return;

        Vector3 sp = cam.WorldToScreenPoint(worldPos);
        if (sp.z <= 0f)      // 在相机身后
            return;

        EmitScreen(new Vector2(sp.x, sp.y), amount, vulnerable, heavy);
    }

    /// <summary>【C2 · 自证用】直接按屏幕坐标弹一个数字（探针三连发验证配色/字号/上浮）。</summary>
    public void DebugShowScreen(Vector2 screenPos, int amount, bool vulnerable, bool heavy)
    {
        EmitScreen(screenPos, amount, vulnerable, heavy);
    }

    void EmitScreen(Vector2 sp, int amount, bool vulnerable, bool heavy)
    {
        if (canvas == null) return;

        // 【P4-2 · B3 修】屏外的伤害数字不弹：命中点在屏幕外时它只会挂在边缘外，
        //   实机看不见，自查面板却一直记成「UI 出界」。
        if (sp.x < 0f || sp.x > Screen.width || sp.y < 0f || sp.y > Screen.height)
            return;

        Num n = GetFree();
        if (!n.go.activeSelf)
            n.go.SetActive(true);

        n.text.text = amount.ToString();
        Color c = heavy ? heavyColor : (vulnerable ? vulnerableColor : normalColor);
        c.a = 1f;
        n.text.color = c;
        n.text.fontSize = Mathf.RoundToInt(fontSize) + (heavy ? heavyBonusPx : 0);   // 【C2】重击跳一档

        if (System.Environment.GetEnvironmentVariable("GB_DMGLOG") == "1")
            Debug.Log("[C2] amount=" + amount + " size=" + n.text.fontSize
                + " color=" + c.ToString("F2") + " heavy=" + heavy
                + " rise=" + (heavy ? (riseDistance.y * 1.3f) : riseDistance.y).ToString("F0")
                + " scalePop=0.82→1.0");

        Vector2 cand = new Vector2(sp.x + Random.Range(-spreadPx, spreadPx), sp.y);
        n.startPos = ResolveOverlap(cand, n);   // 【P2.5-78】避让：别和屏幕上已有的数字叠在一起

        // 【P4-2 · B3 修】贴边钉回屏内：数字是按命中点摆的，屏幕边缘那几下会有一半挂在屏外，
        //   自查面板一直记成「UI 出界」。留半宽半高（160x44 要乘 Canvas 缩放），整块才真在屏内。
        //   上升 58px 也要算进去：从屏幕顶边弹出的数字是「边升边出界」，只钳起点没用。
        n.rise = heavy ? riseDistance * 1.3f : riseDistance;   // 【C2】重击飞得更高
        float hw = 80f * (canvas != null ? canvas.scaleFactor : 1f) + Mathf.Abs(n.rise.x);
        float hh = 22f * (canvas != null ? canvas.scaleFactor : 1f);
        n.startPos.x = Mathf.Clamp(n.startPos.x, hw, Mathf.Max(hw, Screen.width - hw));
        n.startPos.y = Mathf.Clamp(n.startPos.y, hh,
            Mathf.Max(hh, Screen.height - hh - Mathf.Max(0f, n.rise.y)));

        n.rt.position = new Vector3(n.startPos.x, n.startPos.y, 0f);
        n.bornAt = Time.unscaledTime;
    }

    /// <summary>【P2.5-78】避让。同一时刻多次命中落在同一处，数字会糊成一团。
    ///   以「已有数字的当前位置」为准，左右交替把候选点推开，直到跟谁都不重叠。</summary>
    Vector2 ResolveOverlap(Vector2 p, Num self)
    {
        const float MinDX = 36f;
        const float MinDY = 22f;
        for (int k = 0; k < 14; k++)
        {
            float off = k == 0 ? 0f : ((k + 1) / 2) * MinDX * (k % 2 == 1 ? 1f : -1f);
            Vector2 q = new Vector2(p.x + off, p.y);
            if (!Clashes(q, self, MinDX, MinDY))
                return q;
        }
        return p;
    }

    bool Clashes(Vector2 q, Num self, float dx, float dy)
    {
        for (int i = 0; i < pool.Count; i++)
        {
            Num o = pool[i];
            if (o == self || o.go == null || !o.go.activeSelf)
                continue;
            Vector2 r = o.rt.position;
            if (Mathf.Abs(r.x - q.x) < dx && Mathf.Abs(r.y - q.y) < dy)
                return true;
        }
        return false;
    }

    void LateUpdate()
    {
        if (canvas == null)
            return;

        float now = Time.unscaledTime;
        float life = Mathf.Max(0.05f, lifetime);

        if (accs.Count > 0)
            FlushAccs(now);

        for (int i = 0; i < pool.Count; i++)
        {
            Num n = pool[i];
            if (n.go == null || !n.go.activeSelf)
                continue;

            float t = (now - n.bornAt) / life;
            if (t >= 1f)
            {
                n.go.SetActive(false);
                continue;
            }

            // 【C2】二次 → 三次缓出：末段更慢，数字停得住，不再"嗖一下没了"
            float e = 1f - Mathf.Pow(1f - t, 3f);
            n.rt.position = new Vector3(n.startPos.x + n.rise.x * e, n.startPos.y + n.rise.y * e, 0f);

            // 【C2】入场 0.12s 从 0.82 弹到 1.0（打中的那一瞬有"顶出来"的重量）
            float pop = Mathf.Clamp01(t / 0.12f);
            float sc = 0.82f + 0.18f * (1f - Mathf.Pow(1f - pop, 3f));
            n.rt.localScale = new Vector3(sc, sc, 1f);

            Color c = n.text.color;
            c.a = 1f - t;
            n.text.color = c;
        }
    }

    /// <summary>把到期的累加桶结算成一个大数字。</summary>
    void FlushAccs(float now)
    {
        accDone.Clear();
        foreach (KeyValuePair<int, Acc> kv in accs)
        {
            Acc a = kv.Value;
            if (a == null || a.key == null || !a.active)
            {
                accDone.Add(kv.Key);
                continue;
            }
            if (now - a.startAt >= a.window)
            {
                Emit(a.pos, a.total, a.vulnerable, true);   // 【C2】攒出来的包 = 重击
                accDone.Add(kv.Key);
            }
        }
        for (int i = 0; i < accDone.Count; i++)
            accs.Remove(accDone[i]);
    }
}
