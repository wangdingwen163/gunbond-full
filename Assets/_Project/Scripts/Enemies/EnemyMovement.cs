using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class EnemyMovement : MonoBehaviour
{
    private GameObject player;
    private NavMeshAgent nav;
    private EnemyHealth enemyHealth;
    private PlayerHealth myph;
    private float baseSpeed;
    private float cloneUnfrozenSpeed;
    private bool capturedCloneSpeed;
    private float repathTimer;
    private Vector3 lastDest;

    /// <summary>【P3-10】难度分档：敌人移速总乘区（由 `LevelDirector.ApplyDifficultyTier` 写）。
    ///   放在这里而不是 spawn 时改 nav.speed —— 因为 Awake 会把 nav.speed 抓成 baseSpeed，
    ///   之后再改会被 Update 覆盖掉。</summary>
    public static float difficultySpeedMul = 1f;

    /// <summary>【P4-2 · B4】行为原型的外挂移速倍率（Runner ×1.25 / Bulwark ×0.8 / 冲刺 ×2.2 / 硬直 0）。
    ///   只开这一个口子：难度乘区、冰冻减速、clone 分支一行都不动。</summary>
    [System.NonSerialized] public float roleSpeedMul = 1f;

    private void Awake()
    {
        player = GameObject.FindGameObjectWithTag("Player");
        nav = GetComponent<NavMeshAgent>();
        enemyHealth = GetComponent<EnemyHealth>();
        if (player != null)
            myph = player.GetComponent<PlayerHealth>();
        if (nav != null)
            baseSpeed = nav.speed;
    }

    /// <summary>【v0.2ev】所有敌人的边界钳制（与玩家同口径）。
    ///   真实问题：守卫长/精英/小兵都能走到 NavMesh 边缘（烘到 ±43），而墙内面只有 39.66,
    ///   「带红圈的巨像」（守卫长的巨像变体，variant=2，脚下 CaptainRing 半径 0.85m）
    ///   贴墙时整只站到墙外，红环自然跟着出去。之前只给巨像/突袭兵加了钳制，漏了通用敌人。
    ///   写 nav.nextPosition 而不是 transform：NavMeshAgent 有自己的内部更新会覆盖 transform。</summary>
    /// 【S3·B03f · 2026-11-26】38.2 → 39.0，**与 PlayerMovement.LIMIT 完全一致**。
    ///   实测（探针枚举场景碰撞体）：四面墙内面全部在 ±39.66，Boundary 碰撞体 ±39.50 —— 场地是正方形。
    ///   以前 38.2 vs 玩家 38.6 差 0.4m，怪追贴墙玩家时永远差半步，看着"贴不上墙"。
    public const float ArenaClamp = 39.0f;   // 【S3·B03】public：ArenaWallTelemetry 用同一条线
    float lastClampLog;

    /// <summary>【S3·B03】本局被「越界」推回的总次数（给贴墙探针一行汇总用，比 grep 日志可靠）。</summary>
    public static int ClampCount;

    /// <summary>寻路目标点统一往场地内缩这么多米（只是防浮点抖动的余量，**不是**让怪离墙 1.2m）。
    ///   历史：第一版写 1.2m 想让怪"散开"，结果真机变成「玩家能贴墙、怪却离墙 1.2m 摸不到你」
    ///   —— 手感明显不对（gh14 反馈）。现在只留 0.2m：怪能像玩家一样压到墙边，
    ///   同时目标点仍在钳制线内、不会每帧被 clamp 推回。</summary>
    public const float TargetInset = 0.1f;

    /// <summary>【S3·B03 收尾 · 2026-11-26】所有 AI 的 SetDestination 都必须过这里。
    ///   上一版只夹了 EnemyMovement 自己那条目标点，结果冲刺/冲锋这两条 AI 分支自己算目标点
    ///   （Runner 的 dashTarget、Behemoth 的 chargeTarget 直接取玩家坐标）⇒ 又冲回墙线，
    ///   真机日志里仍有 136 次 ±38.2。这里是唯一口径。</summary>
    public static Vector3 ClampTarget(Vector3 v)
    {
        float lim = ArenaClamp - TargetInset;
        v.x = Mathf.Clamp(v.x, -lim, lim);
        v.z = Mathf.Clamp(v.z, -lim, lim);
        return v;
    }

    void ClampToArena()
    {
        Vector3 p = transform.position;
        float cx = Mathf.Clamp(p.x, -ArenaClamp, ArenaClamp);
        float cz = Mathf.Clamp(p.z, -ArenaClamp, ArenaClamp);
        if (Mathf.Abs(cx - p.x) < 0.001f && Mathf.Abs(cz - p.z) < 0.001f) return;
        Vector3 np = new Vector3(cx, p.y, cz);
        transform.position = np;
        ClampCount++;
        if (nav != null && nav.enabled && nav.isOnNavMesh) nav.nextPosition = np;
        // 诊断：谁在被墙挡住（每只 3s 最多一条），用来验证「巨像队长」确实被拦
        if (Time.time - lastClampLog > 3f)
        {
            lastClampLog = Time.time;
            string nm = gameObject.name.Replace("(Clone)", "");
            Debug.Log("[越界拦截] " + nm + " (" + p.x.ToString("F1") + "," + p.z.ToString("F1")
                + ") -> (" + cx.ToString("F1") + "," + cz.ToString("F1") + ")");
        }
    }

    void Update()
    {
        if (myph == null || enemyHealth == null || nav == null)
            return;

        ClampToArena();

        if (enemyHealth.isdead == false && !myph.ispd)
        {
            nav.enabled = true;
            nav.speed = CurrentSpeed();

            // 【P2.5-⑪】目标点钳到最近可站立点：玩家走进 NavMesh 覆盖之外/空洞时，
            // 敌人原本会集体 CALC_FAIL 冻结。先 SamplePosition 兜底。
            Vector3 target = player.transform.position;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(target, out hit, 4f, NavMesh.AllAreas))
                target = hit.position;

            // 【S3·B03 2026-11-26】真凶在这 —— 原来目标点直接取玩家坐标，只做了 NavMesh 采样。
            //   竞技场地面比「可站立矩形」大（钳制线 38.2 是代码里的隐形边界，NavMesh 不知道它），
            //   玩家一站到墙边，目标点就落在墙线上 ⇒ 一群怪笔直撞墙、被 ClampToArena 每帧推回，
            //   于是排成一条线（真机日志里 93 次拦截、坐标恒为 ±38.2）。
            //   把目标点先夹进场地内侧 1.2m，寻路就会自然绕/散开，而不是压线。
            target = ClampTarget(target);

            // 【P2.5-⑪】节流：不再每帧 SetDestination
            // （每帧重算 -> pathPending -> remainingDistance = Infinity，且每帧重算路径）
            repathTimer -= Time.deltaTime;
            if (repathTimer <= 0f || (target - lastDest).sqrMagnitude > 0.25f)
            {
                nav.SetDestination(target);
                lastDest = target;
                repathTimer = 0.15f;
            }
        }
        else
            nav.enabled = false;
    }

    float CurrentSpeed()
    {
        float speed;
        if (!enemyHealth.isClone)
        {
            speed = baseSpeed * BuffRuntime.Get(enemyHealth.kind).speedMul
                    * Mathf.Max(0.1f, difficultySpeedMul);   // 【P3-10】难度分档
        }
        else
        {
            if (!capturedCloneSpeed)
            {
                cloneUnfrozenSpeed = nav.speed / Mathf.Max(0.1f, difficultySpeedMul);   // 【P3-10】先除回基准，避免二次乘
                float freeze = BuffRuntime.Player.freezeSlow;
                if (enemyHealth.frozen && freeze > 0.001f && freeze < 0.999f)
                    cloneUnfrozenSpeed /= (1f - freeze);
                capturedCloneSpeed = true;
            }
            speed = cloneUnfrozenSpeed * Mathf.Max(0.1f, difficultySpeedMul);   // 【P3-10】
        }

        if (enemyHealth.frozen && !enemyHealth.IsControlImmune)   // 【P3-14】象免疫控制
        {
            // 【P2-C1】武器触发的冻结（frostSlowOverride）与全局强化取较强的那个
            float slow = Mathf.Max(BuffRuntime.Player.freezeSlow, enemyHealth.frostSlowOverride);
            speed *= Mathf.Max(0.2f, 1f - slow);
        }

        return speed * Mathf.Max(0f, roleSpeedMul);
    }
}
