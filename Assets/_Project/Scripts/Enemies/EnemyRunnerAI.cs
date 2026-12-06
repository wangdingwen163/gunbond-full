using UnityEngine;
using UnityEngine.AI;

/// <summary>【P4-2 · B4】突袭兵（Runner）：追到 8m 先蓄力 0.35s（脚下橙环预警），再 0.45s 冲刺 ×2.2，
/// 冲完 0.8s 硬直 + 3s 冷却。**冲刺目标在起冲瞬间锁定** —— 所以能靠侧移躲掉，不是追踪弹。
///
/// 为什么不自己管 NavMesh：路径、转向、难度乘区、冰冻减速全在 `EnemyMovement` 里，
/// 重写一遍就是四份要同步的公式。这里只通过它的 `roleSpeedMul` 调速；
/// 冲刺那 0.45s 临时关掉 `EnemyMovement`（它会每 0.15s 把目标改回玩家 = 追踪），结束后交还。
///
/// 不额外加伤害：冲刺只负责"缩短距离"，咬人仍由 `EnemyAttack` 决定（每 0.5s 一次）。
/// </summary>
public class EnemyRunnerAI : MonoBehaviour
{
    [Header("冲刺")]
    [Tooltip("进入这个水平距离就开始蓄力")]
    public float triggerRange = 8f;
    [Tooltip("比这更近就别冲了：贴脸冲刺等于白送一次硬直")]
    public float dashMinRange = 3.5f;
    [Tooltip("蓄力/预警时长 —— 玩家唯一能反应的窗口")]
    public float windupTime = 0.35f;
    public float dashTime = 0.45f;
    public float dashSpeedMul = 2.2f;
    [Tooltip("冲完硬直（完全停住）")]
    public float recoverTime = 0.8f;
    [Tooltip("两次冲刺之间至少间隔")]
    public float cooldown = 3f;
    [Tooltip("冲刺途中经过玩家这么近，记一次「冲撞」（只做统计，不加伤害）")]
    public float dashHitRange = 1.7f;

    enum Phase { Chase, Windup, Dash, Recover, Cooldown }

    Phase phase = Phase.Chase;
    float t;
    float cd;
    float dashSpeed;
    bool bumped;
    Vector3 dashTarget;
    float clampLogAt;

    EnemyMovement mv;
    NavMeshAgent nav;
    EnemyHealth self;
    PlayerHealth ph;
    Transform pl;

    GameObject ring;
    static Material sharedMat;

    static int dashes;
    static int bumps;
    static float lastSummary = -999f;
    const float SummaryEvery = 15f;

