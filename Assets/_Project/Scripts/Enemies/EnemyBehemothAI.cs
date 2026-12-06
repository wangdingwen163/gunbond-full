using UnityEngine;
using UnityEngine.AI;

/// <summary>【P4-2 · B5】巨像（Behemoth）：追到 10m **冲锋**（0.7s ×2.0，撞到玩家击退），
/// 到 2.5m **落地震荡**（AoE r3.5 / 20 伤 / 1.2s 可见前摇）。解法 = 侧滚躲前摇 / 绕开冲锋线。
///
/// 和 B4 突袭兵同一套骨架，但两处不同：
/// 1) 冲锋只有 0.7s（短、快、不追第二段），撞到只击退不加伤 —— 伤害仍归 `EnemyAttack` 咬人；
/// 2) 近身不再是白给：2.5m 内进入 1.2s 震荡前摇，脚下红环涨到 r3.5 —— 这是玩家唯一的反应窗口。
///
/// 移动/转向/难度乘区仍然只走 `EnemyMovement.roleSpeedMul`；冲锋那 0.7s 临时关掉它
/// （否则它每 0.15s 把目标改回玩家 = 追踪弹），结束后交还。
/// </summary>
public class EnemyBehemothAI : MonoBehaviour
{
    [Header("冲锋")]
    [Tooltip("进入这个水平距离开始冲锋")]
    public float chargeTrigger = 9.5f;
    [Tooltip("比这更近就不冲了：贴身改走震荡")]
    public float chargeMinRange = 4f;
    [Tooltip("冲锋持续时长")]
    public float chargeTime = 0.7f;
    /// <summary>【2026-10-27 · P1】冲锋前摇。之前是 **零前摇**（Chase 同帧切 Charge 就开始跑），
    ///   鼎文实测「没有反应时间」——18 m/s 不是主因，缺的是可读起手。
    ///   前摇期间完全停住 + 地面橙环从外向内收缩，前摇结束才锁定目标点。</summary>
    public float chargeWindup = 0.55f;
    [Tooltip("冲锋速度倍率（基准 = nav.speed / 当前 roleSpeedMul）")]
    public float chargeSpeedMul = 3.4f;
    [Tooltip("冲锋速度上限（0 = 不限制）。Boss 狂暴×1.2 叠在本就×3.4 的冲锋上会到 32m/s，必须封顶")]
    public float maxChargeSpeed = 0f;
    [Tooltip("冲锋途中经过玩家这么近 = 撞到，触发击退")]
    public float chargeHitRange = 1.6f;
    [Tooltip("冲锋后的硬直")]
    public float chargeRecover = 1.3f;
    [Tooltip("两次冲锋之间至少间隔")]
    public float chargeCooldown = 5f;
    /// <summary>【2026-10-28 · 方案A】冲锋撞到玩家的击退距离（0.8 而不是 1.2：不被弹进怪堆）。</summary>
    public float chargeKnockback = 0.8f;
    /// <summary>【2026-10-28 · 方案A】后摇期间自己的受伤乘区 —— 躲开就赚的「破绽」。</summary>
    public float vulnerableMul = 1.25f;
    /// <summary>【2026-10-28 · 方案A】同屏巨像数量达到这个值 → 冲锋冷却额外乘算。</summary>
    public int crowdThreshold = 3;
    public float crowdCooldownMul = 1.5f;

    [Header("落地震荡")]
    [Tooltip("进入这个距离开始前摇")]
    public float slamRange = 2.5f;
    [Tooltip("前摇时长 —— 玩家唯一的反应窗口，必须可见")]
    public float slamWindup = 1.2f;
    [Tooltip("震荡半径")]
    public float slamRadius = 3.5f;
    [Tooltip("震荡伤害（走 PlayerHealth.takedamage，吃护甲/无敌）")]
    public int slamDamage = 20;
    [Tooltip("震荡击退距离")]
    public float slamKnockback = 1.2f;
    [Tooltip("震荡后的硬直")]
    public float slamRecover = 1.2f;
    [Tooltip("两次震荡之间至少间隔")]
    public float slamCooldown = 4f;

    enum Phase { Chase, ChargeWindup, Charge, ChargeRecover, SlamWindup, SlamRecover }

