using UnityEngine;

/// <summary>【P4-5b · 2026-11-01】解锁树：残响只买「选择权」，不买强度。
///
/// 依据 `_记录\P4-5_元进度_设计骨架_20261031.md`：
///   起始 = AR / SG + 难度「保守」；中/激进、其余三把枪、两种材料靠残响解锁。
/// ★ 默认难度必须是**保守**：玩家的「变强」来自解锁，而不是一上来就顶着最高压。
/// ★ 位掩码语义：第 n 个节点 = 1 &lt;&lt; (n-1)，只加不改号（改号=老档错位）。
/// </summary>
public enum UnlockNode
{
    None = 0,
    GunGL = 1,      // 第 3 把枪
    MatBurn = 2,    // 材料：燃烧
    TierMid = 3,    // 难度：中
    GunSR = 4,      // 第 4 把枪
    MatFrost = 5,   // 材料：冰冻 / 穿透
    GunFT = 6,      // 第 5 把枪
    TierHard = 7,   // 难度：激进
}

public static class MetaUnlock
{
    public struct NodeInfo
    {
        public UnlockNode node;
        public string title;
        public string desc;
        public int cost;
    }

    public static readonly NodeInfo[] Nodes =
    {
        new NodeInfo { node = UnlockNode.GunGL,    title = "格林机枪",   desc = "第 3 把基础枪",              cost = 150 },
        new NodeInfo { node = UnlockNode.MatBurn,  title = "材料 · 燃烧", desc = "解锁后可合成燃烧路线",        cost = 250 },
        new NodeInfo { node = UnlockNode.TierMid,  title = "难度 · 中",   desc = "敌人快 20%，准备时间减半",    cost = 300 },
        new NodeInfo { node = UnlockNode.GunSR,    title = "狙击枪",     desc = "第 4 把基础枪",              cost = 400 },
        new NodeInfo { node = UnlockNode.MatFrost, title = "材料 · 冰霜", desc = "冰冻 / 穿透两条路线",        cost = 500 },
        new NodeInfo { node = UnlockNode.GunFT,    title = "喷火枪",     desc = "第 5 把基础枪",              cost = 700 },
        new NodeInfo { node = UnlockNode.TierHard, title = "难度 · 激进", desc = "敌人快 38%，几乎贴脸",        cost = 900 },
    };

    static int Bit(UnlockNode n) { return 1 << ((int)n - 1); }

    public static bool IsUnlocked(UnlockNode n)
    {
        if (n == UnlockNode.None) return true;
        var d = SaveSystem.Data;
        if (d == null) return false;
        return (d.unlockMask & Bit(n)) != 0;
    }

    /// <summary>尝试用残响解锁。返回是否成功，msg 供 UI 显示。</summary>
    public static bool TryUnlock(UnlockNode n, out string msg)
    {
        msg = "";
        if (n == UnlockNode.None) { msg = "无需解锁"; return false; }
        var d = SaveSystem.Data;
        SaveSystem.EnsureMetaDefaults(d);
        if (IsUnlocked(n)) { msg = "已解锁"; return false; }

        int cost = 0;
        for (int i = 0; i < Nodes.Length; i++)
            if (Nodes[i].node == n) { cost = Nodes[i].cost; break; }

        if (d.echo < cost) { msg = "残响不足（" + d.echo + " / " + cost + "）"; return false; }

        d.echo -= cost;
        d.unlockMask |= Bit(n);
        // 【F】解锁枪 → 记一个"新"位，下次开局选枪排最前并打角标（选了就销）
        if (n == UnlockNode.GunGL) d.newGunMask |= 1;
        if (n == UnlockNode.GunSR) d.newGunMask |= 2;
        if (n == UnlockNode.GunFT) d.newGunMask |= 4;

        // 解锁枪的同时写进 unlockedGunMask（老字段仍被别处读）
        if (n == UnlockNode.GunGL) d.unlockedGunMask |= 1 << 2;
        if (n == UnlockNode.GunSR) d.unlockedGunMask |= 1 << 3;
        if (n == UnlockNode.GunFT) d.unlockedGunMask |= 1 << 4;

        SaveSystem.MarkDirty();
        SaveSystem.Save();
        msg = "已解锁";
        Debug.Log("[META] 解锁 " + n + "（花费 " + cost + "，剩余残响 " + d.echo + "）");
        return true;
    }

