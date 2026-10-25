using UnityEngine;
using UnityEngine.AI;

/// <summary>【P4-2 · B2】术士行为：**保持 9~12m + 每 3.2s 抛一发可躲的慢弹**。
///
/// 为什么要有它（针对"每波一样"的根因）：
///   现在所有敌人都在往玩家身上挤，威胁只有一个方向、一个距离。
///   术士**不追**，它维持距离 → 屏幕上同时出现"脚下近战圈"和"10m 外在蓄力的术士"，
///   玩家第一次必须在「先活下来」和「先拆威胁源」之间做**目标优先级**决策。
///
/// 三个硬约束（都是前面查证过的）：
///   1. 玩家没有闪避/无敌帧 → 只靠保持距离 + 慢弹（0.9s 飞行）+ 0.5s 蓄力可见
///   2. 相机固定不转 → 不存在背后偷袭；但贴太近会顶镜头，所以有 hardMin 7m
///   3. 后退在 NavMesh 上容易卡墙角 → 卡住 2s 就退化成直线追（有日志）
///
/// 由 EnemyRoleBehavior.Install() 在 EnemyHealth.Start() 里挂上，
///   并同时 `enabled=false` 掉 EnemyMovement / EnemyAttack（不走贴脸咬）。
/// </summary>
public class EnemyCasterAI : MonoBehaviour
{
    [Header("距离带")]
    public float keepMin = 9f;      // 低于它：后退
    public float keepMax = 12f;     // 高于它：接近
    public float hardMin = 7f;      // 绝对下限（相机遮挡保护）
    public float fireRange = 15f;   // 超出这个距离不浪费弹

    [Header("射击")]
    public float fireInterval = 3.2f;
    [Tooltip("进场后多久打出第一发。必须短：20 血的术士 0.8s 就被打死，首发太晚等于从没开过火。")]
    public float firstShotDelay = 1.0f;
    public float windup = 0.5f;     // 蓄力可见时长（可躲的前提）
    public float boltFlight = 0.9f;
    public int boltDamage = 8;
    public float boltRadius = 1.2f;

    NavMeshAgent nav;
    EnemyHealth self;
    PlayerHealth ph;
    Transform pl;
    GameObject charge;
    float baseSpeed = 3.2f;
    float repath, castT, stuckT, lastLogT;
    Vector3 lastPos;
    float minDist = 999f;
    int shots;
    bool closeLogged, fallbackChase;

