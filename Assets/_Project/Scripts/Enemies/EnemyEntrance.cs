using UnityEngine;
using UnityEngine.AI;

/// <summary>登场方式：不凭空出现。</summary>
public enum EntranceStyle { None = 0, Burst = 1, Drop = 2, Mist = 3 }

/// <summary>
/// 【P2.5-42/43】敌人「登场」——把"原地蹦出来"改成破土 / 跳落 / 雾现。
///
/// 设计要点：
///  · 纯代码驱动（不依赖动画 clip）—— 因为 KayKit 的 Spawn 动画只有 Medium 骨架有，
///    Large 骨架（大怪）没有，用 clip 会导致三种敌人不一致。
///  · 登场期间：接管 transform、关掉 NavMeshAgent / EnemyMovement / EnemyAttack / 全部 Collider
///    ⇒ 不可被打、不会乱走、不会攻击。
///  · 结束时把位置钉回 NavMesh 上的可站立点并 Warp，再把控制权交还 AI。
///
/// 【P2.5-43】可读性改造（用户反馈"破土看不出洞、雾现看不出雾"）：
///  · 相机是俯视 ⇒ **垂直方向的动作会被压扁**，必须靠"地面上的水平线索"叙事。
///  · 破土 = 常驻「地洞」(EntranceFxAnchor→BuildDen) + 瞬时「洞口张开 + 冲击环 + 土块 + 轻震」
///  · 雾现 = 常驻「雾眼」+ 瞬时「低矮浓雾 + 贴地雾环 + 冷色点光」
/// </summary>
[DisallowMultipleComponent]
public class EnemyEntrance : MonoBehaviour
{
    public EntranceStyle style = EntranceStyle.None;
    public float duration = 0.75f;     // 登场总时长（秒）
    public float riseDepth = 1.0f;     // Burst：从地下多深升起（太深会被地板全挡住 ⇒ 看不出"爬出来"）
    public float dropHeight = 3.4f;    // Drop：从多高落下
    public bool shake = true;          // Burst 时是否给镜头一次极轻震动

    /// <summary>【临时 · 仅 A/B 取证】GB_MISTOLD=1 时走「改前」那一套数值。
    /// 取证完成后删掉这一段和上面的 oldLook 分支。</summary>
    static readonly bool MistOldLook = System.Environment.GetEnvironmentVariable("GB_MISTOLD") != null;

    NavMeshAgent nav;
    EnemyMovement move;
    EnemyAttack atk;
    Collider[] cols;
    Vector3 groundPos;
    Vector3 baseScale = Vector3.one;
    bool playing, landed;
    float elapsed;
    float dur = 0.75f;

    void Awake()
    {
        nav = GetComponent<NavMeshAgent>();
        move = GetComponent<EnemyMovement>();
        atk = GetComponent<EnemyAttack>();
        cols = GetComponentsInChildren<Collider>(true);
        baseScale = transform.localScale;
    }

