using UnityEngine;

/// <summary>【P4-2 · B2】按 `EnemyRoleTag` 把行为组件挂到敌人身上。
///
/// 挂载点选在 `EnemyHealth.Start()`（Unity 生命周期）而不是某个 Spawn()：
///   —— 这是 P4-9 那两天踩出来的教训：`EnemySpawner.Spawn()` 是死代码
///   （LevelDirector 开局把 spawner 全 enabled=false，自己 Instantiate），
///   任何"挂在刷怪函数里"的钩子都可能在别的路径上被绕过。
///
/// B2 只接 Caster；Runner / Bulwark / Behemoth 分别在 B4 / B4 / B5 填。
/// </summary>
public static class EnemyRoleBehavior
{
    public static void Install(GameObject go)
    {
        if (go == null) return;
        EnemyRoleTag tag = go.GetComponent<EnemyRoleTag>();
        if (tag == null) return;

        switch (tag.role)
        {
            case EnemyRole.Caster:
                // 术士不贴脸：关掉追人 + 咬人，换成"保持距离 + 抛弹"
                EnemyMovement mv = go.GetComponent<EnemyMovement>();
                if (mv != null) mv.enabled = false;
                EnemyAttack at = go.GetComponent<EnemyAttack>();
                if (at != null) at.enabled = false;
                if (go.GetComponent<EnemyCasterAI>() == null)
                {
                    go.AddComponent<EnemyCasterAI>();
                    if (!installed[(int)EnemyRole.Caster])
                    {
                        installed[(int)EnemyRole.Caster] = true;
                        Debug.Log("[ROLE-BEHAVIOR] " + go.name + " role=Caster（已关 EnemyMovement/EnemyAttack，挂 EnemyCasterAI）");
                    }
                }
                break;

            case EnemyRole.Summoner:
                // 召唤者同样不贴脸：关掉追人 + 咬人，换成"保持距离 + 从波次预算里拉人"
                EnemyMovement mv2 = go.GetComponent<EnemyMovement>();
                if (mv2 != null) mv2.enabled = false;
                EnemyAttack at2 = go.GetComponent<EnemyAttack>();
                if (at2 != null) at2.enabled = false;
                if (go.GetComponent<EnemySummonerAI>() == null)
                {
                    go.AddComponent<EnemySummonerAI>();
                    if (!installed[(int)EnemyRole.Summoner])
                    {
                        installed[(int)EnemyRole.Summoner] = true;
                        Debug.Log("[ROLE-BEHAVIOR] " + go.name + " role=Summoner（已关 EnemyMovement/EnemyAttack，挂 EnemySummonerAI）");
                    }
                }
                break;

            case EnemyRole.Runner:
                // 突袭兵：保持追人/咬人，只加"追到 8m 冲刺"的状态机 + ×1.25 移速
                {
                    EnemyMovement mv3 = go.GetComponent<EnemyMovement>();
                    if (mv3 != null) mv3.roleSpeedMul = 1.25f;
                    if (go.GetComponent<EnemyRunnerAI>() == null)
                    {
                        go.AddComponent<EnemyRunnerAI>();
                        if (!installed[(int)EnemyRole.Runner])
                        {
                            installed[(int)EnemyRole.Runner] = true;
                            Debug.Log("[ROLE-BEHAVIOR] " + go.name + " role=Runner（移速 ×1.25，挂 EnemyRunnerAI：8m 蓄力→冲刺→硬直）");
                        }
                    }
                }
                break;

            case EnemyRole.Bulwark:
                // 盾兵：慢（×0.8）+ 正面 ±60° 减伤 45%（绕后 / 爆炸不受影响）
                // 【2026-10-27 · P1】鼎文实测：70°/60% 在 L3 变成「近乎正面全免」
                //   （单只盾兵一段里挡下 24 发）→ 收回到 60°/45%：仍能触发（不像 45° 时代那样 0 次），但不致于卡死火力。
                {
                    EnemyMovement mv4 = go.GetComponent<EnemyMovement>();
                    if (mv4 != null) mv4.roleSpeedMul = 0.8f;
                    EnemyHealth hp4 = go.GetComponent<EnemyHealth>();
                    if (hp4 != null)
                    {
                        hp4.frontShield = true;
                        hp4.frontShieldArc = 60f;        // 显式写，防场景/预制体烘了旧值
                        hp4.frontShieldReduction = 0.45f; // 显式写，同上
                    }
                    if (!installed[(int)EnemyRole.Bulwark])
                    {
                        installed[(int)EnemyRole.Bulwark] = true;
                        Debug.Log("[ROLE-BEHAVIOR] " + go.name + " role=Bulwark（移速 ×0.8，frontShield=±60° 减 45%）");
                    }
                }
                break;

            case EnemyRole.Behemoth:
                // 巨像：8m 起手 0.55s → 冲锋 0.7s（撞到击退 0.8m）→ **后摇 1.3s（受伤×1.25）** → 冷却 5s
                //   + 2.5m 落地震荡（AoE r3.5 / 20 伤 / 1.2s 前摇）
                //   【2026-10-28 · 方案A】全部显式写值：预制体/场景烘过的旧值（0.8/3/1.2/9.5）会被这里盖掉
                {
                    EnemyMovement mv5 = go.GetComponent<EnemyMovement>();
                    if (mv5 != null) mv5.roleSpeedMul = 0.9f;
                    EnemyBehemothAI b5 = go.GetComponent<EnemyBehemothAI>();
                    if (b5 == null) b5 = go.AddComponent<EnemyBehemothAI>();
                    if (b5 != null)
                    {
                        b5.chargeTrigger = 9.5f;
                        b5.chargeWindup = 0.55f;
                        b5.chargeRecover = 1.3f;
                        b5.chargeCooldown = 5f;
                        b5.chargeKnockback = 0.8f;
                        b5.vulnerableMul = 1.25f;
                        b5.crowdThreshold = 3;
                        b5.crowdCooldownMul = 1.5f;
                    }
                    if (!installed[(int)EnemyRole.Behemoth])
                    {
                        installed[(int)EnemyRole.Behemoth] = true;
                        Debug.Log("[ROLE-BEHAVIOR] " + go.name + " role=Behemoth（8m 起手 0.55s → 冲锋 → 后摇 1.3s 受伤×1.25 → 冷却 5s）");
                    }
                }
                break;

            default:
                break;
        }

    }

    static readonly bool[] installed = new bool[6];
}