    void Awake()
    {
        nav = GetComponent<NavMeshAgent>();
        self = GetComponent<EnemyHealth>();
        GameObject pgo = GameObject.FindGameObjectWithTag("Player");
        if (pgo != null) { pl = pgo.transform; ph = pgo.GetComponent<PlayerHealth>(); }
        if (nav != null) baseSpeed = nav.speed;
        lastPos = transform.position;
        BuildCharge();
        // 预充能：进场即"法术已备好"，firstShotDelay 秒后打出第一发
        castT = Mathf.Max(0f, fireInterval - Mathf.Max(0.2f, firstShotDelay));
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
            if (sh != null) sharedMat = new Material(sh);
        }
        if (sharedMat != null)
        {
            Color c = new Color(0.85f, 0.70f, 1f, 1f);
            if (sharedMat.HasProperty("_Color")) sharedMat.color = c;
            if (sharedMat.HasProperty("_TintColor")) sharedMat.SetColor("_TintColor", c);
        }
        return sharedMat;
    }

    /// <summary>蓄力球：只在 windup 那 0.5s 亮起来（这是"可躲"的唯一提示）。</summary>
    void BuildCharge()
    {
        charge = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        charge.name = "CasterCharge";
        Collider c0 = charge.GetComponent<Collider>();
        if (c0 != null) Destroy(c0);
        charge.transform.SetParent(transform, false);
        charge.transform.localPosition = new Vector3(0f, 1.15f, 0.35f);
        charge.transform.localScale = Vector3.one * 0.15f;

        Renderer r = charge.GetComponent<Renderer>();
        Material m = Mat();
        if (r != null)
        {
            if (m != null) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        charge.SetActive(false);
    }

    float Speed()
    {
        EnemyKind k = self != null ? self.kind : EnemyKind.Bunny;
        float s = baseSpeed * BuffRuntime.Get(k).speedMul
                  * Mathf.Max(0.1f, EnemyMovement.difficultySpeedMul);
        if (self != null && self.frozen && !self.IsControlImmune)
        {
            float slow = Mathf.Max(BuffRuntime.Player.freezeSlow, self.frostSlowOverride);
            s *= Mathf.Max(0.2f, 1f - slow);
        }
        return s;
    }

    void Update()
    {
        if (self == null || ph == null || pl == null || nav == null) return;

        if (self.isdead || ph.ispd)
        {
            nav.enabled = false;
            if (charge != null) charge.SetActive(false);
            return;
        }

        nav.enabled = true;
        nav.speed = Speed();

        Vector3 pp = transform.position;
        Vector3 tp = pl.position;
        Vector3 flat = new Vector3(tp.x - pp.x, 0f, tp.z - pp.z);
        float dist = flat.magnitude;

        // ---- 自证：最近距离 / 是否被贴近 ----
        if (dist < minDist) minDist = dist;
        if (dist < 6f && !closeLogged)
        {
            closeLogged = true;
            Debug.Log("[CASTER] 被贴近 dist=" + dist.ToString("F1") + "（设计下限 9m / 硬下限 7m）");
        }

        // ---- 卡住检测：NavMesh 后退容易卡墙角 ----
        stuckT += Time.deltaTime;
        if (stuckT >= 2f)
        {
            float moved = (transform.position - lastPos).magnitude;
            if (moved < 0.3f && !fallbackChase)
            {
                fallbackChase = true;
                Debug.Log("[CASTER] 后退卡住（2s 只动了 " + moved.ToString("F2") + "m）-> 退化为直线追");
            }
            else if (moved > 0.5f && fallbackChase)
            {
                fallbackChase = false;
            }
            lastPos = transform.position;
            stuckT = 0f;
        }

        // ---- 目标点：后退 / 接近 / 侧移 ----
        Vector3 dest;
        if (fallbackChase) dest = tp;
        else if (dist < keepMin) dest = pp - flat.normalized * 4f;              // 后退
        else if (dist > keepMax) dest = tp;                                     // 接近
        else dest = pp + Vector3.Cross(Vector3.up, flat.normalized) * 3f;       // 侧移绕圈

        repath -= Time.deltaTime;
        if (repath <= 0f)
        {
            // ★ 必须在"已落在 NavMesh 上"时才 SetDestination，否则 Unity 每帧刷
            //   "SetDestination can only be called on an active agent that has been placed on a NavMesh"
            //   （出生点起始帧尚未贴合导航网格）
            if (nav.isOnNavMesh)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(dest, out hit, 4f, NavMesh.AllAreas)) dest = hit.position;
                if (nav.isOnNavMesh) nav.SetDestination(dest);
            }
            repath = 0.25f;
        }

        // ---- 蓄力 + 开火 ----
        castT += Time.deltaTime;
        float chargeStart = fireInterval - windup;
        bool charging = castT >= chargeStart;
        if (charge != null)
        {
            if (charge.activeSelf != (charging && !fallbackChase)) charge.SetActive(charging && !fallbackChase);
            if (charging && !fallbackChase)
            {
                float k = Mathf.Clamp01((castT - chargeStart) / Mathf.Max(0.01f, windup));
                charge.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 0.45f, k);
            }
        }

        if (castT >= fireInterval)
        {
            castT = 0f;
            if (dist <= fireRange && !fallbackChase) Fire(dist);
        }
    }

    void Fire(float dist)
    {
        shots++;
        Vector3 from = transform.position + Vector3.up * 1.15f;
        Vector3 to = pl.position + Vector3.up * 0.55f;
        EnemyBolt.Launch(from, to, boltDamage, boltRadius, boltFlight);
        Debug.Log("[CASTER] 射击 #" + shots + " dist=" + dist.ToString("F1")
            + " flight=" + boltFlight.ToString("F2") + "s dmg=" + boltDamage);
    }

    void OnDestroy()
    {
        if (charge != null) Destroy(charge);
    }
}
