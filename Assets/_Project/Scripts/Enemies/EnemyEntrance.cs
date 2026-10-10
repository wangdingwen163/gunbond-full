using UnityEngine;
using UnityEngine.AI;

/// <summary>登场方式：不凭空出现。</summary>
public enum EntranceStyle { None = 0, Burst = 1, Drop = 2, Mist = 3 }

/// <summary>
/// 【P2.5-42】敌人「登场」——把"原地蹦出来"改成破土 / 跳落 / 雾现。
///
/// 设计要点：
///  · 纯代码驱动（不依赖动画 clip）—— 因为 KayKit 的 Spawn 动画只有 Medium 骨架有，
///    Large 骨架（大怪）没有，用 clip 会导致三种敌人不一致。
///  · 登场期间：接管 transform、关掉 NavMeshAgent / EnemyMovement / EnemyAttack / 全部 Collider
///    ⇒ 不可被打、不会乱走、不会攻击。
///  · 结束时把位置钉回 NavMesh 上的可站立点并 Warp，再把控制权交还 AI。
/// </summary>
[DisallowMultipleComponent]
public class EnemyEntrance : MonoBehaviour
{
    public EntranceStyle style = EntranceStyle.None;
    public float duration = 0.75f;     // 登场总时长（秒）
    public float riseDepth = 1.6f;     // Burst：从地下多深升起
    public float dropHeight = 3.4f;    // Drop：从多高落下

    NavMeshAgent nav;
    EnemyMovement move;
    EnemyAttack atk;
    Collider[] cols;
    Vector3 groundPos;
    Vector3 baseScale = Vector3.one;
    bool playing, landed;
    float elapsed;

    static Texture2D softTex;
    static Shader dustShader;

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

        if (nav != null) nav.enabled = false;
        if (move != null) move.enabled = false;
        if (atk != null) atk.enabled = false;
        SetCols(false);

        elapsed = 0f; landed = false; playing = true;

        switch (style)
        {
            case EntranceStyle.Burst:
                transform.position = new Vector3(groundPos.x, groundPos.y - riseDepth, groundPos.z);
                Dust(groundPos, 10, 0.85f, new Color(0.40f, 0.31f, 0.22f, 0.70f), new Color(0.24f, 0.18f, 0.13f, 0.45f));
                break;
            case EntranceStyle.Drop:
                transform.position = new Vector3(groundPos.x, groundPos.y + dropHeight, groundPos.z);
                break;
            case EntranceStyle.Mist:
                transform.position = new Vector3(groundPos.x, groundPos.y + 0.35f, groundPos.z);
                transform.localScale = baseScale * 0.25f;
                Dust(groundPos, 12, 1.40f, new Color(0.58f, 0.68f, 0.70f, 0.45f), new Color(0.30f, 0.38f, 0.42f, 0.30f));
                break;
        }
    }

    void Update()
    {
        if (!playing) return;
        elapsed += Time.deltaTime;
        float t = Mathf.Clamp01(elapsed / duration);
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
                    if (!landed) { landed = true; Dust(groundPos, 14, 1.0f, new Color(0.74f, 0.72f, 0.68f, 0.70f), new Color(0.52f, 0.50f, 0.47f, 0.45f)); StartCoroutine(Squash()); }
                }
                break;
            }
            case EntranceStyle.Mist:
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                p.y = groundPos.y + 0.35f * (1f - e);
                float sc = 0.25f + 0.75f * e;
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

    // ---------- 尘土（自建粒子，不依赖任何资源） ----------
    static Texture2D SoftTex()
    {
        if (softTex != null) return softTex;
        int S = 64; softTex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        var px = new Color32[S * S];
        float r = S * 0.5f;
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Mathf.Sqrt((x + 0.5f - r) * (x + 0.5f - r) + (y + 0.5f - r) * (y + 0.5f - r)) / r;
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        softTex.SetPixels32(px); softTex.Apply();
        softTex.wrapMode = TextureWrapMode.Clamp;
        return softTex;
    }

    static Shader DustShader()
    {
        if (dustShader != null) return dustShader;
        dustShader = Shader.Find("Particles/Standard Unlit");
        if (dustShader == null) dustShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
        if (dustShader == null) dustShader = Shader.Find("Sprites/Default");
        return dustShader;
    }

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
        var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.30f * scale;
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
        // 【关键】Particles/Standard Unlit 默认是 Opaque ⇒ 粒子会渲染成不透明方块（“一堆黄方块”的根因）。
        // 必须链式把渲染模式切成 Alpha 混合。
        var m = new Material(DustShader());
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", SoftTex());
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", SoftTex());
        if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
        if (m.HasProperty("_Mode")) m.SetFloat("_Mode", 2f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.DisableKeyword("_ALPHATEST_ON");
        m.EnableKeyword("_ALPHABLEND_ON");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        r.material = m;
        ps.Play();
        Object.Destroy(go, 3.0f);
    }
}