    Phase phase = Phase.Chase;
    float t;
    float chargeCd, slamCd;
    /// <summary>【2026-10-27】缓存的基础移速（nav.speed / roleSpeedMul）。
    ///   冲锋前摇期间 roleSpeedMul 被置 0 → 起冲那一帧算出的"基础速度"变成 0，
    ///   再乘 ×3.4 后只剩 1.0 m/s（鼎文实测：巨像像爬）。所以必须在 Chase 阶段先缓存。</summary>
    float cachedBaseSpeed;
    float chargeSpeed;
    bool hitPlayerThisCharge;
    Vector3 chargeTarget;
    Vector3 chargeStart;
    float origAccel; bool accelSaved;
    ObstacleAvoidanceType origAvoid; bool avoidSaved;

    EnemyMovement mv;
    NavMeshAgent nav;
    EnemyHealth self;
    PlayerHealth ph;
    PlayerMovement pm;
    Transform pl;

    GameObject ring;
    static Material sharedMat;

    // 【验收用】跨实例累计，harness 报告直接读
    public static int Charges, Slams, SlamHits, SlamKnockbacks, ChargeKnockbacks;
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
            Color c = new Color(1f, 0.16f, 0.12f, 1f);   // 红：和突袭兵橙、术士紫、召唤者绿区分开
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
        if (pgo != null) BindPlayer(pgo);
        // 【P4-11c】不再在 Awake 无条件建环：克隆体会「继承一个 + 再建一个」= 脚下两个光
        //   ⇒ 改为 SetRing 里按需创建（见下）
    }

    /// <summary>墙内面（PlayerMovement.LIMIT 38.6 再留 0.9m 余量）——和场地边界同一口径。</summary>
    const float ArenaHalf = 39.5f;
    /// <summary>【v0.2eo · B】砸地环的环带内径比：0.86 → 带宽 = 外半径 × 0.14 = 0.49m。
    ///   旧值 0.55 → 带宽 1.58m，贴墙时 31% 面积铺进墙外虚空。</summary>
    const float SlamRingInnerRatio = 0.86f;
    float wallLogAt;
    float ringLogAt;
    float clampLogAt;
    float ringClampLogAt;
    float ringDrawLogAt;
    float slamTestAt = -10f;
    /// <summary>【v0.2er · 验收】整场战斗里巨像离场地中心的最大坐标（应恒 ≤ 38.6）。</summary>
    float maxBound;

    /// <summary>【v0.2eo】到最近一面墙的水平距离（m）。用于判断「这个位置砸地环会不会铺出墙外」。</summary>
    float WallDist()
    {
        // 【v0.2et】四向射线实测，不再假设墙在 39.5 —— 之前就是拿假设值当真理，
        //   所以环的收口一直按错的墙位算，看着仍然越界。
        Vector3 origin = transform.position + Vector3.up * 0.6f;
        float best = 999f;
        Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
        for (int i = 0; i < 4; i++)
        {
            RaycastHit[] hits = Physics.RaycastAll(origin, dirs[i], 60f, ~0, QueryTriggerInteraction.Ignore);
            float far = -1f;   // 该方向最远的那面墙 = 外圈围墙（场内还有装饰矮墙，最近的不是边界）
            for (int h = 0; h < hits.Length; h++)
            {
                Collider c = hits[h].collider;
                if (c == null) continue;
                if (c.isTrigger) continue;
                Transform t = c.transform;
                if (t.IsChildOf(transform)) continue;
                if (t.GetComponent<EnemyHealth>() != null) continue;
                if (t.GetComponent<PlayerHealth>() != null) continue;
                if (t.GetComponentInParent<PlayerHealth>() != null) continue;
                string nm = c.gameObject.name;
                if (!(nm.StartsWith("Wall") || nm.StartsWith("Boundary"))) continue;
                if (hits[h].distance > far) far = hits[h].distance;
            }
            // 【v0.2eu】关键修正：四个方向各取最远的墙，再取「四个方向里最近的一个」。
            //   上一版把 4 个方向混在一起取全局最大值 ⇒ 巨像贴着东墙时返回的是西墙 39.66，
            //   于是「离墙够远」永远成立，砸地照旧、红环照旧越界。
            if (far > 0f && far < best) best = far;
        }
        if (best > 100f)
        {
            Vector3 p = transform.position;
            best = Mathf.Min(ArenaHalf - Mathf.Abs(p.x), ArenaHalf - Mathf.Abs(p.z));   // 兜底
        }
        return best;
    }

    /// <summary>【v0.2er】越界拦截：冲锋那 0.7s 里 `EnemyMovement` 是关着的（`mv.enabled=false`，
    ///   否则它会每 0.15s 把目标改回玩家 = 追踪弹），nav 只按起冲时锁定的点跑固定时长 ⇒ 玩家贴墙时
    ///   巨像会冲过头、站到墙外（NavMesh 烘到 ±43，而墙内面只有 39.5）。每帧硬钳到 38.6（与玩家同口径）。
    ///   同时 Charge 阶段改成「到点即停」，不再靠计时器跑满。</summary>
    void ClampToArena()
    {
        // 【S3·B03 收尾】与 EnemyMovement 统一为一条线（原来 38.6 会和 38.2 打架）
        float Limit = EnemyMovement.ArenaClamp;
        Vector3 p = transform.position;
        maxBound = Mathf.Max(maxBound, Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)));
        float cx = Mathf.Clamp(p.x, -Limit, Limit);
        float cz = Mathf.Clamp(p.z, -Limit, Limit);
        if (Mathf.Abs(cx - p.x) < 0.001f && Mathf.Abs(cz - p.z) < 0.001f) return;
        Vector3 np = new Vector3(cx, p.y, cz);
        transform.position = np;
        // 【v0.2es】必须写 nav.nextPosition：NavMeshAgent 有自己的内部更新，
        //   只改 transform 会被它在同一帧覆盖回去（实测日志 边界峰值 38.73 > 上限 38.60）。
        if (nav != null && nav.enabled && nav.isOnNavMesh) nav.nextPosition = np;
        if (Time.time - clampLogAt > 2f)
        {
            clampLogAt = Time.time;
            Debug.Log("[BEHEMOTH] 越界拦截 (" + p.x.ToString("F1") + "," + p.z.ToString("F1")
                + ") -> (" + cx.ToString("F1") + "," + cz.ToString("F1") + ")");
        }
    }

    bool ReachedTarget()
    {
        Vector3 a = transform.position; a.y = 0f;
        Vector3 b = chargeTarget; b.y = 0f;
        return Vector3.Distance(a, b) <= 0.9f;
    }

    void BindPlayer(GameObject pgo)
    {
        pl = pgo.transform;
        ph = pgo.GetComponent<PlayerHealth>();
        pm = pgo.GetComponent<PlayerMovement>();
    }

    /// <summary>脚下红环：冲锋时短暂亮起（0.25s 预警）；震荡前摇那 1.2s 从 r0.8 涨到 r3.5。</summary>
    /// <summary>【v0.2cv】改成和精英环同一套「地面贴花」（RingMesh.Decal）。
    ///   根因：旧版是 CreatePrimitive(Cylinder) + M_Tracer，挂在敌人脚下 localY=0.12；
    ///   怪根本身约 0.1 ⇒ 世界高度 ≈ 0.22，低于地板顶面 0.272 ⇒ 圆盘埋在砖里，
    ///   只从砖缝里透出来 = 鼎文说的「漏光」（跟当年突袭兵橙环一模一样的问题）。
    ///   Decal 模式由 RingFollower 把 Y 锁在地板顶面 + clearance，且不再挂在怪身上
    ///   （不继承怪的缩放/旋转）—— 克隆体也不会把这个环复制走。</summary>
    void BuildRing()
    {
        // 【v0.2fh · 鼎文决定】红圈永久删除，只改巨像自己（其他敌人的环一律不动）。
        //   替代：本体发光（暖白 → 橙 → 橙红 → 最后闪白）。
        //   为什么不再用地面环：墙只有 1.2m、相机俯视 ⇒ 墙外地面可见，任何越界像素都露；
        //   钳制只能保住几何半径，贴墙时又被压成 0.5m，预警和观感两头不讨好。
        ring = null;
        return;
    }

    void _DisabledBuildRing()
    {
        // 【v0.2fd · 恢复】红环回来了。
        //   2026-11-08 取证推翻了「墙透光」的假设：
        //     墙材质 Standard / Opaque / ZWrite 1 / alpha 1（完全不透明）；
        //     环材质 GroundMark / ZTest LEqual（受深度约束，不会穿墙绘制）；
        //     真因是墙只有 1.2m 高（scale y 0.3 × 碰撞 4m）、墙顶 1.4m，相机俯视直接越过墙顶；
        //     而巨像被钳在 ±38.6、环外半径 1.6 ⇒ 环外缘到 40.2，墙内面在 39.66 ⇒ 确实越界 0.54m。
        //   所以：环本身没问题，恢复它；越界靠下方 SetRing 的「外半径钳到墙内」兜住。
        //   鼎文 2026-11-08 决定：若恢复后仍看出界，就永久删除本环，改用自发光/变色/停顿替代。
        // 【v0.2eo · B】innerRatio 0.55 -> 0.86：环带从 1.58m 收到 0.49m（外半径仍 = slamRadius 3.5m）。
        //   原来 1.93~3.5m 的宽红带贴墙时 31% 面积铺进墙外虚空，俯视看就是「红边压出场地」。
        ring = RingMesh.Spawn("BehemothSlamRing", transform, Mat(), 0.4f, SlamRingInnerRatio, 0.03f, RingMesh.RingMode.Decal);
        if (ring != null) ring.AddComponent<TempVisual>();   // 【v0.2dd】标记：克隆时按组件清空
        if (ring == null) return;
        ring.SetActive(false);
    }

    // ── 【v0.2fh】本体发光替代红圈 ──
    bool glowOn;
    float glowAt, glowDur;
    Color glowBase;
    bool glowBaseCaptured;

    void StartGlow(float dur)
    {
        if (self == null) return;
        if (!glowBaseCaptured)
        {
            glowBase = self.baseTint;
            glowBaseCaptured = true;
        }
        glowAt = Time.time;
        glowDur = Mathf.Max(0.12f, dur);
        glowOn = true;
    }

    void TickGlow()
    {
        if (!glowOn) return;
        if (self == null) { glowOn = false; return; }

        float k = Mathf.Clamp01((Time.time - glowAt) / glowDur);
        if (k >= 1f)
        {
            glowOn = false;
            if (glowBaseCaptured) self.SetBaseTint(glowBase);
            Debug.Log("[巨像·发光] 结束（前摇 " + glowDur.ToString("F2") + "s）");
            return;
        }

        Color c = Color.Lerp(new Color(1f, 0.92f, 0.80f), new Color(1f, 0.42f, 0.12f), k);
        if (k > 0.88f) c = Color.Lerp(c, Color.white, (k - 0.88f) / 0.12f);
        self.SetBaseTint(c);
    }

    void Update()
    {
        TickGlow();
        if (self == null || self.isdead) return;

        if (pl == null)
        {
            GameObject pgo = GameObject.FindGameObjectWithTag("Player");
            if (pgo != null) BindPlayer(pgo);
            if (pl == null) return;
        }

        // 玩家已死 / 停摆：还原所有外挂倍率，别让死局里还有怪在冲
        if (ph != null && ph.ispd)
        {
            EndCharge();
            if (mv != null) mv.roleSpeedMul = 1f;
            SetRing(false, 0.8f);
            return;
        }

        chargeCd -= Time.deltaTime;
        slamCd -= Time.deltaTime;

        Vector3 flat = pl.position - transform.position;
        flat.y = 0f;
        float dist = flat.magnitude;

        switch (phase)
        {
            case Phase.Chase:
                if (mv != null) mv.roleSpeedMul = 1f;
                CacheBaseSpeed();
                SetRing(false, 0.8f);
                // 【v0.2eo · C】贴墙不起震荡：环外半径 = slamRadius(3.5m)，离墙不足一个环半径时
                //   环必然铺进墙外虚空 → 改为只冲锋（冲锋把玩家从墙边撞开，压力不丢）。
                bool wallOk = WallDist() >= slamRadius + 1.0f;   // 【v0.2ew】余量 0.3 -> 1.0：5cm 在屏幕上等于贴墙
                if (dist <= slamRange && slamCd <= 0f && wallOk)
                {
                    BeginSlamWindup();
                }
                else if (dist <= slamRange && slamCd <= 0f && !wallOk && Time.time - wallLogAt > 3f)
                {
                    wallLogAt = Time.time;
                    Debug.Log("[BEHEMOTH] 贴墙不砸地：实测墙距 " + WallDist().ToString("F2")
                        + "m < 环半径 " + slamRadius.ToString("F1") + "m -> 只冲锋");
                }
                else if (dist <= chargeTrigger && (dist >= chargeMinRange || !wallOk) && chargeCd <= 0f)
                {
                    BeginChargeWindup(dist);
                }
                break;

            case Phase.ChargeWindup:
                t += Time.deltaTime;
                if (mv != null) mv.roleSpeedMul = 0f;            // 停住 = 前摇可读
                {
                    // 环从大到小收：读作「马上要冲了」
                    float k = Mathf.Clamp01(t / Mathf.Max(0.01f, chargeWindup));
                    SetRing(true, Mathf.Lerp(3.2f, 1.0f, k));
                }
                if (t >= chargeWindup) BeginCharge(dist);
                break;

            case Phase.Charge:
                t += Time.deltaTime;
                if (nav != null && nav.enabled) nav.speed = chargeSpeed;
                if (!hitPlayerThisCharge && dist <= chargeHitRange)
                {
                    hitPlayerThisCharge = true;
                    ChargeKnockbacks++;
                    KnockPlayer(chargeKnockback, 0.2f);
                    Debug.Log("[BEHEMOTH] 冲锋撞到玩家 dist=" + dist.ToString("F2") + " -> 击退 1.2m");
                }
                if (t >= chargeTime || ReachedTarget()) BeginChargeRecover();
                break;

            case Phase.ChargeRecover:
                t += Time.deltaTime;
                if (mv != null) mv.roleSpeedMul = 0f;
                ApplyVulnerable(true);
                if (t >= chargeRecover)
                {
                    ApplyVulnerable(false);
                    phase = Phase.Chase;
                    // 【2026-10-28 · 方案A】同屏多只巨像时冷却额外×1.5，防「轮流撞」无解局面
                    int alive = CountAliveBehemoths();
                    chargeCd = chargeCooldown * (alive >= crowdThreshold ? crowdCooldownMul : 1f);
                    Debug.Log("[BEHEMOTH] 后摇结束 冷却 " + chargeCd.ToString("F1") + "s（同屏 " + alive + " 只）");
                    if (mv != null) mv.roleSpeedMul = 1f;
                }
                break;

            case Phase.SlamWindup:
                t += Time.deltaTime;
                if (mv != null) mv.roleSpeedMul = 0f;   // 完全停住 = 前摇可读
                {
                    float k = Mathf.Clamp01(t / Mathf.Max(0.01f, slamWindup));
                    float r = Mathf.Lerp(0.8f, slamRadius * 2f, k);
                    SetRing(true, r);
                }
                if (t >= slamWindup) DoSlam(dist);
                break;

            case Phase.SlamRecover:
                t += Time.deltaTime;
                if (mv != null) mv.roleSpeedMul = 0f;
                SetRing(false, 0.8f);
                if (t >= slamRecover)
                {
                    phase = Phase.Chase;
                    slamCd = slamCooldown;
                    if (mv != null) mv.roleSpeedMul = 1f;
                }
                break;
        }

        // 【v0.2et · 自测】GB_H_SLAMTEST=1：每 6s 把巨像搬到 36.5（贴墙）并强制起一次砸地前摇，
        //   用来直接看「最大红环」到底有没有越过墙面
        if (System.Environment.GetEnvironmentVariable("GB_H_SLAMTEST") == "1"
            && phase == Phase.Chase && Time.time - slamTestAt > 6f)
        {
            slamTestAt = Time.time;
            Vector3 tp = new Vector3(36.5f, transform.position.y, 0f);
            transform.position = tp;
            if (nav != null && nav.isOnNavMesh) nav.nextPosition = tp;
            BeginSlamWindup();
            Debug.Log("[BEHEMOTH] 自测砸地：(36.5,0) 墙距 " + WallDist().ToString("F2"));
        }

        ClampToArena();

        if (Time.time - lastSummary >= SummaryEvery)
        {
            lastSummary = Time.time;
            Debug.Log("[BEHEMOTH] 冲锋 " + Charges + " 次 · 震荡 " + Slams + " 次 · 震荡命中 " + SlamHits
                + " 次 · 冲撞击退 " + ChargeKnockbacks + " 次"
                + " · 边界峰值 " + maxBound.ToString("F2") + "（上限 38.60）"
                + " · 实测墙距 " + WallDist().ToString("F2"));
        }
    }

    /// <summary>起手：停住、亮环、喙醒，0.55s 后才真正锁定目标点开始冲。</summary>
    void BeginChargeWindup(float dist)
    {
        StartGlow(chargeWindup);   // 【v0.2fh】冲锋前摇：本体亮 → 闪白
        phase = Phase.ChargeWindup;
        t = 0f;
        SetRing(true, 3.2f);
        SoundLibrary.PlayAt("SFX_Elem_Blast_Boom", transform.position, 0.35f);   // 低频预警（音量压小，不当成爆炸）
        Debug.Log("[BEHEMOTH] 冲锋起手（前摇 " + chargeWindup.ToString("F2") + "s）dist=" + dist.ToString("F1"));
    }

    void BeginCharge(float dist)
    {
        phase = Phase.Charge;
        t = 0f;
        hitPlayerThisCharge = false;
        Charges++;

        // 锁定起冲瞬间的玩家位置：玩家侧移就能躲（可躲，不是追踪）
        chargeStart = transform.position;
        // 【S3·B03 收尾】冲锋锁定点同样夹进场地内侧（贴墙冲锋不再顶着墙线跑）
        chargeTarget = EnemyMovement.ClampTarget(pl.position);
        chargeTarget.y = transform.position.y;
        // 【v0.2er · 自测】GB_H_CHARGETEST=1：把目标硬推到 30m 外（必然越界），
        //   用来证明越界拦截真的生效
        if (System.Environment.GetEnvironmentVariable("GB_H_CHARGETEST") == "1")
        {
            // 先把巨像搬到离东墙 4.6m 处（34），再把目标推到墙外 20m ⇒ 冲锋必然撞到边界
            Vector3 nearWall = new Vector3(38.2f, chargeStart.y, 0f);  // 贴墙（墙距 1.3m），验环收口 + 钳制
            transform.position = nearWall;
            if (nav != null && nav.isOnNavMesh) nav.Warp(nearWall);
            chargeStart = nearWall;
            chargeTarget = new Vector3(60f, nearWall.y, 0f);
            Debug.Log("[BEHEMOTH] 自测 GB_H_CHARGETEST：目标推到 " + chargeTarget.x.ToString("F1")
                + "," + chargeTarget.z.ToString("F1"));
        }

        if (mv != null)
        {
            float cur = nav != null ? nav.speed : 4f;
            // 【2026-10-27】前摇期间 roleSpeedMul == 0 → cur 也已接近 0，
            //   旧算式会把 chargeSpeed 算成 1.0 m/s（鼎文日志：冲锋 #124 速度 1.0 · 位移 0.70m）。
            //   优先用 Chase 阶段缓存的基础速度，其次才回退到当前 nav.speed。
            float baseSpd = cachedBaseSpeed > 1f ? cachedBaseSpeed : Mathf.Max(1f, cur);
            mv.roleSpeedMul = 1f;                           // 还原，供 EndCharge 后的行走
            chargeSpeed = Mathf.Max(1f, baseSpd * chargeSpeedMul);
            if (maxChargeSpeed > 0.1f) chargeSpeed = Mathf.Min(chargeSpeed, maxChargeSpeed);
            mv.enabled = false;
        }
        if (nav != null)
        {
            nav.enabled = true;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(chargeTarget, out hit, 2f, NavMesh.AllAreas))
                chargeTarget = hit.position;
            if (nav.isOnNavMesh)
            {
                // 冲刺期间取消缓加速：默认 acceleration 会把 11~13m/s 拉成一條长尾巴（实测只跑到 6.8m/s）
                if (!accelSaved) { origAccel = nav.acceleration; accelSaved = true; }
                nav.acceleration = 120f;
                // 冲锋时关掉人群避让：否则 80 只怪一挡，巨像会在原地“空冲”（b5b：59 次冲锋 0 次撞到）
                if (!avoidSaved) { origAvoid = nav.obstacleAvoidanceType; avoidSaved = true; }
                nav.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
                nav.speed = chargeSpeed;
                nav.SetDestination(chargeTarget);
            }
        }

        // 起冲也留 0.25s 红环，和震荡前摇同一语言
        SetRing(true, 1.2f);

        Debug.Log("[BEHEMOTH] 冲锋 #" + Charges + " dist=" + dist.ToString("F1") + " onNav=" + (nav != null && nav.isOnNavMesh)
            + " 速度 " + chargeSpeed.ToString("F1") + " 目标锁 (" + chargeTarget.x.ToString("F1")
            + "," + chargeTarget.z.ToString("F1") + ")");
    }

    /// <summary>【2026-10-27】在 Chase 阶段缓存基础移速（那时 roleSpeedMul = 1）。</summary>
    void CacheBaseSpeed()
    {
        if (nav == null || mv == null) return;
        if (cachedBaseSpeed >= 1f) return;
        if (nav.speed < 0.5f) return;
        cachedBaseSpeed = nav.speed / Mathf.Max(0.05f, mv.roleSpeedMul);
    }

    void BeginChargeRecover()
    {
        Debug.Log("[BEHEMOTH] 冲锋结束 位移=" + Vector3.Distance(transform.position, chargeStart).ToString("F2")
            + "m 剩余距离=" + Vector3.Distance(transform.position, pl.position).ToString("F2") + "m"
            + " 收招位置=(" + transform.position.x.ToString("F2") + "," + transform.position.z.ToString("F2") + ")"
            + " 边界峰值=" + maxBound.ToString("F2"));
        phase = Phase.ChargeRecover;
        t = 0f;
        EndCharge();
        SetRing(false, 0.8f);
    }

    /// <summary>交还控制权给 EnemyMovement（它每 0.15s 会重设 nav.speed）。</summary>
    void EndCharge()
    {
        if (nav != null && accelSaved) { nav.acceleration = origAccel; accelSaved = false; }
        if (nav != null && avoidSaved) { nav.obstacleAvoidanceType = origAvoid; avoidSaved = false; }
        if (mv != null && !mv.enabled) mv.enabled = true;
    }

    void BeginSlamWindup()
    {
        StartGlow(slamWindup);     // 【v0.2fh】砸地前摇：1.2s 完整渐变
        phase = Phase.SlamWindup;
        t = 0f;
        Slams++;
        SetRing(true, 0.8f);
    }

    void DoSlam(float distAtImpact)
    {
        bool hit = distAtImpact <= slamRadius;
        if (hit)
        {
            SlamHits++;
            if (ph != null) ph.takedamage(slamDamage);
            KnockPlayer(slamKnockback, 0.2f);
            SlamKnockbacks++;
        }

        // 落点特效复用现成爆炸（无头下不依赖粒子是否可用）
        FlameFx.PlayExplosion(transform.position + Vector3.up * 0.3f);

        Debug.Log("[BEHEMOTH] 震荡 #" + Slams + " 玩家距=" + distAtImpact.ToString("F2")
            + " 命中=" + (hit ? 1 : 0) + " 伤害=" + (hit ? slamDamage : 0)
            + " 半径=" + slamRadius.ToString("F1"));

        phase = Phase.SlamRecover;
        t = 0f;
        SetRing(false, 0.8f);
    }

    /// <summary>【2026-10-28】后摇破绽：受伤×vulnerableMul。只改自己，且退出时确认是自己改的才还原，
    ///   不踩 BossPhase 的处决窗口（那里是 ×2，优先级更高）。</summary>
    bool vulnApplied;
    void ApplyVulnerable(bool on)
    {
        if (self == null) return;
        if (on)
        {
            if (self.damageTakenMul > 1.01f) return;      // BossPhase 处决窗口已覆盖，不动
            self.damageTakenMul = vulnerableMul;
            vulnApplied = true;
        }
        else if (vulnApplied)
        {
            if (self.damageTakenMul < 1.01f) return;      // 已被别人改过
            self.damageTakenMul = 1f;
            vulnApplied = false;
        }
    }

    static int CountAliveBehemoths()
    {
        EnemyBehemothAI[] all = Object.FindObjectsOfType<EnemyBehemothAI>();
        int n = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null) continue;
            EnemyHealth h = all[i].GetComponent<EnemyHealth>();
            if (h == null || !h.isdead) n++;
        }
        return n;
    }

    void KnockPlayer(float distance, float duration)
    {
        if (pm == null && pl != null) pm = pl.GetComponent<PlayerMovement>();
        if (pm == null) return;
        Vector3 dir = pl.position - transform.position;
        dir.y = 0f;
        pm.ApplyKnockback(dir, distance, duration);
    }

    /// <summary>【2026-11-01】分裂出来的小巨像不画砸地光环（鼎文：分裂后脚下还有光环并漏光）。
    ///   由 EnemyHealth 在分裂时置 true。</summary>
    public bool suppressRing;

    /// <summary>供外部强制关环（分裂瞬间调用）。</summary>
    public void SetRingPublic(bool on) { SetRing(on, 1.2f); }

    void SetRing(bool on, float diameter)
    {
        // 【v0.2fh】红圈已删除：所有画环调用直接空转（方法保留，调用点不用改）
#pragma warning disable 0162   // 【S3·B17】下面是刻意保留的死代码（环万一回来），不是漏写
        if (true) return;
        if (suppressRing)
        {
            if (ring != null && ring.activeSelf) ring.SetActive(false);
            return;
        }
        if (ring == null) BuildRing();   // 【P4-11c】惰性创建（分裂剥离后仍能用）
        if (ring == null) return;
        if (ring.activeSelf != on) ring.SetActive(on);
        // Decal 环的网格半径是 1 ⇒ 缩放值 = 世界半径（旧cylinder 是直径，所以这里 ×0.5）
        if (on)
        {
            // 【v0.2es】环半径不许超出墙内可用空间：贴墙时冲锋预警环（1.6m）会铺到墙外虚空。
            //   砸地环另有「离墙 < 3.5m 不起震荡」的前置门槛，正常不会触发这里。
            float r = diameter * 0.5f;
            float allow = WallDist() - 0.6f;   // 【v0.2ew】留 0.6m 可见余量
            if (r > allow)
            {
                r = Mathf.Max(0.5f, allow);
                if (Time.time - ringClampLogAt > 2f)
                {
                    ringClampLogAt = Time.time;
                    Debug.Log("[BEHEMOTH] 环收到墙内：外半径 " + (diameter * 0.5f).ToString("F2")
                        + " -> " + r.ToString("F2") + "（墙距 " + WallDist().ToString("F2") + "）");
                }
            }
            ring.transform.localScale = new Vector3(r, 1f, r);
            if (r >= 1f && Time.time - ringDrawLogAt > 1f)
            {
                ringDrawLogAt = Time.time;
                Debug.Log("[环] 画环 半径=" + r.ToString("F2") + " 中心=(" + transform.position.x.ToString("F1")
                    + "," + transform.position.z.ToString("F1") + ") 墙距=" + WallDist().ToString("F2")
                    + " 余量=" + (WallDist() - r).ToString("F2"));
            }
        }
        // 【v0.2eo · 验收】满圈时打一次真实几何：外半径 / 内半径 / 带宽（都从 scale 反算，不是写死的漂亮数字）
        if (on && diameter >= slamRadius * 2f - 0.01f && Time.time - ringLogAt > 5f)
        {
            ringLogAt = Time.time;
            float outer = diameter * 0.5f;
            Debug.Log("[BEHEMOTH] 砸地环满圈：外半径 " + outer.ToString("F2") + "m · 内半径 "
                + (outer * SlamRingInnerRatio).ToString("F2") + "m · 带宽 "
                + (outer * (1f - SlamRingInnerRatio)).ToString("F2") + "m"
                + " · 墙距 " + WallDist().ToString("F2")
                + " · 环外缘距墙 " + (WallDist() - outer).ToString("F2") + "m" + (WallDist() - outer < 0f ? " 【越界】" : ""));
        }
    }

#pragma warning restore 0162
    void OnDestroy()
    {
        glowOn = false;
        if (glowBaseCaptured && self != null) self.SetBaseTint(glowBase);
        if (ring != null) Destroy(ring);
    }
}
