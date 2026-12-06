using UnityEngine;

/// <summary>【M4 · 2026-11-20】20 条成就的**本地判定**。
///
/// 【现在做到哪】判定 + 落档（`SaveData.achMask`）+ 日志 `[ACH] 达成 …`。
/// 【为什么先不接 Steam】Steamworks 要 App ID + Steamworks.NET，等 11-21 缴完费再来；
///   接口已经留好：`Unlock()` 是唯一的落地点，届时在里面加一行 `SteamUserStats.SetAchievement(Api[i])`。
///
/// 【位序】必须与 `P5-2` 作业单 §1 的编号一致（0 基）：
///   0~6 进度 · 7~12 技巧 · 13~17 收集 · 18~19 隐藏
/// </summary>
public static class Achievements
{
    public const int Count = 20;

    public static readonly string[] Api =
    {
        // A 组 · 进度（0~6）
        "ACH_FIRST_RUN",        // 0 完成第一局
        "ACH_FIRST_WIN",        // 1 首次通关
        "ACH_REACH_L3",         // 2 到达第 3 层
        "ACH_REACH_L5",         // 3 到达第 5 层
        "ACH_WIN_10",           // 4 通关 10 次
        "ACH_RUNS_50",          // 5 累计 50 局
        "ACH_KILLS_5000",       // 6 累计击杀 5000
        // B 组 · 技巧（7~12）
        "ACH_NO_DAMAGE_FLOOR",  // 7 单层无伤
        "ACH_CAPTAIN_ALL",      // 8 单局 5 只守卫长全杀
        "ACH_BOSS_NO_HIT",      // 9 首领战全程不挨打
        "ACH_UNDER_20",         // 10 20 分钟内通关
        "ACH_FUSION_5",         // 11 单局融合 5 次
        "ACH_HIGHPOINT",        // 12 单局材料峰值 ≥ 240
        // C 组 · 收集（13~17）
        "ACH_ALL_GUNS",         // 13 5 把基础枪都用过
        "ACH_CODEX_ENEMY",      // 14 图鉴收录 6 种敌人
        "ACH_CODEX_MAT",        // 15 图鉴收录全部材料（★待补总数，见下）
        "ACH_ARMORY_ALL",       // 16 解锁全部 7 个节点
        "ACH_ECHO_5000",        // 17 累计残响 5000
        // D 组 · 隐藏（18~19）
        "ACH_BLOOD_SWAP_3",     // 18 单局以血换弹 3 次
        "ACH_LOSE_10",          // 19 连续 10 局未通关后仍继续
    };

    // 【B-15】材料成就改成与图鉴页同口径（MetaUnlock），不再靠写死的材料总数。
    //   原来的 seenMaterialMask 链路是死的：NoteMaterialSeen() 全工程零调用。

    /// <summary>【M12】20 条成就的中文显示名（与 `P5-2` 作业单 §1 / `成就_中英对照.md` 一致）。
    ///   英文走 LangEN 表（key = 中文名），这样中英只维护一份。</summary>
    public static readonly string[] NamesZh =
    {
        "第一次扣扳机", "活着出来了", "第三层", "第五层", "老手", "常客", "五千",
        "一层不挨打", "一个都别跑", "三阶段无伤", "二十分钟", "五连融", "料满为患",
        "五把枪", "见多识广", "材料学家", "军械库搬空", "五千残响", "血债", "屡败屡战",
    };

    /// <summary>【M12】把一次 CheckRunEnd 的 newly 位掩码展开成索引（最多 max 个，够结算页三行用）。</summary>
    public static int[] NewlyIndices(int newlyMask, int max)
    {
        var list = new System.Collections.Generic.List<int>();
        for (int i = 0; i < Count && list.Count < max; i++)
            if ((newlyMask & (1 << i)) != 0) list.Add(i);
        return list.ToArray();
    }

