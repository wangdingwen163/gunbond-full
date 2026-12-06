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

    /// <summary>【v0.2ge · 2026-11-20】弹道视觉整体删除（鼎文：只删光，判定不动）。
    ///
    /// 【为什么删】为了「看得见」曾把线宽拉到 0.05m（≈5px）→ 一根粗光棒，难看；
    ///   再改成飞行弹丸 + 尾迹（A/B 两档）也都不接受。原话：
    ///   「只把光删掉就行，我试打准星基本能对上，不像之前是飘的」。
    ///
    /// 【保留】① Ensure(host)：枪 prefab 自带的 LineRenderer 仍要压掉，否则会露出旧激光
    ///         ② HitSpark(to)：命中火花 = 「打中了」的反馈，不是那道光线
    /// 【不动】命中判定 / 伤害 / 穿透 / 散射 / 爆炸全在 WeaponRuntime，与这里无关。
    /// </summary>
    public static void FlashOn(Component host, Vector3 from, Vector3 to, float duration = 0.07f)
    {
        Ensure(host);
        HitSpark(to);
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
