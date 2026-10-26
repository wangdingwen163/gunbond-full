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

    void Update()
    {
        if (myph == null || enemyHealth == null || nav == null)
            return;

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
