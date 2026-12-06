using UnityEngine;

/// <summary>【P4-2 · B6】守卫长：每关最后一波的压轴怪（不切 Boss 相位，跟小兵一起出）。
/// 三个变体共用本骨架，各只差 1 个机制，50% 血触发：
///   0 盾兵队长：移速 ×1.4，正面减伤 60% → 40%
///   1 术士长  ：抛弹改三连发，间隔 3.2s → 2.4s
///   2 巨像长  ：震荡前摇 1.2s → 0.85s，同时召 2 只 Minion
///
/// 视觉（【v0.2fh4 · 鼎文选 B】）：**地面红环彻底删除**。
///   `CaptainRing` 就是「改了三天」的那个红圈 —— RINGID 探针实测：
///   直径 2.32m / 色 (0.95, 0.22, 0.18) / 常驻跟着怪走。
///   地面画圈在「1.2m 矮墙 + 俯视相机」下必然越界，所以不画了。
///   替代 = **本体常驻淡红**：走 EnemyHealth.SetBaseTint（MaterialPropertyBlock），
///   不改任何材质资源文件；分裂克隆体（suppressRing）不上红。
/// </summary>
public class EnemyCaptain : MonoBehaviour
{
    public int variant;       // 0 shield / 1 caster / 2 golem
    public static int Spawned, Phased;

    bool phased;
    EnemyHealth hp;
    EnemyMovement mv;

    /// <summary>【v0.2cu】分裂出来的克隆体不是队长：不画标记、也不上红。</summary>
    public bool suppressRing;

    Color glowTint;

    void Start()
    {
        Spawned++;
        hp = GetComponent<EnemyHealth>();
        mv = GetComponent<EnemyMovement>();
        StartCoroutine(ApplyCaptainGlow());
        Debug.Log("[CAPTAIN] 登场 变体=" + VariantName() + " hp=" + (hp != null ? hp.starth : 0)
            + " scale=" + transform.localScale.x.ToString("F2")
            + " 标记=本体淡红" + (suppressRing ? "（克隆体跳过）" : ""));
    }

    string VariantName()
    {
        return variant == 0 ? "盾兵队长" : variant == 1 ? "术士长" : "巨像长";
    }

    /// <summary>等 EnemyHealth.Start 按 kind 定完基色，再把基色往红里拉。
    /// 为什么要等一帧：EnemyHealth.Start 里 ApplyBaseTintFromKind() 会覆盖 baseTint。</summary>
    System.Collections.IEnumerator ApplyCaptainGlow()
    {
        yield return null;
        if (hp == null || hp.isdead || suppressRing) yield break;

        // 【v0.2fk · 鼎文实测】0.55 太淡：「巨像长」原基色 (0.94,0.97,1.00) 混出来是 (0.97,0.65,0.60)
        //   只是淡粉，玩家根本看不出它和普通巨像的区别。→ 提到 0.85、颜色压深。
        //   实测目标：巨像长 ≈ (0.99,0.33,0.24)、盾兵队长 ≈ (0.99,0.31,0.24) —— 明显橙红。
        Color from = hp.baseTint;
        glowTint = Color.Lerp(from, new Color(1f, 0.22f, 0.10f), 0.85f);
        hp.SetBaseTint(glowTint);
        Debug.Log("[CAPTAIN·标记] " + name + " 本体淡红 " + glowTint.ToString("F2")
            + "（原基色 " + from.ToString("F2") + "）");
    }

    void Update()
    {
        if (phased || hp == null || hp.isdead) return;
        if (hp.HpRatio > 0.5f) return;
        phased = true;
        Phased++;
        ActivatePhase();
    }

    void ActivatePhase()
    {
        if (variant == 0)
        {
            if (mv != null) mv.roleSpeedMul = 1.4f;
            if (hp != null) hp.frontShieldReduction = 0.4f;
        }
        else if (variant == 1)
        {
            var c = GetComponent<EnemyCasterAI>();
            if (c != null) { c.fireInterval = 2.4f; c.burstCount = 3; }
        }
        else
        {
            var b = GetComponent<EnemyBehemothAI>();
            if (b != null) b.slamWindup = 0.85f;
            if (LevelDirector.instance != null)
                LevelDirector.instance.SpawnExtraMinions(transform.position, 2);
        }

        // 【v0.2fh4】替代原来「环放大 15%」的阶段提示：本体再红一档
        if (hp != null && !suppressRing && !hp.isdead)
        {
            glowTint = Color.Lerp(glowTint, new Color(1f, 0.10f, 0.04f), 0.55f);
            hp.SetBaseTint(glowTint);
            Debug.Log("[CAPTAIN·标记] " + VariantName() + " 阶段2 加深 → " + glowTint.ToString("F2"));
        }

        Debug.Log("[CAPTAIN] 阶段2 " + VariantName() + " hp=" + hp.starth + "/" + hp.maxHp
            + " 机制=" + (variant == 0 ? "移速×1.4/盾60→40" : variant == 1 ? "三连发/2.4s" : "前摇0.85s/召2只"));
    }
}