    /// <summary>枪是否可选。AR / SG 永远可用（起始枪）。</summary>
    public static bool IsGunUnlocked(string weaponId)
    {
        if (string.IsNullOrEmpty(weaponId)) return true;
        string id = weaponId.Trim().ToUpperInvariant();
        if (id == "AR" || id == "SG") return true;
        if (id == "GL") return IsUnlocked(UnlockNode.GunGL);
        if (id == "SR") return IsUnlocked(UnlockNode.GunSR);
        if (id == "FT") return IsUnlocked(UnlockNode.GunFT);
        return true;   // 未知 id 不拦（避免新枪被旧档卡死）
    }

    /// <summary>材料是否可用。</summary>
    public static bool IsMaterialUnlocked(string matId)
    {
        if (string.IsNullOrEmpty(matId)) return true;
        string id = matId.Trim().ToUpperInvariant();
        if (id == "BURN") return IsUnlocked(UnlockNode.MatBurn);
        if (id == "FROST" || id == "PIERCE") return IsUnlocked(UnlockNode.MatFrost);
        return true;
    }

    // ---------------- 【F】新解锁角标 ----------------

    static int NewBit(string weaponId)
    {
        if (string.IsNullOrEmpty(weaponId)) return 0;
        string id = weaponId.Trim().ToUpperInvariant();
        if (id == "GL") return 1;
        if (id == "SR") return 2;
        if (id == "FT") return 4;
        return 0;
    }

    /// <summary>这把枪是"刚解锁、还没被选过"吗（开局选枪要排到最前 + 角标）。</summary>
    public static bool IsGunNew(string weaponId)
    {
        var d = SaveSystem.Data;
        if (d == null) return false;
        int bit = NewBit(weaponId);
        return bit != 0 && (d.newGunMask & bit) != 0;
    }

    /// <summary>玩家真的选了这把枪 → 角标销掉（一次性）。</summary>
    public static void ClearGunNew(string weaponId)
    {
        var d = SaveSystem.Data;
        if (d == null) return;
        int bit = NewBit(weaponId);
        if (bit == 0 || (d.newGunMask & bit) == 0) return;
        d.newGunMask &= ~bit;
        SaveSystem.MarkDirty();
        Debug.Log("[军械库] 新枪角标已销：" + weaponId);
    }

    /// <summary>默认难度：永远是保守（0）。中/激进是解锁项。</summary>
    public static int DefaultTier { get { return 0; } }

    /// <summary>当前可用的最高难度档</summary>
    public static int MaxTier
    {
        get
        {
            if (IsUnlocked(UnlockNode.TierHard)) return 2;
            if (IsUnlocked(UnlockNode.TierMid)) return 1;
            return 0;
        }
    }

    public static string TierName(int t)
    {
        return t <= 0 ? "保守" : (t == 1 ? "中" : "激进");
    }

    /// <summary>实际生效的难度：玩家偏好被「已解锁的最高档」夹住</summary>
    public static int EffectiveTier
    {
        get
        {
            var d = SaveSystem.Data;
            int want = d != null ? d.preferredTier : 0;
            return Mathf.Clamp(want, 0, MaxTier);
        }
    }

    /// <summary>在「已解锁的档位」之间循环（0..MaxTier）</summary>
    public static int CycleTier()
    {
        var d = SaveSystem.Data;
        int max = MaxTier;
        int next = EffectiveTier + 1;
        if (next > max) next = 0;
        d.preferredTier = next;
        SaveSystem.MarkDirty();
        SaveSystem.Save();
        Debug.Log("[META] 难度偏好 -> " + TierName(next) + "（已解锁上限 " + TierName(max) + "）");
        return next;
    }
}
