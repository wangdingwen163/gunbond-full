using UnityEngine;
using UnityEngine.AI;

/// <summary>【P4-2 · B3】「保持距离型」敌人的公共底子（术士 / 召唤者共用）。
///
/// 抽出来的原因：Caster 与 Summoner 的距离逻辑一模一样（9~12 / 12~15 只是参数不同），
///   复制两遍之后 B4/B5 还要再抄 —— 那是日后必炸的债。
///
/// 三个已经查证过的硬约束（别再改）：
///   1. 玩家**没有闪避/无敌帧** → 这类敌人的威胁必须"可走位躲 + 有可见前摇"
///   2. 相机固定不转 → 不存在背后偷袭；但贴太近会顶镜头 → hardMin 兜住
///   3. **后退在 NavMesh 上容易卡墙角** → 卡住 2s 就退化成直线追（有日志）
///
/// 子类只需要实现 Tick(dist)。
/// </summary>
public abstract class EnemyKeeperBase : MonoBehaviour
{
    [Header("距离带")]
    public float keepMin = 9f;      // 低于它：后退
    public float keepMax = 12f;     // 高于它：接近
    public float hardMin = 7f;      // 绝对下限（相机遮挡保护）

    protected NavMeshAgent nav;
    protected EnemyHealth self;
    protected PlayerHealth ph;
    protected Transform pl;

    float baseSpeed = 3.2f;
    float repath;
    float stuckT;
    Vector3 lastPos;
    protected bool fallbackChase;

    protected float Dist;           // 水平距离（每帧更新）
    protected float MinDist = 999f;
    bool settled;                   // 是否已首次进入自己的距离带（之后不再冲刺）
    /// <summary>已就位：第一次进入过自己的距离带（闩锁，不会因为玩家跑远而复位）。</summary>
    protected bool Settled { get { return settled; } }

    protected bool CanAct
    {
        get { return self != null && !self.isdead && ph != null && pl != null && !ph.ispd; }
    }

    protected virtual void Awake()
    {
        nav = GetComponent<NavMeshAgent>();
        self = GetComponent<EnemyHealth>();
        GameObject pgo = GameObject.FindGameObjectWithTag("Player");
        if (pgo != null) { pl = pgo.transform; ph = pgo.GetComponent<PlayerHealth>(); }
        if (nav != null) baseSpeed = nav.speed;
        lastPos = transform.position;
        OnAwake();
    }

    /// <summary>子类的初始化（建蓄力球 / 清计时器）。</summary>
    protected virtual void OnAwake() { }

    protected virtual float Speed()
    {
        EnemyKind k = self != null ? self.kind : EnemyKind.Bunny;
        float s = baseSpeed * BuffRuntime.Get(k).speedMul
                  * Mathf.Max(0.1f, EnemyMovement.difficultySpeedMul);
        if (self != null && self.frozen && !self.IsControlImmune)
        {
            float slow = Mathf.Max(BuffRuntime.Player.freezeSlow, self.frostSlowOverride);
            s *= Mathf.Max(0.2f, 1f - slow);
        }
        // 【P4-2 · B3】就位冲刺：还没到过自己的距离带之前跑 1.6x。
        //   否则一个从传送口出发的术士/召唤者要 8~10s 才进射程，整波 20~28s 全在赶路
        //   （实测：不加冲刺时它到波次末尾才开第一枪，召唤更是整场 0 次）
        if (!settled) s *= 1.6f;
        return s;
    }

    protected virtual void Update()
    {
        if (self == null || nav == null) return;

        if (!CanAct)
        {
            nav.enabled = false;
            return;
        }

        nav.enabled = true;
        nav.speed = Speed();

        Vector3 pp = transform.position;
        Vector3 tp = pl.position;
        Vector3 flat = new Vector3(tp.x - pp.x, 0f, tp.z - pp.z);
        Dist = flat.magnitude;
        if (Dist < MinDist) MinDist = Dist;
        if (!settled && Dist <= keepMax) settled = true;   // 就位：结束冲刺

        // ---- 卡住检测（后退最容易卡在墙根）----
        stuckT += Time.deltaTime;
        if (stuckT >= 2f)
        {
            float moved = (transform.position - lastPos).magnitude;
            if (moved < 0.3f && !fallbackChase)
            {
                fallbackChase = true;
                Debug.Log("[" + GetType().Name + "] 后退卡住（2s 只动了 " + moved.ToString("F2")
                    + "m）-> 退化为直线追");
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
        else if (Dist < keepMin) dest = pp - flat.normalized * 4f;
        else if (Dist > keepMax) dest = tp;
        else dest = pp + Vector3.Cross(Vector3.up, flat.normalized) * 3f;

        repath -= Time.deltaTime;
        if (repath <= 0f)
        {
            // ★ 必须在"已落在 NavMesh 上"时才 SetDestination，否则 Unity 每帧刷
            //   "SetDestination can only be called on an active agent placed on a NavMesh"
            if (nav.isOnNavMesh)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(dest, out hit, 4f, NavMesh.AllAreas)) dest = hit.position;
                if (nav.isOnNavMesh) nav.SetDestination(dest);
            }
            repath = 0.25f;
        }

        Tick(Dist);
    }

    /// <summary>子类的行为（开火 / 召唤）。Dist 已算好。</summary>
    protected abstract void Tick(float dist);
}