    static Material Mat()
    {
        if (sharedMat != null) return sharedMat;
        Material baseMat = Resources.Load<Material>("M_Tracer");
        if (baseMat != null) sharedMat = new Material(baseMat);
        else
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh != null) sharedMat = new Material(sh);
        }
        if (sharedMat != null)
        {
            Color c = new Color(1f, 0.42f, 0.10f, 1f);   // 橙：和术士紫、召唤者绿区分开
            if (sharedMat.HasProperty("_Color")) sharedMat.color = c;
            if (sharedMat.HasProperty("_TintColor")) sharedMat.SetColor("_TintColor", c);
        }
        return sharedMat;
    }

    void Awake()
    {
        mv = GetComponent<EnemyMovement>();
        nav = GetComponent<NavMeshAgent>();
        self = GetComponent<EnemyHealth>();
        GameObject pgo = GameObject.FindGameObjectWithTag("Player");
        if (pgo != null) { pl = pgo.transform; ph = pgo.GetComponent<PlayerHealth>(); }
        // 【v0.2be · 2026-10-30】不再建「脚下橙环」。
        // 排查结论：这是 1.59m 直径、0.02 厚的圆盘（M_Tracer 材质，贴地 y=0.16），
        // 蓄力时出现 0.35s 并涨到 1.5 倍 —— 在俯视镜头里就是「地上一圈圆的黄色」，
        // 圆盘边缘压在砖缝上又会被看成「地缝里黄」。
        // 实测：单独隐藏这一个对象，地面暖黄像素 16 -> 0；其余 492 个渲染器都无此效果。
        // 【自测开关】GB_RUNNERRING=1 时恢复建圈，用于 A/B 对比；默认不建。
        if (System.Environment.GetEnvironmentVariable("GB_RUNNERRING") == "1") BuildRing();
    }

    /// <summary>脚下橙环：只在蓄力那 0.35s 出现，并在这段时间里涨大 —— 这是"要冲了"的唯一提示。</summary>
    void BuildRing()
    {
        ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.AddComponent<TempVisual>();   // 【v0.2dd】标记：克隆时按组件清空
        ring.name = "RunnerChargeRing";
        Collider c0 = ring.GetComponent<Collider>();
        if (c0 != null) Destroy(c0);
        // 【v0.2fx · 2026-11-19 贴地圆盘】同 SummonSigil 的根因：挂父 + localY=0.05
        //   → 埋进地砖（地板顶面 0.188~0.261），只看得到砖缝里一条线；挂父还继承旋转。
        //   改成不挂父 + RingFollower 锁地板高度。默认不建（见上方 GB_RUNNERRING），
        //   这里同步修，免得哪天打开 A/B 开关又冒一个同样的毛病。
        ring.transform.SetParent(null, false);
        ring.transform.localScale = new Vector3(0.8f, 0.01f, 0.8f);
        var rf = ring.AddComponent<RingFollower>();
        rf.target = transform;
        rf.clearance = 0.03f;
        rf.radius = 0.6f;        // 蓄力时会涨到 1.5 倍（半径 0.4 → 0.6），按最大取
        rf.lockRotation = true;
        rf.SnapNow();

        Renderer r = ring.GetComponent<Renderer>();
        Material m = Mat();
        if (r != null)
        {
            if (m != null) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        ring.SetActive(false);
    }

    void Update()
    {
        if (self == null || self.isdead) return;
        if (pl == null)
        {
            GameObject pgo = GameObject.FindGameObjectWithTag("Player");
            if (pgo != null) { pl = pgo.transform; ph = pgo.GetComponent<PlayerHealth>(); }
            if (pl == null) return;
        }

        // 玩家已死 / 停摆：把所有外挂倍率还原，别让死局里还有怪在冲
        if (ph != null && ph.ispd)
        {
            EndDash();
            if (mv != null) mv.roleSpeedMul = 1f;
            SetRing(false);
            return;
        }

        Vector3 flat = pl.position - transform.position;
        flat.y = 0f;
        float dist = flat.magnitude;

        switch (phase)
        {
            case Phase.Chase:
                if (mv != null) mv.roleSpeedMul = 1f;
                SetRing(false);
                if (dist <= triggerRange && dist >= dashMinRange && nav != null && nav.isOnNavMesh)
                {
                    phase = Phase.Windup;
                    t = 0f;
                    if (mv != null) mv.roleSpeedMul = 0.25f;   // 蓄力时明显减速（可读性）
                    SetRing(true);
                }
                break;

            case Phase.Windup:
                t += Time.deltaTime;
                if (ring != null)
                {
                    float k = Mathf.Clamp01(t / Mathf.Max(0.01f, windupTime));
                    float s = Mathf.Lerp(0.8f, 1.5f, k);
                    ring.transform.localScale = new Vector3(s, 0.01f, s);
                }
                if (t >= windupTime)
                    BeginDash(dist);
                break;

            case Phase.Dash:
                t += Time.deltaTime;
                if (nav != null && nav.enabled) nav.speed = dashSpeed;
                if (!bumped && dist <= dashHitRange)
                {
                    bumped = true;
                    bumps++;
                }
                if (t >= dashTime || ReachedTarget())
                    BeginRecover();
                break;

            case Phase.Recover:
                t += Time.deltaTime;
                if (mv != null) mv.roleSpeedMul = 0f;   // 完全停住 = 硬直
                if (t >= recoverTime)
                {
                    phase = Phase.Cooldown;
                    cd = cooldown;
                    if (mv != null) mv.roleSpeedMul = 1f;
                }
                break;

            case Phase.Cooldown:
                cd -= Time.deltaTime;
                if (mv != null) mv.roleSpeedMul = 1f;
                if (cd <= 0f)
                    phase = Phase.Chase;
                break;
        }

        ClampToArena();

        if (Time.time - lastSummary >= SummaryEvery)
        {
            lastSummary = Time.time;
            Debug.Log("[RUNNER] 冲刺累计 " + dashes + " 次 · 冲撞 " + bumps + " 次");
        }
    }

    /// <summary>【v0.2er】和巨像同一根因：冲刺期间 `EnemyMovement` 关掉、按锁定点跑固定时长，
    ///   玩家贴墙时突袭兵会冲过墙（NavMesh ±43 / 墙内面 39.5）。每帧硬钳到 38.6 + 到点即停。</summary>
    void ClampToArena()
    {
        // 【S3·B03 收尾】原来这里是 38.6，比 EnemyMovement 的 38.2 还外 0.4m ⇒
        //   冲刺结束时位置在 38.6，下一帧被 EnemyMovement 钳回 38.2 又记一次「越界拦截」。
        //   现在全工程只用 ArenaClamp 一条线。
        float Limit = EnemyMovement.ArenaClamp;
        Vector3 p = transform.position;
        float cx = Mathf.Clamp(p.x, -Limit, Limit);
        float cz = Mathf.Clamp(p.z, -Limit, Limit);
        if (Mathf.Abs(cx - p.x) < 0.001f && Mathf.Abs(cz - p.z) < 0.001f) return;
        Vector3 np = new Vector3(cx, p.y, cz);
        transform.position = np;
        if (nav != null && nav.enabled && nav.isOnNavMesh) nav.Warp(np);
        if (Time.time - clampLogAt > 2f)
        {
            clampLogAt = Time.time;
            Debug.Log("[RUNNER] 越界拦截 (" + p.x.ToString("F1") + "," + p.z.ToString("F1")
                + ") -> (" + cx.ToString("F1") + "," + cz.ToString("F1") + ")");
        }
    }

    bool ReachedTarget()
    {
        Vector3 a = transform.position; a.y = 0f;
        Vector3 b = dashTarget; b.y = 0f;
        return Vector3.Distance(a, b) <= 0.7f;
    }

    void BeginDash(float dist)
    {
        SetRing(false);
        phase = Phase.Dash;
        t = 0f;
        bumped = false;
        dashes++;

        // 锁定起冲瞬间的玩家位置：玩家侧移就能躲（这是"可躲"的实现，不是追踪）
        // 【S3·B03 收尾】锁定点也要夹进场地内侧：否则玩家贴墙时突袭兵照样冲进墙线
        dashTarget = EnemyMovement.ClampTarget(pl.position);
        dashTarget.y = transform.position.y;

        if (mv != null)
        {
            // nav.speed 此刻是「蓄力减速后」的值（roleSpeedMul = 0.25），先除回去再乘冲刺倍率
            float cur = nav != null ? nav.speed : 4f;
            float baseSpd = cur / Mathf.Max(0.05f, mv.roleSpeedMul);
            dashSpeed = Mathf.Max(1f, baseSpd * dashSpeedMul);
            mv.enabled = false;
        }
        if (nav != null)
        {
            nav.enabled = true;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(dashTarget, out hit, 2f, NavMesh.AllAreas))
                dashTarget = hit.position;
            if (nav.isOnNavMesh)
            {
                nav.speed = dashSpeed;
                nav.SetDestination(dashTarget);
            }
        }

        Debug.Log("[RUNNER] 冲刺 #" + dashes + " dist=" + dist.ToString("F1")
            + " 速度 " + dashSpeed.ToString("F1") + " 目标锁 (" + dashTarget.x.ToString("F1")
            + "," + dashTarget.z.ToString("F1") + ")");
    }

    void BeginRecover()
    {
        phase = Phase.Recover;
        t = 0f;
        EndDash();
    }

    /// <summary>交还控制权给 EnemyMovement（它每帧会重设 nav.speed）。</summary>
    void EndDash()
    {
        if (mv != null && !mv.enabled) mv.enabled = true;
    }

    void SetRing(bool on)
    {
        if (ring != null && ring.activeSelf != on) ring.SetActive(on);
    }

    void OnDestroy()
    {
        if (ring != null) Destroy(ring);
    }
}
