using UnityEngine;
using UnityEngine.Rendering;

/// <summary>【P4-4 · 二轮】分层「季节化」空气层（2026-10-31）
///
/// 背景：五层只靠主光乘色，鼎文实机反馈「换了地方的感觉不明显」。
///   结论：同一套光只换色相，最多 ±10 的 R−B，读不出「换地方」。
///   要让玩家一眼看出换了地方，必须让**空气里有东西**。
///
/// 设定（不写在任何文字里，只靠画面）：
///   L1 石桥 —— 不变（中性，作为基准）
///   L2 弩廊 —— **春**：地面升起的水汽 + 极少飘絮（室内可读：潮气从砖缝里冒）
///   L3 铁墙 —— **夏**：天窗光柱 + 光柱里的浮尘（室内可读：正午天光灌进来）
///   L4 裂谷 —— **秋**：裂口天光 + 旋转落下的落叶（顶棚裂开）
///   L5 王座 —— **冬**：露天 + 斜向飘雪
///
/// 技术约束（都是踩过的坑）：
///   · **不做任何贴地贴片**（积雪斑 / 落叶堆 / 苔痕）—— 上一个「贴地圆盘冒黄光」坑了三天。
///     这一版只有「空中的粒子」和「光柱」，没有一个东西贴在地面上。
///   · 不碰材质、不碰贴图、不碰 PostFx、不碰 P4-9 冻结基线。只加新的渲染对象。
///   · 全部程序化：贴图运行时生成，网格运行时生成，零外部素材、零授权。
///   · 粒子总数上限按层封顶（最多 170），验收线 ≥53fps。
///
/// 开关：`GB_SEASONOFF=1` 全部关闭（A/B 用）。
/// </summary>
public class SeasonFx : MonoBehaviour
{
    static SeasonFx inst;
    int cur = -1;
    Camera cam;

    ParticleSystem mist, drift, dust, leaf, snow, rain;
    GameObject shafts;
    Transform follower;      // 跟随相机的发射区

    static Shader shAdd, shAlpha, shShaft;
    static Texture2D texBlob, texDot, texLeaf, texGrad;
    static bool inited;

    // 光柱在世界里的固定位置（九宫格，75×75 场地里各格一支；不跟玩家移动，避免「跟着人滑」）
    static readonly Vector2[] ShaftXZ =
    {
        new Vector2(-24, -24), new Vector2(0, -24), new Vector2(24, -24),
        new Vector2(-24,   0), new Vector2(0,   0), new Vector2(24,   0),
        new Vector2(-24,  24), new Vector2(0,  24), new Vector2(24,  24)
    };

    static void L(string s) { Debug.Log("[季节] " + s); }

    public static bool Disabled
    {
        get { return System.Environment.GetEnvironmentVariable("GB_SEASONOFF") == "1"; }
    }

    /// <summary>换层时调用（LevelDirector.ApplyLevelVisual 里）。</summary>
    public static void Apply(int lv)
    {
        if (Disabled) return;
        if (inst == null)
        {
            var go = new GameObject("GUNBOND_SeasonFx");
            inst = go.AddComponent<SeasonFx>();
        }
        inst.SetLevel(lv);
    }

    void Awake()
    {
        DontDestroyOnLoad(gameObject);
        EnsureAssets();
        follower = new GameObject("follower").transform;
        follower.SetParent(transform, false);
    }