    /// <summary>出生后立刻调用。</summary>
    public void Begin(EntranceStyle s)
    {
        if (s == EntranceStyle.None || playing) return;
        style = s;

        NavMeshHit hit;
        if (NavMesh.SamplePosition(transform.position, out hit, 8f, NavMesh.AllAreas))
            groundPos = hit.position;
        else
            groundPos = transform.position;

        // 【P2.5-80】三条登场音一直在库里、从没接过
        string entId = s == EntranceStyle.Burst ? "SFX_Entrance_Burst"
                     : s == EntranceStyle.Drop ? "SFX_Entrance_Drop"
                     : s == EntranceStyle.Mist ? "SFX_Entrance_Mist" : null;
        if (entId != null)
            SoundLibrary.PlayAt(entId, groundPos, 1f);

        if (nav != null) nav.enabled = false;
        if (move != null) move.enabled = false;
        if (atk != null) atk.enabled = false;
        SetCols(false);

        elapsed = 0f; landed = false; playing = true;
        // 【2026-10-28】原来用碰撞面 y(=0)，但看得见的地板顶面在 y≈0.188 →
        //   洞口/冲击环/土块全被埋在砖里，只在砖缝露一条亮线（= 鼎文看到的「地砖缝冒光」）。
        //   这里改成「看得见的地板顶面」，逻辑碰撞面不动。
        float gy = GroundLevel.Top(groundPos);

        switch (style)
        {
            case EntranceStyle.Burst:
                dur = Mathf.Max(0.35f, duration);
                transform.position = new Vector3(groundPos.x, gy - riseDepth, groundPos.z);
                // A（常驻「地洞」）已经在场上；这里是 B（瞬时）= 洞口张开 + 冲击环 + 土块 + 扬尘
                EntranceFx.HoleOpen(groundPos, gy, 1.55f, 0.60f);
                EntranceFx.ShockRing(groundPos, gy, 1.15f,
                    new Color(0.52f, 0.42f, 0.30f, 0.62f), new Color(0.30f, 0.24f, 0.17f, 0.34f),
                    3.0f, 0.60f, 28);
                EntranceFx.Clods(groundPos, gy, 18, 4.6f, 1.15f,
                    new Color(0.34f, 0.26f, 0.18f, 0.95f), new Color(0.20f, 0.15f, 0.10f, 0.85f));
                Dust(groundPos, 16, 1.05f,
                    new Color(0.40f, 0.31f, 0.22f, 0.72f), new Color(0.24f, 0.18f, 0.13f, 0.48f));
                if (shake) EntranceShake.Shake(0.90f, 0.28f, 0.20f, 1.20f);
                break;

            case EntranceStyle.Drop:
                dur = Mathf.Max(0.35f, duration);
                transform.position = new Vector3(groundPos.x, gy + dropHeight, groundPos.z);
                break;

            case EntranceStyle.Mist:
                dur = Mathf.Max(0.60f, duration * 1.27f);   // 雾要慢慢凝出来
                transform.position = new Vector3(groundPos.x, gy + 0.35f, groundPos.z);
                transform.localScale = baseScale * 0.18f;
                // 【2026-10-29】鼎文：「从地面钻出来的怪，脚下冒光」——就是这一套。
                //   原来 = 34 粒冷雾 + 青色冲击环 1.35m + **离地 1.10m / range 6.5m / 峰值 3.2 的冷白点光**，
                //   点光把直径 13 米的地面照成一片，光源本体又看不见 → 观感就是「地面自己在发光」。
                //   收成：雾 18 粒、环 1.10m 且改成土色、点光 range 2.2 / 峰值 1.2。
                //   Mist 只有「召唤出来的兔子」在走（LevelDirector.SummonMinions），不影响其他怪。
                bool oldLook = MistOldLook;   // 【临时·仅 A/B 取证】GB_MISTOLD=1 走改前那一套
                EntranceFx.FogBurst(groundPos, gy, oldLook ? 34 : 18, dur + 0.95f, 0.95f,
                    oldLook ? new Color(0.66f, 0.82f, 0.84f, 0.42f) : new Color(0.60f, 0.70f, 0.68f, 0.30f),
                    oldLook ? new Color(0.46f, 0.60f, 0.64f, 0.24f) : new Color(0.40f, 0.50f, 0.50f, 0.16f));
                EntranceFx.ShockRing(groundPos, gy, oldLook ? 1.35f : 1.10f,
                    oldLook ? new Color(0.62f, 0.78f, 0.80f, 0.42f) : new Color(0.46f, 0.42f, 0.36f, 0.26f),
                    oldLook ? new Color(0.42f, 0.56f, 0.60f, 0.22f) : new Color(0.30f, 0.27f, 0.22f, 0.14f),
                    1.3f, 1.15f, oldLook ? 30 : 24);
                EntranceFx.EntranceLight(groundPos, gy, dur + 0.40f,
                    oldLook ? new Color(0.55f, 0.78f, 0.82f) : new Color(0.55f, 0.70f, 0.68f),
                    oldLook ? 3.2f : 1.2f,
                    oldLook ? 6.5f : 2.2f);
                Dust(groundPos, 12, 1.40f,
                    new Color(0.62f, 0.72f, 0.74f, 0.55f), new Color(0.34f, 0.42f, 0.46f, 0.35f));
                break;
        }
    }

