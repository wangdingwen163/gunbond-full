using UnityEngine;
using UnityEngine.Rendering;

/// <summary>【P4-2 · B2】术士的抛射弹：**慢、直、可躲**。
///
/// 设计约束（写死在这里，别改成追踪）：
///   · 玩家**没有闪避/无敌帧**（全工程搜 dash/roll/iframe = 0 处）→ 远程伤害必须纯靠走位能躲
///   · 飞行 0.9s：玩家 4.8 m/s 能横移 4.3m，站着不动才会吃到
///   · **不追踪**：发射瞬间锁死落点，玩家动就落空
///   · 落点判定用**水平距离**（弹在 ~0.5m 高飞，不按 3D 距离算，避免擦头皮）
///
/// 自证：Shots / Hits / Misses 三个静态计数，无头验收直接 grep 日志。
/// </summary>
public class EnemyBolt : MonoBehaviour
{
    public static int Shots;
    public static int Hits;
    public static int Misses;

    Vector3 from, to;
    float dur, t, arc, radius;
    int damage;
    bool done;

    public static void Launch(Vector3 from, Vector3 to, int damage, float radius, float flight)
    {
        GameObject go = new GameObject("EnemyBolt");
        // 【v0.2di】先定位再建视觉：否则 TrailRenderer 加在世界原点，首帧瞬移到术士手上时
        //   会把这段位移也记成一节拖尾 —— 近距离施法时就表现为一条紫色长线。
        go.transform.position = from;
        EnemyBolt b = go.AddComponent<EnemyBolt>();
        b.from = from;
        b.to = to;
        b.damage = damage;
        b.radius = Mathf.Max(0.2f, radius);
        b.dur = Mathf.Clamp(flight, 0.25f, 2f);
        b.arc = Mathf.Min(0.5f, Vector3.Distance(from, to) * 0.05f);
        b.BuildVisual();
        Shots++;
        Destroy(go, b.dur + 2f);
    }

    static Material sharedMat;

    static Material Mat()
    {
        if (sharedMat != null) return sharedMat;
        Material baseMat = Resources.Load<Material>("M_Tracer");
        if (baseMat != null) sharedMat = new Material(baseMat);
        else
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (sh != null) sharedMat = new Material(sh);
        }
        if (sharedMat != null)
        {
            Color c = new Color(0.72f, 0.46f, 1f, 1f);        // 紫：和玩家的橙色榴弹/火花区分开
            if (sharedMat.HasProperty("_Color")) sharedMat.color = c;
            if (sharedMat.HasProperty("_TintColor")) sharedMat.SetColor("_TintColor", c);
        }
        return sharedMat;
    }

    void BuildVisual()
    {
        GameObject ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        ball.name = "Ball";
        ball.transform.SetParent(transform, false);
        ball.transform.localScale = Vector3.one * 0.20f;   // 【v0.2di】0.30 → 0.20：弹体偏大，缩小后仍明显

        Collider col = ball.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer rend = ball.GetComponent<Renderer>();
        Material m = Mat();
        if (rend != null)
        {
            if (m != null) rend.sharedMaterial = m;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
        }

        TrailRenderer trail = gameObject.AddComponent<TrailRenderer>();
        // 【v0.2di】拖尾改成「固定米数」而不是固定秒数。
        //   原来写死 time = 0.12s：拖尾长度 = 速度 × 0.12，速度一变长线就变长。
        //   dur 被 Clamp 到 0.25s 时速度翻 3 倍 + 首帧瞬移，就是那条紫色长线。
        //   现在按 tailMeters / speed 反算时间，无论快慢，尾巴都是 1.6 米。
        float speed = dur > 0.01f ? Vector3.Distance(from, to) / dur : 20f;
        trail.time = Mathf.Clamp(1.6f / Mathf.Max(1f, speed), 0.02f, 0.12f);
        if (System.Environment.GetEnvironmentVariable("GB_BOLTLOG") == "1")
            Debug.Log("[BOLT] 速度 " + speed.ToString("F1") + " m/s · 拖尾 "
                + trail.time.ToString("F3") + "s → 实际长 " + (speed * trail.time).ToString("F2") + " m");
        trail.Clear();   // 新建就清一次：不继承任何上一帧的顶点
        trail.minVertexDistance = 0.04f;
        trail.startWidth = 0.16f;
        trail.endWidth = 0f;
        trail.numCapVertices = 2;
        trail.startColor = new Color(0.80f, 0.60f, 1f, 1f);
        trail.endColor = new Color(0.45f, 0.20f, 0.85f, 0f);
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        if (m != null) trail.sharedMaterial = m;
    }

    void Update()
    {
        if (done) return;
        t += Time.deltaTime;
        float k = dur <= 0f ? 1f : Mathf.Clamp01(t / dur);

        Vector3 p = Vector3.Lerp(from, to, k);
        p.y += arc * Mathf.Sin(Mathf.PI * k);
        transform.position = p;

        if (k >= 1f) Arrive();
    }

    void Arrive()
    {
        done = true;

        PlayerHealth ph = null;
        GameObject pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null) ph = pl.GetComponent<PlayerHealth>();

        bool hit = false;
        if (ph != null && !ph.ispd)
        {
            Vector3 a = new Vector3(transform.position.x, 0f, transform.position.z);
            Vector3 b = new Vector3(pl.transform.position.x, 0f, pl.transform.position.z);
            hit = Vector3.Distance(a, b) <= radius;
        }

        if (hit)
        {
            Hits++;
            ph.takedamage(damage);
            SoundLibrary.PlayAt("SFX_Explosion", transform.position, 0.45f);
            Debug.Log("[BOLT] hit dmg=" + damage + "  Shots=" + Shots + " Hits=" + Hits + " Misses=" + Misses);
        }
        else
        {
            Misses++;
            Debug.Log("[BOLT] miss  Shots=" + Shots + " Hits=" + Hits + " Misses=" + Misses);
        }
        Destroy(gameObject);
    }
}
