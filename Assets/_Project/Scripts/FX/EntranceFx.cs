using UnityEngine;

/// <summary>
/// 【P2.5-43】登场特效工具箱。
///
/// 全部运行时程序化生成（软圆贴图 + 材质 + 圆盘网格），零外部素材依赖。
/// 为什么不用 KayKit 的 Spawn 动画：那个 clip 只有 Medium 骨架有，Large 骨架（大怪）没有，
/// 用 clip 会导致三种敌人不一致 —— 所以登场表演一律走"位移 + 程序化特效"。
///
/// ★ 关键教训：`Particles/Standard Unlit` 默认是 Opaque ⇒ 粒子会渲染成不透明方块。
///   所有软粒子材质必须显式切成 Alpha 混合（见 AlphaBlend()）。
/// </summary>
public static class EntranceFx
{
    // ==================== 软圆贴图 ====================

    static Texture2D _soft;

    public static Texture2D SoftTex()
    {
        if (_soft != null) return _soft;
        int S = 64;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
        t.name = "T_SoftCircle";
        var px = new Color32[S * S];
        float r = S * 0.5f;
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float dx = x + 0.5f - r;
                float dy = y + 0.5f - r;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / r;
                float a = Mathf.Clamp01(1f - d);
                a = a * a * a;                      // 三次方 → 中心实、边缘极柔
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        t.SetPixels32(px);
        t.Apply();
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        _soft = t;
        return _soft;
    }

    // ==================== 材质 ====================

    static Shader ParticleShader()
    {
        var s = Shader.Find("Particles/Standard Unlit");
        if (s == null) s = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (s == null) s = Shader.Find("Sprites/Default");
        return s;
    }

    static Shader SolidShader()
    {
        var s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Legacy Shaders/Diffuse");
        return s;
    }

    /// <summary>把材质链式切成 Alpha 混合（不做这步 → 渲染成不透明方块）。</summary>
    static void AlphaBlend(Material m)
    {
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
    }

    /// <summary>软边粒子材质（Alpha 混合）。逐粒子颜色由 ParticleSystem.startColor 给。</summary>
    public static Material NewSoftMat(Color tint)
    {
        var m = new Material(ParticleShader());
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", SoftTex());
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", SoftTex());
        if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", tint);
        AlphaBlend(m);
        return m;
    }

