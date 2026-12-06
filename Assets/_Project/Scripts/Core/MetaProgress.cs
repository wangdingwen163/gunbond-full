using UnityEngine;

/// <summary>【P4-5a · 2026-11-01】局外进度：残响 + 统计。
///
/// 设计铁律（见 _记录\P4-5_元进度_设计骨架_20261031.md）：
///   **元进度只解锁「选择权」，不买「强度」** —— 否则会把 P4-6 的调平衡线抹平。
///
/// 残响公式（骨架示例，先用真实一局标定，再改数）：
///   层数 × 40 + 击杀 × 0.5 + (通关 ? 120 : 0)，每局上限 400（防挂机刷低层）
/// </summary>
public static class MetaProgress
{
    // 【2026-11-13 · 第 1 批】封顶拆两段：打深 / 打干净各自封顶，不再互相挤占。
    //   旧版单一 EchoCap 400 的问题：全清 5 层 233 杀 = 200 + 117 + 120 = 437 → 被削到 400，
    //   也就是「打得越完美，被砍得越多」。现在 200 + 150 + 120 = 470 才是真正上限。
    public const int LevelEchoCap = 200;    // 层数部分（5 层 × 40）
    public const int KillEchoCap = 150;     // 击杀部分（300 杀 × 0.5）
    public const int GlobalEchoCap = 800;   // 保险丝（含难度加成后的绝对上限）

    /// <summary>【2026-11-13】难度系数：保守 1.00 / 中 1.25 / 激进 1.55。
    ///   旧版残响公式不含难度 ⇒ 选难只是加压不给回报，两个难度节点（共 1200 残响）在最优策略里永远排最后。
    ///   加系数后：难度从「惩罚」变成「挑战换收益」。</summary>
    public static readonly float[] TierEchoMul = { 1.00f, 1.25f, 1.55f };

    public static float MulOf(int tier)
    {
        int i = tier < 0 ? 0 : (tier >= TierEchoMul.Length ? TierEchoMul.Length - 1 : tier);
        return TierEchoMul[i];
    }
    public const int LevelSlots = 5;
    public const int RecentSlots = 5;

    public static int ComputeEcho(bool win, int level, int kills, int tier = 0)
    {
        int lv = Mathf.Min(Mathf.RoundToInt(Mathf.Max(0, level) * 40f), LevelEchoCap);
        int kl = Mathf.Min(Mathf.RoundToInt(Mathf.Max(0, kills) * 0.5f), KillEchoCap);
        int v = Mathf.RoundToInt((lv + kl) * MulOf(tier)) + (win ? 120 : 0);
        return Mathf.Clamp(v, 0, GlobalEchoCap);
    }

    /// <summary>一局结束时调用一次（含死亡与通关）。返回本局残响。</summary>
    public static int OnRunEnd(bool win, int level, int kills, float seconds, int tier = 0)
    {
        var d = SaveSystem.Data;
        SaveSystem.EnsureMetaDefaults(d);

        int echo = ComputeEcho(win, level, kills, tier);
        d.echo += echo;
        // 【M4 · 成就】累计残响 + 连败计数（通关清零）
        d.echoTotalLifetime += Mathf.Max(0, echo);
        d.consecutiveLosses = win ? 0 : d.consecutiveLosses + 1;
        d.totalRuns += 1;
        // 【v0.2gh8 · P3】击杀已由 GameManager.NotifyKill 逐只累加，这里再加一次会翻倍
        //   （实测 3 局 533 杀 → 存档 +1066）。
        if (win) d.totalWins += 1;
        d.bestLevel = Mathf.Max(d.bestLevel, Mathf.Clamp(level, 0, LevelSlots));
        d.bestScore = Mathf.Max(d.bestScore, Mathf.Max(0, kills) * 10);
        if (level >= 1 && level <= LevelSlots) d.runsAtLevel[level - 1] += 1;

        // 最近 5 局：新的放最前，超出截断
        var list = new System.Collections.Generic.List<SaveData.RecentRun>(d.recentRuns ?? new SaveData.RecentRun[0]);
        list.Insert(0, new SaveData.RecentRun
        {
            level = Mathf.Clamp(level, 0, LevelSlots),
            kills = Mathf.Max(0, kills),
            seconds = Mathf.Max(0f, seconds),
            win = win,
            echo = echo
        });
        while (list.Count > RecentSlots) list.RemoveAt(list.Count - 1);
        d.recentRuns = list.ToArray();

        SaveSystem.MarkDirty();
        SaveSystem.Save();

        Debug.Log("[META] 本局残响 +" + echo + "（累计 " + d.echo + "）｜难度 " + tier + " ×" + MulOf(tier).ToString("F2")
            + "｜总局数 " + d.totalRuns
            + " 通关 " + d.totalWins + " 最高层 " + d.bestLevel + " 累计击杀 " + d.totalKills);
        return echo;
    }

