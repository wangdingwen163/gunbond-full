using UnityEngine;

/// <summary>【P4-3】真 Boss 三阶段骨架：按血量比例 50% / 25% 切阶段。
/// 本步（第 1 步）只做「血量 + 阶段机 + 日志 + 血条分段」，行为留给第 2 步：
///   阶段1 普通（现有 Golem 冲锋+震荡）→ 阶段2 狂暴 → 阶段3 处决窗口。
/// 为什么单独一个组件：守卫长（EnemyCaptain）已经占用了"变体+50%一次"的语义，
/// Boss 是两个门槛、且以后要挂演出，分开更安全。
/// </summary>
public class BossPhase : MonoBehaviour
{
    [Tooltip("阶段2 门槛（血量比例）")]
    public float phase2At = 0.5f;
    [Tooltip("阶段3 门槛")]
    public float phase3At = 0.25f;

    public int phase = 1;

    public static int Spawned, Reached2, Reached3;

    EnemyHealth hp;
    EnemyMovement mv;

    void Start()
    {
        Spawned++;
        hp = GetComponent<EnemyHealth>();
        mv = GetComponent<EnemyMovement>();
        Debug.Log("[BOSS] 登场 hp=" + (hp != null ? hp.starth : 0) + " 阶段1");
    }

    void Update()
    {
        if (hp == null || hp.isdead) return;
        float r = hp.HpRatio;

        if (phase == 1 && r <= phase2At)
        {
            phase = 2;
            Reached2++;
            OnPhase(2);
        }
        else if (phase == 2 && r <= phase3At)
        {
            phase = 3;
            Reached3++;
            OnPhase(3);
        }
    }

    void OnPhase(int p)
    {
        if (p == 2 && mv != null) mv.roleSpeedMul = 1.2f;   // 狂暴：先只加移速，行为第 2 步接
        Debug.Log("[BOSS] 阶段" + p + " hp=" + hp.starth + "/" + hp.maxHp
            + (p == 2 ? " · 狂暴（移速 ×1.2）" : " · 处决窗口（第 2 步接演出）"));
    }
}