    /// <summary>半透明实体（Standard Fade）——用于会淡出的圆盘。</summary>
    public static Material NewFadeMat(Color c)
    {
        var m = new Material(SolidShader());
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.05f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 2f);
        AlphaBlend(m);
        return m;
    }

    /// <summary>不透明材质（Standard）。</summary>
    public static Material NewOpaqueMat(Color c, float smooth)
    {
        var m = new Material(SolidShader());
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }

    // ==================== 圆盘（无 Collider） ====================

    static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o);
        else Object.DestroyImmediate(o);
    }

    static GameObject Disc(Transform parent, Vector3 local, float rx, float rz, float thick, float rotY, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Disc";
        Kill(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
        go.transform.localScale = new Vector3(rx * 2f, thick * 0.5f, rz * 2f);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    // ==================== 常驻：地洞（破土出场点） ====================

    /// <summary>在西出怪点造一个"塌陷地洞"——三层错位暗盘 + 一圈洞缘碎石 + 外圈浮土。纯装饰，无碰撞。</summary>
    public static GameObject BuildDen(Vector3 pos, float floorY)
    {
        var root = new GameObject("EntranceFx_Den");
        root.transform.position = new Vector3(pos.x, floorY + 0.02f, pos.z);

        var pit = NewOpaqueMat(new Color(0.075f, 0.060f, 0.048f), 0.04f);
        var core = NewOpaqueMat(new Color(0.020f, 0.016f, 0.013f), 0.03f);
        var chip = NewOpaqueMat(new Color(0.175f, 0.150f, 0.125f), 0.07f);
        var dirt = NewOpaqueMat(new Color(0.115f, 0.095f, 0.075f), 0.05f);

        // 三层错位 → 非圆形洞口
        Disc(root.transform, new Vector3(0f, 0.000f, 0f), 1.42f, 1.30f, 0.030f, 0f, pit);
        Disc(root.transform, new Vector3(0.12f, 0.006f, -0.10f), 1.16f, 1.24f, 0.030f, 23f, pit);
        Disc(root.transform, new Vector3(-0.10f, 0.012f, 0.09f), 1.02f, 0.94f, 0.030f, -17f, pit);
        // 内芯（最黑）→ 深不见底
        Disc(root.transform, new Vector3(0f, 0.018f, 0f), 0.62f, 0.58f, 0.030f, 8f, core);

        var rng = new System.Random(20261010);

        // 洞缘碎石
        for (int i = 0; i < 11; i++)
        {
            float a = (360f / 11f) * i + (float)rng.NextDouble() * 22f;
            float rad = 1.15f + (float)rng.NextDouble() * 0.62f;
            float sc = 0.20f + (float)rng.NextDouble() * 0.26f;
            var p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * rad,
                                0.020f + (float)rng.NextDouble() * 0.030f,
                                Mathf.Sin(a * Mathf.Deg2Rad) * rad);
            Disc(root.transform, p, sc, sc * (0.70f + (float)rng.NextDouble() * 0.50f), sc * 0.80f, a, chip);
        }

        // 外圈被刨出来的浮土（很扁）
        for (int i = 0; i < 14; i++)
        {
            float a = (360f / 14f) * i + (float)rng.NextDouble() * 30f;
            float rad = 1.85f + (float)rng.NextDouble() * 0.85f;
            float sc = 0.16f + (float)rng.NextDouble() * 0.22f;
            var p = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad) * rad, 0.012f, Mathf.Sin(a * Mathf.Deg2Rad) * rad);
            Disc(root.transform, p, sc, sc * (0.60f + (float)rng.NextDouble() * 0.60f), 0.012f, a, dirt);
        }

        return root;
    }

    // ==================== 常驻：雾眼（雾现出场点） ====================

    /// <summary>在北出怪点造一团"贴着地面不散的雾"——循环粒子，粒子几乎不动、慢慢涨缩。</summary>
    public static GameObject BuildFogEye(Vector3 pos, float floorY)
    {
        var root = new GameObject("EntranceFx_FogEye");
        root.transform.position = new Vector3(pos.x, floorY + 0.10f, pos.z);

        var ps = root.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 6f;
        main.prewarm = true;                       // 开局就有一层雾，不是"从空到有"
        main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 8.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.16f);   // 几乎不飞
        main.startSize = new ParticleSystem.MinMaxCurve(1.60f, 3.00f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.62f, 0.78f, 0.80f, 0.22f),
            new Color(0.50f, 0.66f, 0.72f, 0.38f));
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 4.0f;

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = 1.30f;
        sh.radiusThickness = 0.35f;
        sh.rotation = new Vector3(90f, 0f, 0f);    // 平铺到地面

        var cl = ps.colorOverLifetime;
        cl.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.35f), new GradientAlphaKey(1f, 0.60f), new GradientAlphaKey(0f, 1f) });
        cl.color = new ParticleSystem.MinMaxGradient(g);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.55f, 1f, 1.35f));

        var noi = ps.noise;
        noi.enabled = true;
        noi.strength = 0.18f;
        noi.frequency = 0.12f;
        noi.scrollSpeed = 0.06f;

        var r = root.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = NewSoftMat(new Color(0.80f, 0.90f, 0.92f, 1f));
        r.sortingOrder = 2;

        ps.Play();
        return root;
    }

    // ==================== 瞬时特效 ====================

    static ParticleSystem SpawnPS(string name, Vector3 pos, Color tint)
    {
        var go = new GameObject(name);
        go.transform.position = pos;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 300;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = NewSoftMat(tint);
        return ps;
    }

    /// <summary>贴地冲击环：粒子从圆环上向外扩散（俯视很显眼）。</summary>
    public static void ShockRing(Vector3 pos, float floorY, float radius, Color ca, Color cb, float speed, float life, int count)
    {
        var ps = SpawnPS("EntranceRing", new Vector3(pos.x, floorY + 0.10f, pos.z), Color.white);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.75f, speed * 1.25f);
        main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.55f, radius * 1.10f);
        main.startColor = new ParticleSystem.MinMaxGradient(ca, cb);
        main.gravityModifier = 0f;

        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = radius;
        sh.radiusThickness = 0f;                   // 只在边缘发射
        sh.rotation = new Vector3(90f, 0f, 0f);

        var cl = ps.colorOverLifetime;
        cl.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        cl.color = new ParticleSystem.MinMaxGradient(g);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.70f, 1f, 1.40f));

        ps.Play();
        Object.Destroy(ps.gameObject, life + 0.6f);
    }

    /// <summary>泥土块：向上抛射 + 受重力落下（破土用）。</summary>
    public static void Clods(Vector3 pos, float floorY, int count, float upSpeed, float sizeMul, Color ca, Color cb)
    {
        var ps = SpawnPS("EntranceClod", new Vector3(pos.x, floorY + 0.10f, pos.z), Color.white);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(upSpeed * 0.55f, upSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(0.11f * sizeMul, 0.28f * sizeMul);
        main.startColor = new ParticleSystem.MinMaxGradient(ca, cb);
        main.gravityModifier = 1.35f;

        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Hemisphere;   // 半球朝上
        sh.radius = 0.45f;

        ps.Play();
        Object.Destroy(ps.gameObject, 2.2f);
    }

    /// <summary>一团低矮浓雾（雾现用）：慢、寿命长、几乎不飞散。</summary>
    public static void FogBurst(Vector3 pos, float floorY, int count, float life, float radius, Color ca, Color cb)
    {
        var ps = SpawnPS("EntranceFog", new Vector3(pos.x, floorY + 0.45f, pos.z), Color.white);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.75f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.10f, 0.55f);
        main.startSize = new ParticleSystem.MinMaxCurve(radius * 0.90f, radius * 2.00f);
        main.startColor = new ParticleSystem.MinMaxGradient(ca, cb);
        main.gravityModifier = -0.01f;

        var em = ps.emission;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Sphere;
        sh.radius = radius * 0.75f;

        var cl = ps.colorOverLifetime;
        cl.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.28f), new GradientAlphaKey(0.85f, 0.55f), new GradientAlphaKey(0f, 1f) });
        cl.color = new ParticleSystem.MinMaxGradient(g);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.60f, 1f, 1.50f));

        var noi = ps.noise;
        noi.enabled = true;
        noi.strength = 0.35f;
        noi.frequency = 0.25f;
        noi.scrollSpeed = 0.10f;

        ps.Play();
        Object.Destroy(ps.gameObject, life + 0.8f);
    }

    /// <summary>洞口张开：一层暗盘从小快速摊开再淡掉（叠在常驻地洞上，形成"洞张开了"的动作）。</summary>
    public static void HoleOpen(Vector3 pos, float floorY, float radius, float dur)
    {
        var go = new GameObject("EntranceHole");
        go.transform.position = new Vector3(pos.x, floorY + 0.045f, pos.z);
        var m = NewFadeMat(new Color(0.045f, 0.035f, 0.028f, 0f));
        Disc(go.transform, Vector3.zero, radius, radius * 0.92f, 0.020f, 0f, m);
        go.AddComponent<HoleOpenFx>().Setup(m, dur);
        Object.Destroy(go, dur + 0.4f);
    }

    /// <summary>冷色点光：雾现时给出生点一盏"正在生成东西"的光，随后熄灭。</summary>
    public static void EntranceLight(Vector3 pos, float floorY, float dur, Color c, float peak, float range = 6.5f)
    {
        var go = new GameObject("EntranceLight");
        go.transform.position = new Vector3(pos.x, floorY + 1.10f, pos.z);
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.range = range;   // 【2026-10-29】由调用方给，默认 6.5 = 老行为
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        go.AddComponent<LightRampFx>().Setup(dur, peak);
        Object.Destroy(go, dur + 0.3f);
    }
}