    /// <summary>【2026-11-13 · C】中途放弃（暂停菜单「重开一局 / 返回初始界面」）。
    ///   旧版：这两条路径直接重载场景 → 残响、总局数、累计击杀、最近对局**全部不记录**，
    ///   玩家开局不顺想重开 = 白打十分钟，而且界面上没有任何提示。
    ///   现在按「已到达层数」结算 70%（不给通关奖励），既避免白打，也避免「打到第 5 关就退」比正常死亡更划算。
    ///   统计字段照常写入（总局数/击杀/最高层都算），只有残响打折。</summary>
    public static int OnRunAbandon(int level, int kills, float seconds, int tier, string why)
    {
        var d = SaveSystem.Data;
        SaveSystem.EnsureMetaDefaults(d);

        int full = ComputeEcho(false, level, kills, tier);
        int echo = Mathf.RoundToInt(full * 0.7f);
        d.echo += echo;
        // 【M4 · 成就】放弃也算一局未通关（残响已按 70% 计）
        d.echoTotalLifetime += Mathf.Max(0, echo);
        d.consecutiveLosses += 1;
        d.totalRuns += 1;
        // 【v0.2gh8 · P3】击杀已由 GameManager.NotifyKill 逐只累加，这里再加一次会翻倍
        //   （实测 3 局 533 杀 → 存档 +1066）。
        d.bestLevel = Mathf.Max(d.bestLevel, Mathf.Clamp(level, 0, LevelSlots));
        d.bestScore = Mathf.Max(d.bestScore, Mathf.Max(0, kills) * 10);
        if (level >= 1 && level <= LevelSlots) d.runsAtLevel[level - 1] += 1;

        var list = new System.Collections.Generic.List<SaveData.RecentRun>(d.recentRuns ?? new SaveData.RecentRun[0]);
        list.Insert(0, new SaveData.RecentRun
        {
            level = Mathf.Clamp(level, 0, LevelSlots),
            kills = Mathf.Max(0, kills),
            seconds = Mathf.Max(0f, seconds),
            win = false,
            echo = echo
        });
        while (list.Count > RecentSlots) list.RemoveAt(list.Count - 1);
        d.recentRuns = list.ToArray();

        SaveSystem.MarkDirty();
        SaveSystem.Save();

        Debug.Log("[META] 中途放弃（" + why + "）→ 残响 +" + echo + "（按 70% 给：满额 " + full
            + "，第 " + level + " 层 / " + kills + " 杀 / 难度 ×" + MulOf(tier).ToString("F2") + "）｜累计 " + d.echo);
        return echo;
    }

    /// <summary>开局记录「这把用的枪」，供统计页算使用率</summary>
    public static void NoteGunUse(int gunIndex)
    {
        var d = SaveSystem.Data;
        SaveSystem.EnsureMetaDefaults(d);
        if (gunIndex < 0 || gunIndex >= d.gunUseCount.Length) return;
        d.gunUseCount[gunIndex] += 1;
        SaveSystem.MarkDirty();
    }

    // ---------------- 【P4-5c】图鉴：已见记录 ----------------

    public static void NoteEnemySeen(EnemyKind k)
    {
        var d = SaveSystem.Data;
        SaveSystem.EnsureMetaDefaults(d);
        int bit = 1 << (int)k;
        if ((d.seenEnemyMask & bit) != 0) return;
        d.seenEnemyMask |= bit;
        SaveSystem.MarkDirty();
        Debug.Log("[图鉴] 首次见到敌人 " + (k == EnemyKind.Bunny ? "突袭兵"
            : (k == EnemyKind.Bear ? "盾卫" : "巨像")));
    }

    public static bool EnemySeen(EnemyKind k)
    {
        var d = SaveSystem.Data;
        return d != null && (d.seenEnemyMask & (1 << (int)k)) != 0;
    }

    public static void NoteMaterialSeen(int materialIndex)
    {
        var d = SaveSystem.Data;
        SaveSystem.EnsureMetaDefaults(d);
        if (materialIndex < 0 || materialIndex >= 31) return;
        int bit = 1 << materialIndex;
        if ((d.seenMaterialMask & bit) != 0) return;
        d.seenMaterialMask |= bit;
        SaveSystem.MarkDirty();
        Debug.Log("[图鉴] 首次触发材料 #" + materialIndex);
    }

    public static bool MaterialSeen(int materialIndex)
    {
        var d = SaveSystem.Data;
        return d != null && (d.seenMaterialMask & (1 << materialIndex)) != 0;
    }

    /// <summary>调试：GB_ECHO_DEBUG=N 直接加/清零残响（仅 dev）</summary>
    public static void DebugAdjust(int delta)
    {
        var d = SaveSystem.Data;
        d.echo = Mathf.Max(0, d.echo + delta);
        SaveSystem.MarkDirty();
        SaveSystem.Save();
        Debug.Log("[META] 调试：残响 " + (delta >= 0 ? "+" : "") + delta + " -> " + d.echo);
    }
}
