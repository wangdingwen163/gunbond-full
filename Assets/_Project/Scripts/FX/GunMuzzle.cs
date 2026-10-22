using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 枪口/弹道特效。
///
/// 【P2.5-69 改造】原来是「0.045m 细线 + 0.08s」，在俯视相机下紧贴地面，
/// 看起来像「画在地上的一条线」。改成：
///   ① 加法混合发光条 + 宽度收细 + 末端 alpha 渐隐
///   ② 寿命内整体淡出（实时时钟，Time.timeScale=0 也能回收）
///   ③ 长度截断 —— 远端只画前 16m，避免「一条贴地长线」
///   ④ 命中点补一颗小火花
/// 接口不变（Ensure / HideNow / FlashOn）。
/// </summary>
public class GunMuzzle : MonoBehaviour
{
    LineRenderer builtIn;

    static Material additiveMat;
    static ParticleSystem spark;

    const float MaxTracerLength = 16f;

    void Awake()
    {
        builtIn = GetComponent<LineRenderer>();
        SuppressBuiltIn();
    }

    void OnEnable()
    {
        if (builtIn == null)
            builtIn = GetComponent<LineRenderer>();
        SuppressBuiltIn();
    }

    void LateUpdate()
    {
        SuppressBuiltIn();
    }

    void SuppressBuiltIn()
    {
        LineRenderer[] lines = GetComponentsInChildren<LineRenderer>(true);
        for (int i = 0; i < lines.Length; i++)
        {
            LineRenderer lr = lines[i];
            if (lr == null || lr.gameObject.name == "ShotTracer")
                continue;
            lr.enabled = false;
            if (lr.positionCount != 0)
                lr.positionCount = 0;
        }
    }

    public void HideNow()
    {
        SuppressBuiltIn();
    }

    public static void FlashOn(Component host, Vector3 from, Vector3 to, float duration = 0.07f)
    {
        // 【v0.2f】弹道线从枪口出发：先裁掉「枪口 -> 命中点」之间的墙。
        //   命中判定已经改成相机射线，落点是准星指的；但视觉线从枪口画过去，
        //   贴墙时可能穿墙，所以这里先求一次遮挡，把线截在墙面外 2cm。
        Vector3 delta = to - from;
        float len = delta.magnitude;
        if (len > 0.05f)
        {
            RaycastHit block;
            if (Physics.Raycast(from, delta / len, out block, len - 0.05f, AimSolver.Mask, QueryTriggerInteraction.Ignore))
                to = block.point + (from - block.point).normalized * 0.02f;
        }

        Ensure(host);
        SpawnTracer(host, from, to, duration);
    }

    static Material Additive()
    {
        if (additiveMat != null) return additiveMat;
        // 优先用 Resources 里的材质资产，避免 build 时 Shader.Find 被剥离
        additiveMat = Resources.Load<Material>("M_Tracer");
        if (additiveMat != null) return additiveMat;
        Shader sh = Shader.Find("Legacy Shaders/Particles/Additive");
        if (sh == null) sh = Shader.Find("Particles/Additive");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh == null) return null;
        additiveMat = new Material(sh);
        additiveMat.name = "M_TracerAdditive";
        return additiveMat;
    }

    static void SpawnTracer(Component host, Vector3 from, Vector3 to, float duration)
    {
        // 火花永远打在真实命中点：线可能因 16m 截断而提前结束，落点不能跟着提前。
        Vector3 realTo = to;

        var go = new GameObject("ShotTracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.positionCount = 2;

        // 长度截断：太远的命中点只画前段，避免弹道贴着地面拖一条长线
        Vector3 delta = to - from;
        float len = delta.magnitude;
        if (len > MaxTracerLength)
            to = from + delta / len * MaxTracerLength;

        lr.SetPosition(0, from);
        lr.SetPosition(1, to);

        float w = 0.032f;
        lr.widthMultiplier = w;
        lr.startWidth = w;
        lr.endWidth = w * 0.3f;
        lr.numCapVertices = 2;
        lr.startColor = new Color(1f, 0.96f, 0.62f, 1f);
        lr.endColor = new Color(1f, 0.55f, 0.16f, 0f);   // 末端 alpha=0 → 渐隐

        Material m = Additive();
        if (m != null) lr.sharedMaterial = m;
        else
        {
            LineRenderer src = host != null ? host.GetComponent<LineRenderer>() : null;
            if (src != null && src.sharedMaterial != null) lr.sharedMaterial = src.sharedMaterial;
        }

        var life = go.AddComponent<TracerLife>();
        life.seconds = Mathf.Max(0.04f, duration);
        life.line = lr;
        life.baseWidth = w;

        HitSpark(realTo);
    }

    /// <summary>命中火花：复用同一个粒子系统，避免每次开火都建对象。</summary>
    static void HitSpark(Vector3 p)
    {
        if (spark == null)
        {
            var go = new GameObject("GunHitSpark");
            if (Application.isPlaying) Object.DontDestroyOnLoad(go);
            spark = go.AddComponent<ParticleSystem>();
            // 【R3a】AddComponent 会立刻开播，之后再改 duration 就会刷
            //   "Setting the duration while system is still playing"（每次命中一条警告）
            spark.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = spark.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.06f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.06f, 0.12f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.055f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.92f, 0.45f), new Color(1f, 0.62f, 0.18f));
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.4f;

            var em = spark.emission;
            em.enabled = true;
            em.rateOverTime = 0f;
            em.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, 7) });

            var sh = spark.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.03f;

            var col = spark.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.95f, 0.6f), 0f), new GradientColorKey(new Color(1f, 0.5f, 0.15f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);

            var rend = spark.GetComponent<ParticleSystemRenderer>();
            Material m = Additive();
            if (m != null) rend.sharedMaterial = m;
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        if (!Application.isPlaying) return;
        spark.transform.position = p;
        spark.Clear(true);
        spark.Play(true);
    }

    public static GunMuzzle Ensure(Component host)
    {
        if (host == null) return null;
        return Ensure(host.gameObject);
    }

    public static GunMuzzle Ensure(GameObject host)
    {
        if (host == null) return null;
        GunMuzzle fx = host.GetComponent<GunMuzzle>();
        if (fx == null) fx = host.AddComponent<GunMuzzle>();
        return fx;
    }
}

// 用真实时间回收弹道线：Time.timeScale = 0（面板弹出）时 Destroy(go, t) 永不触发，
// 会导致 ShotTracer 无限堆积。顺便在寿命内整体淡出 + 收细。
public class TracerLife : MonoBehaviour
{
    public float seconds = 0.07f;
    public LineRenderer line;
    public float baseWidth = 0.032f;

    float t;

    void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = 1f - Mathf.Clamp01(t / Mathf.Max(0.001f, seconds));
        if (line != null)
        {
            line.widthMultiplier = baseWidth * (0.3f + 0.7f * k);
            Color a = line.startColor; a.a = k; line.startColor = a;
            Color b = line.endColor; b.a = 0f; line.endColor = b;
        }
        if (t >= seconds)
            Destroy(gameObject);
    }
}