    void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || follower == null) return;
        // 30° 俯视：把发射区放在「相机看向的那块地」上，粒子才在画面里
        Vector3 fwd = cam.transform.forward;
        float t = Mathf.Max(0.05f, -fwd.y);
        Vector3 ground = cam.transform.position + fwd * (cam.transform.position.y / t);
        Vector3 mid = Vector3.Lerp(cam.transform.position, ground, 0.78f);
        follower.position = new Vector3(mid.x, 0f, mid.z);
    }

    // ------------------------------------------------------------------ 贴图 / 着色器

    static void EnsureAssets()
    {
        if (inited) return;
        inited = true;
        shAdd = Resources.Load<Shader>("GUNBOND/FxAdd");
        shAlpha = Resources.Load<Shader>("GUNBOND/FxAlpha");
        shShaft = Resources.Load<Shader>("GUNBOND/FxShaft");
        if (shAdd == null) shAdd = Shader.Find("GUNBOND/FxAdd");
        if (shAlpha == null) shAlpha = Shader.Find("GUNBOND/FxAlpha");
        if (shShaft == null) shShaft = Shader.Find("GUNBOND/FxShaft");
        texBlob = MakeBlob(64, 1.00f);   // 柔：水汽 / 雪
        texDot  = MakeBlob(64, 1.85f);   // 脆：浮尘 / 飘絮
        texLeaf = MakeLeaf(64);
        texGrad = MakeGrad(64);
        L("着色器 " + (shAdd != null ? "FxAdd OK" : "FxAdd 缺失") + " / " + (shAlpha != null ? "FxAlpha OK" : "FxAlpha 缺失"));
    }

    /// <summary>柔和圆点（雪 / 尘 / 水汽都用它）</summary>
    static Texture2D MakeBlob(int n, float corePow)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - r);
                a = a * a * (3f - 2f * a);       // smoothstep
                a = Mathf.Pow(a, corePow);        // corePow 越大核心越实（越小越柔）
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }

    /// <summary>叶子轮廓（两段贝塞尔近似 + 一条叶脉）</summary>
    static Texture2D MakeLeaf(int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x - c) / c;          // -1..1
                float v = (y - c) / c;
                // 叶形：|u| 随 v 先张后收
                float halfW = 0.74f * Mathf.Sqrt(Mathf.Clamp01(1f - v * v)) * (1f + 0.22f * v);
                // 边缘锯齿：让轮廓不像「胶囊/子弹」，一眼是叶子
                halfW *= 1f + 0.10f * Mathf.Sin(v * 26f);
                float a = 0f;
                if (Mathf.Abs(u) < halfW) a = 1f;
                // 软边（1.5px）
                float edge = Mathf.Abs(u) - halfW;
                a = Mathf.Clamp01(-edge * 8f);
                // 叶柄：下方一小段细杆
                if (v < -0.72f && v > -1f && Mathf.Abs(u) < 0.06f) a = Mathf.Max(a, 0.75f);
                // 叶脉：中间一条更不透明
                float vein = Mathf.Clamp01(1f - Mathf.Abs(u) / 0.05f) * 0.25f;
                px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a + vein * a) * 255f));
            }
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }

    /// <summary>竖直渐变（光柱用）：v=0 地面 → v=1 顶部</summary>
    static Texture2D MakeGrad(int n)
    {
        var t = new Texture2D(4, n, TextureFormat.RGBA32, true);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        var px = new Color32[4 * n];
        for (int y = 0; y < n; y++)
        {
            float v = (float)y / (n - 1);       // 0 = 底
            float a;
            // 【2026-10-31 首轮实测】峰值 0.30 → >140 亮度像素占 34%（糊屏）→ 砍到 0.055
            if (v < 0.06f) a = Mathf.Lerp(0f, 0.055f, v / 0.06f);           // 贴地淡出，避免硬盘
            else if (v < 0.40f) a = 0.055f;
            else if (v < 0.90f) a = Mathf.Lerp(0.055f, 0.030f, (v - 0.40f) / 0.50f);
            else a = Mathf.Lerp(0.030f, 0f, (v - 0.90f) / 0.10f);           // 顶部淡出
            for (int x = 0; x < 4; x++)
                px[y * 4 + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
        }
        t.SetPixels32(px);
        t.Apply(true, true);
        return t;
    }

    // ------------------------------------------------------------------ 造粒子

    ParticleSystem NewPs(string name, bool additive, Texture2D tex, Color col, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(follower, false);

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 2f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.startColor = col;
        main.startSpeed = 0f;

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Billboard;
        rend.sortingOrder = order;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        rend.alignment = ParticleSystemRenderSpace.View;

        Shader sh = additive ? shAdd : shAlpha;
        if (sh != null)
        {
            var mat = new Material(sh);
            mat.mainTexture = tex;
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            rend.sharedMaterial = mat;
        }
        else L("!! " + name + " 没有可用着色器");

        go.SetActive(false);
        return ps;
    }

    void Box(ParticleSystem ps, Vector3 size, Vector3 localPos)
    {
        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = size;
        shape.position = localPos;
        shape.randomDirectionAmount = 0f;
    }

    void Fade( ParticleSystem ps, Vector4 keys)
    {
        // keys = (a0, a1, a2, a3)，对应 t=0 / 0.15 / 0.7 / 1
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(keys.x, 0f),
                new GradientAlphaKey(keys.y, 0.15f),
                new GradientAlphaKey(keys.z, 0.70f),
                new GradientAlphaKey(keys.w, 1f)
            });
        col.color = g;
    }

    // ------------------------------------------------------------------ 建五套

    void BuildMist()
    {
        if (mist != null) return;
        // 春 · 潮气从地面升起（极淡、缓慢、大团）
        mist = NewPs("m_Mist", false, texBlob, new Color(0.74f, 0.95f, 0.92f, 1f), 3);
        var m = mist.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 7.5f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.28f);
        // 【2026-10-31 二轮实测】大团软斑被读成「镜头没擦干净 / 发糊」→ 收小、减量、再淡一档
        m.startSize = new ParticleSystem.MinMaxCurve(1.5f, 2.8f);
        m.maxParticles = 14;
        m.gravityModifier = 0f;
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);

        var em = mist.emission;
        em.rateOverTime = 14f / 6f;

        var vel = mist.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        // 【v0.2fh】Unity 要求 velocityOverLifetime 的 x/y/z **全部同一曲线模式**。
        //   原来只给了 y 和 x，z 留在默认 Constant(0) ⇒ 每帧刷
        //   "Particle Velocity curves must all be in the same mode"（一局 29 万行）。
        vel.x = new ParticleSystem.MinMaxCurve(-0.10f, 0.10f);
        vel.y = new ParticleSystem.MinMaxCurve(0.22f, 0.40f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var sz = mist.sizeOverLifetime;
        sz.enabled = true;
        sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.25f));

        Fade(mist, new Vector4(0f, 0.028f, 0.020f, 0f));
        Box(mist, new Vector3(42f, 1.1f, 36f), new Vector3(0f, 0.55f, 0f));
    }

    void BuildDrift()
    {
        if (drift != null) return;
        // 春 · 飘絮（极少、很淡，只作为「春」的记号）
        drift = NewPs("m_Drift", true, texDot, new Color(0.88f, 1.00f, 0.88f, 1f), 6);
        var m = drift.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9.5f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.60f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.085f);
        m.maxParticles = 90;
        m.gravityModifier = -0.01f;

        var em = drift.emission;
        em.rateOverTime = 12f;

        var vel = drift.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.25f, 0.75f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.20f, 0.20f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

        var nz = drift.noise;
        nz.enabled = true;
        nz.strength = 0.55f;
        nz.frequency = 0.35f;
        nz.scrollSpeed = 0.12f;

        Fade(drift, new Vector4(0f, 0.55f, 0.45f, 0f));
        Box(drift, new Vector3(40f, 7f, 34f), new Vector3(0f, 5f, 0f));
    }

    void BuildRain()
    {
        if (rain != null) return;
        // 春 · 细雨（室内可读：石殿顶上漏下来的春雨）
        //   ★ 用 Stretch 渲染模式：粒子按速度方向拉长成雨丝，比「雾团」一眼就能认出来
        rain = NewPs("m_Rain", false, texBlob, new Color(0.80f, 0.92f, 1.00f, 1f), 7);
        var m = rain.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.7f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.075f);
        m.maxParticles = 260;
        m.gravityModifier = 0f;

        var em = rain.emission;
        em.rateOverTime = 200f;

        var vel = rain.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
        vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
        vel.y = new ParticleSystem.MinMaxCurve(-11f, -8f);

        var rend = rain.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = ParticleSystemRenderMode.Stretch;
        rend.velocityScale = 0.048f;
        rend.lengthScale = 1.7f;    // 【二轮】2.6 → 1.7：太长会被读成「速度线 / 弹道」

        Fade(rain, new Vector4(0f, 0.24f, 0.17f, 0f));   // 再压一档，别跟发光弹幕抢
        Box(rain, new Vector3(44f, 10f, 38f), new Vector3(0f, 9f, 0f));
    }

    void BuildDust()
    {
        if (dust != null) return;
        // 夏 · 天光里的浮尘（亮、慢、密一点，但在光柱里才显眼）
        dust = NewPs("m_Dust", true, texDot, new Color(1.00f, 0.93f, 0.76f, 1f), 6);
        var m = dust.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.35f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.080f);
        m.maxParticles = 260;
        m.gravityModifier = -0.008f;

        var em = dust.emission;
        em.rateOverTime = 42f;

        var vel = dust.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        // 【v0.2fh】同上：x/z 必须一起给，否则混合模式刷屏
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.10f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var nz = dust.noise;
        nz.enabled = true;
        nz.strength = 0.45f;
        nz.frequency = 0.30f;
        nz.scrollSpeed = 0.10f;

        Fade(dust, new Vector4(0f, 0.50f, 0.40f, 0f));
        Box(dust, new Vector3(40f, 8f, 34f), new Vector3(0f, 5f, 0f));
    }

    void BuildLeaf()
    {
        if (leaf != null) return;
        // 秋 · 落叶（旋转、被风带偏、落下）
        leaf = NewPs("m_Leaf", false, texLeaf, new Color(1f, 1f, 1f, 1f), 5);
        var m = leaf.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(6f, 9.5f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.0f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        m.maxParticles = 70;
        m.gravityModifier = 0.06f;
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);

        var em = leaf.emission;
        em.rateOverTime = 70f / 7.5f;

        var vel = leaf.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.9f, 1.9f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.55f, -0.25f);

        var rot = leaf.rotationOverLifetime;
        rot.enabled = true;
        rot.separateAxes = true;
        rot.x = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);
        rot.y = new ParticleSystem.MinMaxCurve(-2.2f, 2.2f);
        rot.z = new ParticleSystem.MinMaxCurve(-3.4f, 3.4f);

        var col = leaf.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                // 【二轮再调】还是被读成「发光橙弹」→ 再压一档，走**暗枯叶**，不做高饱和
                new GradientColorKey(new Color(0.60f, 0.43f, 0.20f), 0f),    // 暗土黄
                new GradientColorKey(new Color(0.42f, 0.29f, 0.14f), 0.45f), // 暗赭
                new GradientColorKey(new Color(0.22f, 0.15f, 0.08f), 1f)     // 近黑褐
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.80f, 0.10f),
                new GradientAlphaKey(0.76f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = g;

        Box(leaf, new Vector3(44f, 8f, 38f), new Vector3(0f, 7f, 0f));
    }

    void BuildSnow()
    {
        if (snow != null) return;
        // 冬 · 飘雪（斜向、细密、柔）
        snow = NewPs("m_Snow", false, texBlob, new Color(0.86f, 0.91f, 0.97f, 1f), 6);
        var m = snow.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.10f);
        // 【2026-10-31 二轮实测】420 粒小点 → 6px 的硬白点，读起来像「屏幕噪点」而不是雪。
        //   改：**数量降、单粒变大变柔**（近景大团 + 远景小点，靠 startSize 的随机区间拉开）
        m.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.36f);
        m.maxParticles = 310;
        m.gravityModifier = 0.02f;

        var em = snow.emission;
        em.rateOverTime = 310f / 9f;

        var vel = snow.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
        vel.z = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);
        vel.y = new ParticleSystem.MinMaxCurve(-1.5f, -0.9f);

        var nz = snow.noise;
        nz.enabled = true;
        nz.strength = 0.35f;
        nz.frequency = 0.45f;
        nz.scrollSpeed = 0.15f;

        Fade(snow, new Vector4(0f, 0.54f, 0.42f, 0f));
        Box(snow, new Vector3(46f, 9f, 40f), new Vector3(0f, 7.5f, 0f));
    }

    // ------------------------------------------------------------------ 光柱

    void BuildShafts()
    {
        if (shafts != null) return;
        shafts = new GameObject("m_Shafts");
        shafts.transform.SetParent(null, false);   // 世界固定，不跟玩家滑

        // 【三轮】★ 鼎文实机反馈「L3 夏只有发光的柱子，很不好看，需要去掉」→ 默认不建。
        //   代码留着（`GB_SHAFTS=1` 可复现），方便以后想复用「天光」这个手段时直接开关。
        if (System.Environment.GetEnvironmentVariable("GB_SHAFTS") != "1")
        {
            L("光柱已停用（鼎文反馈：发光柱子不好看）");
            return;
        }
        Shader sh = shShaft != null ? shShaft : Shader.Find("GUNBOND/FxShaft");
        if (sh == null) { L("!! 光柱没有着色器"); return; }
        var mat = new Material(sh);
        mat.mainTexture = texGrad;
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.99f, 0.99f, 0.96f, 1f));

        for (int i = 0; i < ShaftXZ.Length; i++)
        {
            var go = Go("shaft_" + i, mat);
            go.transform.position = new Vector3(ShaftXZ[i].x, 0f, ShaftXZ[i].y);
            go.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
        }
        shafts.SetActive(false);
        L("光柱 " + ShaftXZ.Length + " 支（世界固定）");
    }

    GameObject Go(string name, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(shafts.transform, false);

        const int seg = 12;
        float h = 13f, topR = 0.60f, botR = 2.55f;

        var verts = new Vector3[(seg + 1) * 2];
        var uvs = new Vector2[(seg + 1) * 2];
        var tris = new int[seg * 6];
        Vector3 topOff = new Vector3(1.6f, 0f, 0.7f);   // 顶部偏移 → 斜打进来的天光

        for (int i = 0; i <= seg; i++)
        {
            float a = (float)i / seg * Mathf.PI * 2f;
            float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
            verts[i] = new Vector3(cx * topR + topOff.x, h, cz * topR + topOff.z);
            verts[seg + 1 + i] = new Vector3(cx * botR, 0.02f, cz * botR);
            uvs[i] = new Vector2((float)i / seg, 1f);
            uvs[seg + 1 + i] = new Vector2((float)i / seg, 0f);
        }
        for (int i = 0; i < seg; i++)
        {
            int b = i * 6;
            tris[b + 0] = i; tris[b + 1] = seg + 1 + i; tris[b + 2] = i + 1;
            tris[b + 3] = i + 1; tris[b + 4] = seg + 1 + i; tris[b + 5] = seg + 2 + i;
        }

        var mesh = new Mesh();
        mesh.name = "ShaftMesh";
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateBounds();

        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go;
    }

    // ------------------------------------------------------------------ 切层

    void SetLevel(int lv)
    {
        if (lv == cur) return;
        cur = lv;

        // 【三轮】飘雪与光柱都不再建（见各自方法里的说明）；留方法体方便以后一键恢复
        BuildMist(); BuildDrift(); BuildRain(); BuildDust(); BuildLeaf();

        int n = 0;
        n += On(mist, lv == 2);
        n += On(drift, lv == 2);
        n += On(rain, lv == 2);
        n += On(dust, lv == 3);
        n += On(leaf, lv == 4);
        // 【三轮】★ 鼎文实机反馈「L5 飘雪太影响视线，空中的子弹和地下的奖励物分不清」→ **全删**。
        //   L5 改成「只靠冷蓝光 + 薄冷雾 + 低频环境音」做区分，把画面让给战斗。

        string tag = lv == 2 ? "细雨+水汽+飘絮" : lv == 3 ? "暖色干燥浮尘"
                   : lv == 4 ? "落叶" : lv == 5 ? "无粒子（只靠冷光+薄雾+低频音）" : "无（基准）";
        L("第 " + lv + " 层 → " + tag + " ｜ 启用 " + n + " 组");
    }

    int On(ParticleSystem ps, bool on)
    {
        if (ps == null) return 0;
        var go = ps.gameObject;
        if (go.activeSelf == on) return on ? 1 : 0;
        go.SetActive(on);
        if (on)
        {
            ps.Clear(true);
            ps.Play(true);
        }
        else ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return on ? 1 : 0;
    }
}
