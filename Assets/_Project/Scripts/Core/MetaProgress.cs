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
    public const int EchoCap = 400;
    public const int LevelSlots = 5;
    public const int RecentSlots = 5;

    public static int ComputeEcho(bool win, int level, int kills)
    {
        int v = Mathf.RoundToInt(Mathf.Max(0, level) * 40f + Mathf.Max(0, kills) * 0.5f + (win ? 120 : 0));
        return Mathf.Clamp(v, 0, EchoCap);
    }

    /// <summary>一局结束时调用一次（含死亡与通关）。返回本局残响。</summary>
    public static int OnRunEnd(bool win, int level, int kills, float seconds)
    {
        var d = SaveSystem.Data;
        SaveSystem.EnsureMetaDefaults(d);

        int echo = ComputeEcho(win, level, kills);
        d.echo += echo;
        d.totalRuns += 1;
        d.totalKills += Mathf.Max(0, kills);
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

        Debug.Log("[META] 本局残响 +" + echo + "（累计 " + d.echo + "）｜总局数 " + d.totalRuns
            + " 通关 " + d.totalWins + " 最高层 " + d.bestLevel + " 累计击杀 " + d.totalKills);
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
