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

            default:
                break;   // 其余原型暂时完全保持原行为（B4~B5 逐个接）
        }

    }

    static readonly bool[] installed = new bool[6];
}