    public static int UnlockedCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i < Count; i++) if (IsUnlocked(i)) n++;
            return n;
        }
    }

    public static bool IsUnlocked(int i)
    {
        if (i < 0 || i >= Count) return false;
        return (SaveSystem.Data.achMask & (1 << i)) != 0;
    }

    /// <summary>唯一落地点。返回 true = 这次是新解锁（会打日志）。</summary>
    public static bool Unlock(int i)
    {
        if (i < 0 || i >= Count) return false;
        var d = SaveSystem.Data;
        int bit = 1 << i;
        if ((d.achMask & bit) != 0) return false;

        d.achMask |= bit;
        SaveSystem.MarkDirty();
        SaveSystem.Save();
        Debug.Log("[ACH] 达成 " + Api[i] + "（" + (i + 1) + "/" + Count + "）");
        return true;
    }

    /// <summary>本层无伤：由 LevelDirector 在「层结束、且本层受伤为 0」时调。</summary>
    public static void UnlockFloorClean()
    {
        Unlock(7);
    }

    /// <summary>结算前跑一次。只用传进来的本局数据 + 静态计数，不依赖任何 UI。</summary>
    public static int CheckRunEnd(bool win, float seconds, int fusions, int peakMaterial)
    {
        var d = SaveSystem.Data;
        int before = d.achMask;
        var ld = LevelDirector.instance;

        // ---- A 组 ----
        if (d.totalRuns >= 1) Unlock(0);
        if (d.totalWins >= 1) Unlock(1);
        if (d.bestLevel >= 3) Unlock(2);
        if (d.bestLevel >= 5) Unlock(3);
        if (d.totalWins >= 10) Unlock(4);
        if (d.totalRuns >= 50) Unlock(5);
        if (d.totalKills >= 5000) Unlock(6);

        // ---- B 组 ----
        if (LevelDirector.captainsKilledThisRun >= 5) Unlock(8);
        if (win && BossPhase.Spawned > 0 && PlayerHealth.BossDamageTaken == 0) Unlock(9);
        if (win && seconds > 0f && seconds <= 1200f) Unlock(10);
        if (fusions >= 5) Unlock(11);
        if (peakMaterial >= 240) Unlock(12);

        // ---- C 组 ----
        if (d.gunUseCount != null && d.gunUseCount.Length >= 5)
        {
            bool all = true;
            for (int i = 0; i < 5; i++) if (d.gunUseCount[i] <= 0) all = false;
            if (all) Unlock(13);
        }
        // 【B-14】原来写死 0x3F（要 6 位），而 EnemyKind 只有 3 个枚举值
        //   => 掩码最大只到 7，这条成就永远拿不到。改成按枚举数动态算。
        int enemyAll = (1 << System.Enum.GetValues(typeof(EnemyKind)).Length) - 1;
        if ((d.seenEnemyMask & enemyAll) == enemyAll) Unlock(14);
        // 【B-15】「图鉴收录全部材料」= WeaponDatabase 里每一种都已解锁（与 CodexUI 材料页同口径）
        var wdb = Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
        if (wdb != null && wdb.materials != null && wdb.materials.Count > 0)
        {
            bool allMat = true;
            for (int i = 0; i < wdb.materials.Count; i++)
            {
                var m = wdb.materials[i];
                if (m == null || !MetaUnlock.IsMaterialUnlocked(m.id)) { allMat = false; break; }
            }
            if (allMat) Unlock(15);
        }
        if (d.unlockMask == 127) Unlock(16);
        if (d.echoTotalLifetime >= 5000) Unlock(17);

        // ---- D 组 ----
        if (FamineGuard.swapsThisRun >= 3) Unlock(18);
        if (d.consecutiveLosses >= 10) Unlock(19);

        int newly = d.achMask & ~before;
        if (newly != 0)
            Debug.Log("[ACH] 本局新解锁 " + CountBits(newly) + " 条，累计 "
                + CountBits(d.achMask) + "/" + Count + "（level=" + (ld != null ? ld.WaveLevel : 0) + "）");
        return newly;
    }

    static int CountBits(int v)
    {
        int n = 0;
        while (v != 0) { v &= v - 1; n++; }
        return n;
    }
}