    void Update()
    {
        if (!playing) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / dur);
        Vector3 p = transform.position;

        switch (style)
        {
            case EntranceStyle.Burst:
            {
                float e = 1f - Mathf.Pow(1f - t, 3f);              // easeOutCubic
                p.y = groundPos.y - riseDepth * (1f - e);
                p.x = groundPos.x + (1f - e) * 0.13f * Mathf.Sin(elapsed * 42f);   // 破土挣扎的抖
                p.z = groundPos.z + (1f - e) * 0.13f * Mathf.Cos(elapsed * 38f);
                break;
            }
            case EntranceStyle.Drop:
            {
                p.y = groundPos.y + dropHeight * (1f - t * t);     // 加速下落
                if (p.y <= groundPos.y)
                {
                    p.y = groundPos.y; p.x = groundPos.x; p.z = groundPos.z;
                    if (!landed)
                    {
                        landed = true;
                        Dust(groundPos, 14, 1.0f,
                            new Color(0.74f, 0.72f, 0.68f, 0.70f), new Color(0.52f, 0.50f, 0.47f, 0.45f));
                        EntranceFx.ShockRing(groundPos, GroundLevel.Top(groundPos), 0.95f,
                            new Color(0.74f, 0.72f, 0.68f, 0.55f), new Color(0.52f, 0.50f, 0.47f, 0.30f),
                            2.4f, 0.50f, 20);
                        StartCoroutine(Squash());
                    }
                }
                break;
            }
            case EntranceStyle.Mist:
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                p.y = groundPos.y + 0.35f * (1f - e);
                float sc = 0.18f + 0.82f * e;
                if (t < 0.85f) sc *= 1f + 0.12f * Mathf.Sin(t * 6.283f * 2f);      // 雾聚时轻微搏动
                transform.localScale = baseScale * sc;
                break;
            }
        }
        transform.position = p;
        if (t >= 1f) Finish();
    }

    System.Collections.IEnumerator Squash()
    {
        float d = 0.14f, e = 0f;
        while (e < d)
        {
            e += Time.deltaTime;
            float k = Mathf.Lerp(1f, 0.72f, e / d) - 0.28f * Mathf.Clamp01(e / d);
            transform.localScale = new Vector3(baseScale.x * (1f + (1f - k) * 0.5f), baseScale.y * k, baseScale.z * (1f + (1f - k) * 0.5f));
            yield return null;
        }
        transform.localScale = baseScale;
    }

    void Finish()
    {
        playing = false;
        transform.position = groundPos;
        transform.localScale = baseScale;
        if (nav != null) { nav.enabled = true; nav.Warp(groundPos); }
        if (move != null) move.enabled = true;
        if (atk != null) atk.enabled = true;
        SetCols(true);
    }

    void SetCols(bool on)
    {
        for (int i = 0; i < cols.Length; i++) if (cols[i] != null) cols[i].enabled = on;
    }

    // ---------- 扬尘（软粒子，自建贴图，零素材依赖） ----------
    public static void Dust(Vector3 pos, int count, float scale, Color c1, Color c2)
    {
        var go = new GameObject("EntranceDust");
        go.transform.position = pos + Vector3.up * 0.06f;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false; main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f * scale, 1.05f * scale);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * scale, 2.4f * scale);
        main.startSize = new ParticleSystem.MinMaxCurve(0.22f * scale, 0.55f * scale);
        main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
        main.gravityModifier = 0.18f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;

        var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var sh = ps.shape; sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.30f * scale;

        var cl = ps.colorOverLifetime; cl.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0.62f, 0f), new GradientAlphaKey(0.40f, 0.35f), new GradientAlphaKey(0f, 1f) });
        cl.color = new ParticleSystem.MinMaxGradient(grad);

        var sol = ps.sizeOverLifetime; sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.70f, 1f, 1.25f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        // ★ 软边 + 强制 Alpha 混合（Particles/Standard Unlit 默认 Opaque → 会渲染成不透明方块）
        r.sharedMaterial = EntranceFx.NewSoftMat(Color.white);

        ps.Play();
        Object.Destroy(go, 3.0f);
    }
}
