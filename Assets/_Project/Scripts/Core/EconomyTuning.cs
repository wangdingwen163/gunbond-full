using UnityEngine;

/// <summary>【M15 · 2026-11-27】材料经济数值的**唯一真源**。
///
/// 为什么要有这个文件：这几个数原来散在四处 —— `LevelDirector.waveSupply/supplyPerEnemy`（场景序列化，
/// 改 C# 默认值无效）、`EnemyHealth` 里硬编码的 0.35、`UpgradeManager.fusionCost`（组件序列化）、
/// `FamineGuard.recoverMat`（组件序列化）。改一处漏三处，而且没法 A/B。
///
/// 现在全部收在这里，由各持有者在 **Awake/Start** 里覆盖自己的序列化字段，
/// 并在开局打一行 `[ECON]` 自证（结算页底部也会显示）。
///
/// 【档位 · 已验收】鼎文 2026-11-27 **21:22 试玩通过：「这次感觉料刚好」**。
///   验收局（GL 榴弹枪）：572.5s 通关 · peak 69 · 补给 69 · 消耗 432 · 最紧 2 · 枯竭 1 次（末尾脱险）。
///   材料曲线在 36~68 之间锯齿波动，末尾自然跌破 20 触发求生 —— 这就是目标手感。
///   附带收获：GL 单局耗 432 vs AR 189，**枪的选择本身成了材料决策**（别为这点再调数值）。
///
/// 【档位】鼎文 2026-11-27 拍板 **B 档（主推）** → 当日 20:23 又拍板 **「重」**：
///   实测一局「总补给 209 > 总耗 181.8、最紧 22、见底 0 次」= 完全不缺料（不是熟练度问题），
///   所以 Standard 改成重档；旧 B 档数值保留为 `GB_ECON=light`（别名 b），方便 A/B 对比。
/// </summary>
public static class EconomyTuning
{
    public enum Tier { Loose = 0, Standard = 1, Tight = 2 }

    /// <summary>当前生效档位（默认 Standard = B 档）。可用 `GB_ECON=loose|standard|tight` 覆盖。</summary>
    public static Tier Current = ReadEnv();

    // ---- Standard = 重档（2026-11-27 鼎文选「重」）----
    /// <summary>击杀回料（原 0.35 → B 0.25 → 重 0.15）。</summary>
    public static decimal KillMaterial = 0.15m;
    /// <summary>每波最少补给（原 10 → B 6 → 重 5 → 重2 3）。</summary>
    public static int WaveSupplyMin = 3;
    /// <summary>每波补给 = max(最少, 怪数 × 本值)（原 1.0 → B 0.6 → 重 0.45 → 重2 0.18）。
    ///   ⚠️【2026-11-27 第三刀】关键认知：**每波开场补给就是保险丝** ——
    ///   实测 15 波补给合计 157 ≈ 全程消耗 189，波波把低谷填平，所以前两刀（0.6 / 0.45）
    ///   玩家都「完全不觉得紧」。要让材料真的往下走，补给必须明显小于波内消耗（砍到 ~1/3）。</summary>
    public static float SupplyPerEnemy = 0.18f;
    /// <summary>融合价（原 35 → B 40 → 重 50）。</summary>
    public static int FusionCost = 50;
    /// <summary>枯竭逃生线：料回到这么多才算脱险（原 18）。</summary>
    public static float RecoverMat = 20f;

    /// <summary>true = 用旧 B 档（轻）数值，仍叫 Standard 档位，避免动枚举值影响结算配色。</summary>
    static bool lightAlias;

    public static bool IsLight { get { return lightAlias; } }

    static Tier ReadEnv()
    {
        string e = System.Environment.GetEnvironmentVariable("GB_ECON");
        if (string.IsNullOrEmpty(e)) return Tier.Standard;
        e = e.Trim().ToLowerInvariant();
        if (e == "loose" || e == "a") return Tier.Loose;
        if (e == "tight" || e == "c") return Tier.Tight;
        if (e == "light" || e == "b") { lightAlias = true; return Tier.Standard; }   // 旧 B 档（对比用）
        return Tier.Standard;
    }

    /// <summary>把档位写进上面五个数（Awake/Start 调一次即可）。</summary>
    public static void ApplyTier()
    {
        switch (Current)
        {
            case Tier.Loose:      // A 档：只砍 20%
                KillMaterial = 0.35m; WaveSupplyMin = 8;  SupplyPerEnemy = 0.8f; FusionCost = 35; RecoverMat = 18f;
                break;
            case Tier.Tight:      // C 档：比 Standard 还紧一点
                KillMaterial = 0.12m; WaveSupplyMin = 3;  SupplyPerEnemy = 0.15f; FusionCost = 55; RecoverMat = 22f;
                break;
            default:              // Standard：重档（默认）｜light 别名 = 旧 B 档
                if (lightAlias)
                {
                    KillMaterial = 0.25m; WaveSupplyMin = 6; SupplyPerEnemy = 0.6f; FusionCost = 40; RecoverMat = 20f;
                }
                else
                {
                    KillMaterial = 0.15m; WaveSupplyMin = 3; SupplyPerEnemy = 0.18f; FusionCost = 50; RecoverMat = 20f;
                }
                break;
        }
    }

    public static string Tag
    {
        get
        {
            return "[ECON] 档位=" + (Current == Tier.Standard ? (lightAlias ? "Standard/轻(旧B)" : "Standard/重") : Current.ToString())
                 + " 击杀回料=" + KillMaterial.ToString("0.00")
                 + " 波补给=max(" + WaveSupplyMin + ", 怪×" + SupplyPerEnemy.ToString("0.##") + ")"
                 + " 融合价=" + FusionCost
                 + " 脱险线=" + RecoverMat.ToString("0");
        }
    }
}
