using System;
using UnityEngine;

public enum EnemyKind
{
    Bunny,
    Bear,
    Elephant
}

public enum PlayerBuffId
{
    Damage,
    FireRate,
    MaxHp,
    Speed,
    Projectile,
    Regen,
    Armor,
    Cost,
    Lifesteal,
    Freeze
}

public enum EnemyBuffId
{
    Hp,
    Damage,
    Speed,
    Size,
    Spawn,
    FirstHit,
    Split
}

public class EnemyKindStats
{
    public float hpMul = 1f;
    public float dmgMul = 1f;
    public float speedMul = 1f;
    public float sizeMul = 1f;
    public float spawnMul = 1f;
    public float firstHitReduce;
    public int splitCount;

    /// <summary>【P2-A2】这类敌人被强化过的层数（用于战局里的视觉标记：越红=被强化越多）</summary>
    public int buffLayers;

    /// <summary>【P2-C2】每一项副作用各叠了几层（索引 = (int)EnemyBuffId）。
    ///   上面那个 buffLayers 只记"总次数"（拿去染红），但「敌人进化板」和强化卡片
    ///   要显示「生命 +35% ×2」这种明细 —— 明细无法从倍率倒推，必须单独记。</summary>
    public readonly int[] layers = new int[7];
}

public class PlayerBuffStats
{
    public float damageMul = 1f;
    public float fireRateMul = 1f;
    public float speedMul = 1f;
    public float projectileMul = 1f;
    public float costMul = 1f;
    public float regenFraction;
    public int maxHpBonus;
    public int armor;
    public float freezeSlow;
}

public class LifestealStack
{
    public int needed;
    public int heal;
    public int count;
}

public struct BuffOffer
{
    public PlayerBuffId playerId;
    public float playerValue;
    public float playerValue2;
    public string playerTitle;
    public string playerDesc;

    public EnemyKind enemyKind;
    public EnemyBuffId enemyId;
    public float enemyValue;
    public string enemyTitle;
    public string enemyDesc;
}

public static class BuffRuntime
{
    /// <summary>【v0.2fi · 鼎文拍板】首张卡门槛 20 → 12。
    ///   实锤：2026-11-07 有一局 81.3 秒 0 张卡（20 杀但球没捡够）——
    ///   前 90 秒没有 build 变化，玩家会直接判"这游戏没内容"。
    ///   配合「击杀直接 +1」（见 EnemyHealth.death），首卡大概 30~40 秒就到。</summary>
    public const int DefaultCollectInterval = 12;

    // 自动回复(Regen)最多把多少比例的生命改成可回复池。
    // 必须有上限：regenFraction >= 1 时 maxHealth = fullMax - regenMax 会变成 0，
    // 血条常年显示 0（看似已死），而 death() 又要求两池同时归零 —— 游戏就失去失败条件了。
    public const float RegenFractionCap = 0.6f;

    /// <summary>【P3-14】象卡（C 方案）：选到「大象变强」的卡时，额外多放几只象 ——
    ///   让「代价」立刻兑现（此前象一局只 4 只 ⇒ 那张卡等于白嫖）。文案与逻辑共用这一个数。</summary>
    public const int ElephantCardExtra = 2;

    /// <summary>【P2-A2/P2-C2】"被强化"染色的每层强度。
    ///   EnemyHealth 的染色与「敌人进化板」共用这**一个**数，
    ///   避免两处各写一个 0.25 然后在调参时只改了一边。</summary>
    public const float BuffMarkStrength = 0.25f;

    public static PlayerBuffStats Player = new PlayerBuffStats();
    public static readonly EnemyKindStats[] Enemies = new EnemyKindStats[3];
    public static readonly System.Collections.Generic.List<LifestealStack> Lifesteals =
        new System.Collections.Generic.List<LifestealStack>();

    public static int collected;
    public static int collectInterval = DefaultCollectInterval;
    public static int nextThreshold = DefaultCollectInterval;
    public static int pendingOffers;

    /// <summary>【v0.2ez · 方案 1】两次弹卡的最小间隔（秒）。
    ///   实测问题：关间附赠卡与「材料采集门槛卡」各自独立触发，9.1 秒内连弹两张。
    ///   所有来源统一走这里排队，不再各弹各的。</summary>
    public const float MinOfferGap = 25f;
    static float nextAllowedAt;
    /// <summary>【v0.2ez · 方案 2】延时发放的卡（关间附赠 20s 后才进队列）。</summary>
    static readonly System.Collections.Generic.List<float> delayedOffers
        = new System.Collections.Generic.List<float>();

    /// <summary>【v0.2fj】当前是否在「战斗中」。
    ///   25 秒最小间隔（v0.2ez）是为了解决“战斗中 9.1 秒连弹两张打断手感”，
    ///   但层间休整时场上没有敌人 —— 那个间隔就变成了**空场干等**：
    ///   实测第 2 层休整给了 3 张卡，被拆到 147.1 / 172.1 / 197.1s，
    ///   玩家在空场站了 50 秒才进第 3 层（鼎文：第二关没有敌人，过了一会直接到第三关）。</summary>
    public static bool combatActive = true;

    public static bool CanOpenOffer
    {
        get { return !combatActive || Time.time >= nextAllowedAt; }
    }
    public static float OfferWaitLeft { get { return Mathf.Max(0f, nextAllowedAt - Time.time); } }

    public static void GrantOfferDelayed(float delay)
    {
        delayedOffers.Add(Time.time + Mathf.Max(0f, delay));
        Debug.Log("[卡·节流] 延时发放：+" + delay.ToString("F0") + "s（当前排队 " + delayedOffers.Count + "）");
    }

    /// <summary>每帧调用：到点的延时卡进队列。</summary>
    public static void PollDelayedOffers()
    {
        for (int i = delayedOffers.Count - 1; i >= 0; i--)
        {
            if (Time.time >= delayedOffers[i])
            {
                delayedOffers.RemoveAt(i);
                GrantOffer();
                Debug.Log("[卡·节流] 延时卡到点 → 进队列（pending=" + pendingOffers + "）");
            }
        }
    }

    /// <summary>弹卡时调用：锁住下一个 25s。</summary>
    public static void MarkOfferOpened() { nextAllowedAt = Time.time + MinOfferGap; }

    /// <summary>【P2-C5】已经发过多少次强化三选一。用于让间隔越往后越长。</summary>
    public static int offersGiven;
    /// <summary>【v0.2ex · A 方案】最近给过的卡（最多 6 = 最近 2 次 × 3 张）。
    ///   卡池只有 10 张、每次取 3 张且无记忆 ⇒ 同一张卡 30% 概率下次又出现
    ///   （实测「冰冻刚选完又出」）。这里做去重窗口，池子不够时逐级放宽。</summary>
    static readonly System.Collections.Generic.List<PlayerBuffId> recentOffers
        = new System.Collections.Generic.List<PlayerBuffId>();

    /// <summary>【P2-C5】每次发卡后，下一次门槛额外多加这么多拾取物。
    ///   原来门槛固定 20（collected >= nextThreshold，nextThreshold += 20），
    ///   而后期杀怪快 → 单位时间内拾取变多 → 选卡弹得越来越密，打断手感。
    ///   改成门槛递增（20 / 50 / 90 / 140 …）→ 后期反而更少弹。
    /// </summary>
    public const int IntervalGrowth = 10;

    public static bool uiOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        Reset();
    }

    public static void Reset()
    {
        Player = new PlayerBuffStats();
        for (int i = 0; i < Enemies.Length; i++)
            Enemies[i] = new EnemyKindStats();
        Lifesteals.Clear();

        collected = 0;
        killsThisRun = 0;
        collectInterval = DefaultCollectInterval;
        nextThreshold = collectInterval;
        pendingOffers = 0;
        nextAllowedAt = 0f;
        delayedOffers.Clear();   // 【v0.2ez】新一局清空节流状态
        offersGiven = 0;
        recentOffers.Clear();   // 【v0.2ex】去重窗口每局重置
        uiOpen = false;
        CombatUtil.ResetDamageCarry();
    }

    public static EnemyKindStats Get(EnemyKind kind)
    {
        int i = (int)kind;
        if (i < 0 || i >= Enemies.Length)
            i = 0;
        if (Enemies[i] == null)
            Enemies[i] = new EnemyKindStats();
        return Enemies[i];
    }

    public static EnemyKind DetectKind(GameObject go)
    {
        if (go == null)
            return EnemyKind.Bunny;

        // 【P2.5-S7】优先读显式标记 —— 换素材后预制体名字会变，不能再靠名字判定
        var tag = go.GetComponent<EnemyKindTag>();
        if (tag != null)
            return tag.kind;

        // 兜底：老预制体（Zombunny / ZomBear / Hellephant）仍按名字
        string n = go.name.ToLowerInvariant();
        if (n.Contains("bear"))
            return EnemyKind.Bear;
        if (n.Contains("elephant") || n.Contains("helle"))
            return EnemyKind.Elephant;
        return EnemyKind.Bunny;
    }

    public static string KindName(EnemyKind kind)
    {
        switch (kind)
        {
            case EnemyKind.Bear: return "盾卫";
            case EnemyKind.Elephant: return "巨像";
            default: return "突袭兵";
        }
    }

    // ============================================================
    // 【P2-C2】动态平衡可视化：把「敌人也在变强」变成可读、可复核的文字
    // ------------------------------------------------------------
    // 这三组方法的共同原则：**全部从倍率反推**，不另存一份显示值。
    // 面板上写「生命 +82%」，实机就是 ×1.8225 —— 不可能两边对不上。
    // ============================================================

    /// <summary>【P2-C2】短名字（进化板一行放得下）。</summary>
    /// 【S2-c】用**独立短名 key**（`盾卫·短` 等）：进化板名字列只有 66 单位，
    ///   装不下 Shield Guard(115) / Colossus(74.6)；而同一个中文在“图鉴”“卡面”里
    ///   必须保留全称 —— 所以**不能共用**一个 key（这是工程里第 2 次踩同一类坑）。
    public static string KindShortName(EnemyKind kind)
    {
        switch (kind)
        {
            // ⚠️ 不能让中文也走 L.T("盾卫·短")：中文模式会**原样吐出带 ·短 的 key**（实测截图里
            //   真的显示成「盾卫·短」）。中文分支直接给原字，只有英文才查那张短名表。
            case EnemyKind.Bear: return L.IsEN ? L.T("盾卫·短") : "盾卫";
            case EnemyKind.Elephant: return L.IsEN ? L.T("巨像·短") : "巨像";
            default: return L.IsEN ? L.T("突袭兵·短") : "突袭兵";
        }
    }

    /// <summary>【P2-C2】某项副作用的名字。</summary>
    public static string EnemyBuffName(EnemyBuffId id)
    {
        switch (id)
        {
            case EnemyBuffId.Hp:       return L.T("生命");
            case EnemyBuffId.Damage:   return L.T("伤害");
            case EnemyBuffId.Speed:    return L.T("速度");
            case EnemyBuffId.Size:     return L.T("体积");
            case EnemyBuffId.Spawn:    return L.T("生成");
            case EnemyBuffId.FirstHit: return L.T("首击");
            case EnemyBuffId.Split:    return L.T("分裂");
        }
        return "?";
    }

    /// <summary>【P2-C2】某项当前的累计数值（直接从倍率反推）。</summary>
    public static string EnemyBuffValueText(EnemyKind kind, EnemyBuffId id)
    {
        var s = Get(kind);
        // 【S2-c】带数字的文案走**模板 key**（存原文、渲染时拼）：不能先拼好中文再去查表。
        switch (id)
        {
            case EnemyBuffId.Hp:       return L.T("生命 +{0}%", Mathf.RoundToInt((s.hpMul - 1f) * 100f));
            case EnemyBuffId.Damage:   return L.T("伤害 +{0}%", Mathf.RoundToInt((s.dmgMul - 1f) * 100f));
            case EnemyBuffId.Speed:    return L.T("速度 +{0}%", Mathf.RoundToInt((s.speedMul - 1f) * 100f));
            case EnemyBuffId.Size:     return L.T("体积 +{0}%", Mathf.RoundToInt((s.sizeMul - 1f) * 100f));
            case EnemyBuffId.Spawn:    return L.T("生成 +{0}%", Mathf.RoundToInt((s.spawnMul - 1f) * 100f));
            case EnemyBuffId.FirstHit: return L.T("首击减伤 {0}%", Mathf.RoundToInt(s.firstHitReduce * 100f));
            case EnemyBuffId.Split:    return L.T("分裂");
        }
        return "";
    }

    /// <summary>【P2-C2】非 0 项的个数 —— 给"要不要重排"这种每帧判断用（**不分配数组**）。</summary>
    public static int EnemyBuffLineCount(EnemyKind kind)
    {
        var s = Get(kind);
        int n = 0;
        for (int i = 0; i < s.layers.Length; i++)
            if (s.layers[i] > 0)
                n++;
        return n;
    }

    /// <summary>【P2-C2】这类敌人**已经**攒下的强化，每项带层数。
    ///   例：{ "生命 +82% ×2", "速度 +18% ×1" }；从未被强化则返回空数组。</summary>
    public static string[] EnemyBuffLines(EnemyKind kind)
    {
        var s = Get(kind);
        var list = new System.Collections.Generic.List<string>();
        var ids = (EnemyBuffId[])Enum.GetValues(typeof(EnemyBuffId));
        for (int i = 0; i < ids.Length; i++)
        {
            int id = (int)ids[i];
            int n = (id < s.layers.Length) ? s.layers[id] : 0;
            if (n <= 0)
                continue;
            list.Add(EnemyBuffValueText(kind, ids[i]) + " ×" + n);
        }
        return list.ToArray();
    }

    /// <summary>【P2-C2】某个字符在 Noto Sans SC 里是不是**全角**（em ≈ 字号）。
    ///   ⚠️ 坑：`% × · → … ：` 在中文字体里都是**全角**，不是半角！
    ///   v1 把 `×`/`·` 当成 0.55 字号 → 估算低估 ~40% → 裁剪后实际仍然超宽。</summary>
    static bool IsWideChar(char c)
    {
        switch (c)
        {
            case '%': case '·': case '×': case '→': case '…':
            case '—': case '－':
                return true;
        }
        return (c >= 0x1100 && c <= 0x115F) ||
               (c >= 0x2E80 && c <= 0xA4CF) ||
               (c >= 0xAC00 && c <= 0xD7A3) ||
               (c >= 0xF900 && c <= 0xFAFF) ||
               (c >= 0xFE30 && c <= 0xFE6F) ||
               (c >= 0xFF00 && c <= 0xFF60) ||
               (c >= 0xFFE0 && c <= 0xFFE6);
    }

    /// <summary>【P2-C2】估宽（不引 TextGenerator / Font）：分三档 + 5% 安全余量。
    ///   分档依据是**实测** Noto Sans SC 的 advance（size=18）：
    ///     全角（中文、% × · → … 全角标点）= 1.00 em
    ///     数字 / 字母 = 0.556~0.722 em → 取 0.62
    ///     空格 = 0.222 em → 取 0.25；()-. / = 0.28~0.39 → 取 0.35
    ///   逐档取上界 + 5% 余量 → 估宽 ≥ 实宽（宁多裁一列，也不让它换行撞到下一行）。</summary>
    public static int EstWidth(string s, int fontSize)
    {
        if (string.IsNullOrEmpty(s))
            return 0;
        float em = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == ' ') em += 0.25f;
            else if (c == '(' || c == ')' || c == '-' || c == '.' || c == '/') em += 0.35f;
            else if (IsWideChar(c)) em += 1f;
            else em += 0.62f;
        }
        return Mathf.CeilToInt(em * fontSize * 1.05f);
    }

    /// <summary>【P2-C2】压成一行，且**保证不超宽**：按估算宽度逐项累加，放不下就停并补 "·…"。
    ///   两个调用点的可用宽不一样（注意去掉前缀本身的宽）：
    ///     * 进化板收起态：正文列 324px @18
    ///     * 强化卡片"已有："行：336px 去掉 "已有：" 的 51px → 285px @17
    ///   要看全部就按 Tab（展开态走 EnemyBuffLines，一项不省）。</summary>
    public static string EnemyBuffSummary(EnemyKind kind, int maxWidth = 324, int fontSize = 18)
    {
        string[] lines = EnemyBuffLines(kind);
        if (lines.Length == 0)
            return L.T("尚未被强化");

        // 【2026-11-28 · 鼎文实机】旧写法只保证「正文跑到 maxWidth 以内」，
        //   **末尾的 " ·…" 是预算之外追加的** → 整串实际宽度 = maxWidth + 省略号宽，
        //   英文长名（Colossus）时就让省略号顶到行末、视觉上贴卡片右沿。
        //   现在把 " ·…" 的宽度也算进预算：先按省略号占位，再从后往前丢项，直到放得下。
        const string Ell = " ·…";
        float ellW = EstWidth(Ell, fontSize);

        var items = new System.Collections.Generic.List<string>();
        float w0 = 0f;
        for (int i = 0; i < lines.Length; i++)
        {
            string sep = items.Count > 0 ? " · " : "";
            float add = EstWidth(sep + lines[i], fontSize);
            if (items.Count > 0 && w0 + add + ellW > maxWidth) break;
            items.Add(lines[i]);
            w0 += add;
        }
        bool truncated = items.Count < lines.Length;
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < items.Count; i++)
            sb.Append(i > 0 ? " · " : "").Append(items[i]);
        if (truncated)
            sb.Append(Ell);
        return sb.ToString();
    }

    /// <summary>【P2-C2】这类敌人当前的"身体颜色"—— 与 EnemyHealth.RefreshTint 的
    ///   「被强化」档是同一条公式（层数 × BuffMarkStrength）。
    ///   进化板用同一个颜色，玩家才能把面板上的行和场上的怪对上号。</summary>
    public static Color EnemyTint(EnemyKind kind)
    {
        int layers = Get(kind).buffLayers;
        return Color.Lerp(Color.white, new Color(1f, 0.25f, 0.15f),
                          Mathf.Clamp01(layers * BuffMarkStrength));
    }

    /// <summary>【P2.5-82 · P3-01】关卡导演在固定节奏点上直接发一张强化卡（不占材料门槛）。</summary>
    public static void GrantOffer()
    {
        offersGiven++;
        pendingOffers++;
    }

    /// <summary>【2026-11-13 · F】本局击杀数（残响用）。由 EnemyHealth 死亡时 +1。
    ///   以前结算屏用 ScoreBoard.scroes/10 反推，一旦加了连杀/精英加分就会虚高。</summary>
    public static int killsThisRun;

    public static void AddCollected(int amount)
    {
        if (amount <= 0)
            return;

        collected += amount;
        while (collected >= nextThreshold)
        {
            // 【P2-C5】门槛递增：12 → +22 → +32 → +42 … 后期不会越来越频繁
            nextThreshold += collectInterval + offersGiven * IntervalGrowth;
            offersGiven++;
            pendingOffers++;
            Debug.Log("[卡·门槛] 累计 " + collected + " / 门槛 " + nextThreshold
                + " → 进队列（第 " + offersGiven + " 张，pending=" + pendingOffers + "）");
        }
    }

    /// <summary>
    /// 这项玩家增益是否已经吃满（再抽也没有收益）。
    /// 目前只有「自动回复」有上限（RegenFractionCap），到顶后必须从池子里剔除，
    /// 否则玩家会抽到一张完全没有效果的废卡。
    /// </summary>
    public static bool IsPlayerBuffSaturated(PlayerBuffId id)
    {
        switch (id)
        {
            case PlayerBuffId.Regen:
                return Player.regenFraction >= RegenFractionCap - 0.0001f;
            default:
                return false;
        }
    }

    public static BuffOffer[] RollThreeOffers()
    {
        var all = (PlayerBuffId[])Enum.GetValues(typeof(PlayerBuffId));

        // 先把已经吃满的项剔出去
        var pool = new System.Collections.Generic.List<PlayerBuffId>(all.Length);
        for (int i = 0; i < all.Length; i++)
            if (!IsPlayerBuffSaturated(all[i]))
                pool.Add(all[i]);

        // 兜底：万一全被剔光了（正常不会）
        if (pool.Count == 0)
            for (int i = 0; i < all.Length; i++)
                pool.Add(all[i]);

        Shuffle(pool);

        // 【P2-A5-② · 2026-10-02】三张卡的"敌人代价"优先指向**不同类**敌人。
        // 原来每张卡各自 Random.Range(0,3) -> 实测"三张全同一类"占 33%（理论 11%），
        // 玩家根本无权选择"代价落在谁头上"，取舍形同虚设。
        EnemyKind[] kinds = { EnemyKind.Bunny, EnemyKind.Bear, EnemyKind.Elephant };
        for (int i = kinds.Length - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            EnemyKind t = kinds[i];
            kinds[i] = kinds[j];
            kinds[j] = t;
        }

        // 始终返回 3 个，避免调用方（BuffChoiceUI）按固定 3 张渲染时越界
        // 【v0.2ex · A】去重窗口：优先从「最近没给过」的卡里抽；不够 3 张再退回全池
        var fresh = new System.Collections.Generic.List<PlayerBuffId>(pool.Count);
        for (int i = 0; i < pool.Count; i++)
            if (!recentOffers.Contains(pool[i]))
                fresh.Add(pool[i]);
        var src = fresh.Count >= 3 ? fresh : pool;

        var picks = new System.Collections.Generic.List<PlayerBuffId>(3);
        for (int i = 0; i < 3; i++)
            picks.Add(src[i % src.Count]);

        var offers = new BuffOffer[3];
        for (int i = 0; i < 3; i++)
            offers[i] = RollOffer(picks[i], kinds[i]);

        for (int i = 0; i < picks.Count; i++) recentOffers.Add(picks[i]);
        while (recentOffers.Count > 6) recentOffers.RemoveAt(0);
        Debug.Log("[卡·去重] 本次=" + picks[0] + "/" + picks[1] + "/" + picks[2]
            + " 排除池=" + (pool.Count - fresh.Count) + " 张 可选=" + fresh.Count);
        return offers;
    }

    /// <summary>随机抽一张（敌人代价也随机）—— 给单独调用方用</summary>
    public static BuffOffer RollOffer(PlayerBuffId playerId)
    {
        return RollOffer(playerId, (EnemyKind)UnityEngine.Random.Range(0, 3));
    }

    /// <summary>【P2-A5-②】指定"代价落在哪类敌人"（三选一界面用，保证三张指向不同敌人）</summary>
    public static BuffOffer RollOffer(PlayerBuffId playerId, EnemyKind enemyKind)
    {
        var offer = new BuffOffer();
        offer.playerId = playerId;
        FillPlayerText(ref offer);

        offer.enemyKind = enemyKind;
        // 【P2-A5-① · 2026-10-02】代价类型由玩家增益决定（主题化配对），不再纯随机
        offer.enemyId = ThemedEnemyBuff(playerId);
        FillEnemyText(ref offer);
        return offer;
    }

    /// <summary>
    /// 【P2-A5-① · 2026-10-02】主题化配对：收益与代价**同源**。
    /// 原来玩家增益与敌人代价各自独立随机 -> 一张卡可能是"伤害 +25%"配上"兔子加速"，
    /// 读不出因果关系，代价像随机扣分；玩家只能挑最好的玩家增益，取舍形同虚设。
    /// 现在改成"你这次变强的方向，就是它们变强的方向"——
    ///   * 让代价读得懂（它是这次成长的账单）
    ///   * 让敌人强化**可预判**（亮点三「敌人即风险标签，策略可预判」）
    /// 覆盖全部 7 种敌人副作用（Hp/Damage/Speed/Size/Spawn/FirstHit/Split）。
    /// </summary>
    static EnemyBuffId ThemedEnemyBuff(PlayerBuffId id)
    {
        switch (id)
        {
            case PlayerBuffId.Damage:     return EnemyBuffId.Hp;        // 你打得更疼 <-> 它们更耐打
            case PlayerBuffId.FireRate:   return EnemyBuffId.Speed;     // 你出手更快 <-> 它们贴脸更快
            case PlayerBuffId.Speed:      return EnemyBuffId.Spawn;     // 你更灵活   <-> 它们来得更多
            case PlayerBuffId.MaxHp:      return EnemyBuffId.Damage;    // 你更肉     <-> 它们更疼
            case PlayerBuffId.Armor:      return EnemyBuffId.FirstHit;  // 你要硬抗   <-> 它们第一次更硬
            case PlayerBuffId.Regen:      return EnemyBuffId.Split;     // 你持续回血 <-> 它们越打越多
            case PlayerBuffId.Projectile: return EnemyBuffId.Size;      // 你判定变大 <-> 目标也变大
            case PlayerBuffId.Cost:       return EnemyBuffId.Hp;        // 你更省弹药 <-> 它们更厚
            case PlayerBuffId.Lifesteal:  return EnemyBuffId.Spawn;     // 你吸血续命 <-> 更多敌人上门
            case PlayerBuffId.Freeze:     return EnemyBuffId.Speed;     // 你减速控场 <-> 它们跑更快（直接对冲）
        }
        return EnemyBuffId.Hp;
    }

    static int RollInt(int minInclusive, int maxInclusive)
    {
        return UnityEngine.Random.Range(minInclusive, maxInclusive + 1);
    }

    // ============================================================
    // 【S2-c · 2026-11-25】卡面文案「按语言即时重建」
    //   不直接翻 offer.playerTitle/playerDesc 的原因：那两句里嵌了随机数值
    //   （「射速 +12%」），翻好的句子无法再查表。所以只存 id + 数值，
    //   渲染时才拼句子 —— 切语言后下次弹卡 / 重绘就是新语言，不必重开一局。
    //   原 playerTitle/playerDesc 仍保留中文，专供日志与自证。
    // ============================================================
    public static string PlayerTitle(PlayerBuffId id)
    {
        switch (id)
        {
            case PlayerBuffId.Damage:     return L.T("伤害提升");
            case PlayerBuffId.FireRate:   return L.T("射速提升");
            case PlayerBuffId.MaxHp:      return L.T("生命强化");
            case PlayerBuffId.Speed:      return L.T("移速提升");
            case PlayerBuffId.Projectile: return L.T("弹道扩大");
            case PlayerBuffId.Regen:      return L.T("自动回复");
            case PlayerBuffId.Armor:      return L.T("获得护甲");
            case PlayerBuffId.Cost:       return L.T("节省弹药");
            case PlayerBuffId.Lifesteal:  return L.T("吸血");
            case PlayerBuffId.Freeze:     return L.T("冰冻");
        }
        return "";
    }

    public static string PlayerDesc(PlayerBuffId id, int v1, int v2)
    {
        switch (id)
        {
            case PlayerBuffId.Damage:     return L.T("枪械伤害增加 {0}%", v1);
            case PlayerBuffId.FireRate:   return L.T("枪械射击速度增加 {0}%", v1);
            case PlayerBuffId.MaxHp:      return L.T("生命上限增加 {0} 并回满血", v1);
            case PlayerBuffId.Speed:      return L.T("移动速度增加 {0}%", v1);
            case PlayerBuffId.Projectile: return L.T("弹道判定增大 {0}%", v1);
            case PlayerBuffId.Regen:      return L.T("{0}% 生命转为可回复 · 3 秒未受伤每秒回 5 点", v1);
            case PlayerBuffId.Armor:      return L.T("获得 {0} 点护甲（不可恢复）", v1);
            case PlayerBuffId.Cost:       return L.T("枪械材料消耗减少 {0}%", v1);
            case PlayerBuffId.Lifesteal:  return L.T("每击杀 {0} 个敌人，恢复 {1} 点生命", v1, v2);
            case PlayerBuffId.Freeze:     return L.T("受击的敌人减速 {0}%", v1);
        }
        return "";
    }

    public static string EnemyTitle(EnemyKind kind, EnemyBuffId id)
    {
        string who = L.T(KindName(kind));
        // 【P3-14 · C 方案】象卡：代价立刻兼现 —— 标题写明「它会来」
        if (kind == EnemyKind.Elephant) return L.T("{0} 变强 + 会来", who);
        return L.T("{0} 变强", who);
    }

    public static string EnemyDesc(EnemyKind kind, EnemyBuffId id, int v)
    {
        string s;
        switch (id)
        {
            case EnemyBuffId.Hp:       s = L.T("该敌人生命增加 {0}%", v); break;
            case EnemyBuffId.Damage:   s = L.T("该敌人伤害增加 {0}%", v); break;
            case EnemyBuffId.Speed:    s = L.T("该敌人速度增加 {0}%", v); break;
            case EnemyBuffId.Size:     s = L.T("该敌人体积增加 {0}%", v); break;
            case EnemyBuffId.Spawn:    s = L.T("该敌人生成速度增加 {0}%", v); break;
            case EnemyBuffId.FirstHit: s = L.T("该敌人第一次受到的伤害减少 {0}%", v); break;
            case EnemyBuffId.Split:
                s = L.T("12~15 秒未死亡会分裂，复制数量 +1（将分裂成 {0} 个：血量/体积减半，速度 +25%）", v + 1);
                break;
            default: s = ""; break;
        }
        if (kind == EnemyKind.Elephant)
            s = s + L.T("；并额外多出 {0} 只巨像", ElephantCardExtra);
        return s;
    }

    static void FillPlayerText(ref BuffOffer offer)
    {
        switch (offer.playerId)
        {
            case PlayerBuffId.Damage:
                offer.playerValue = RollInt(20, 30);
                offer.playerTitle = "伤害提升";
                offer.playerDesc = $"枪械伤害增加 {offer.playerValue:0}%";
                break;
            case PlayerBuffId.FireRate:
                offer.playerValue = RollInt(10, 15);
                offer.playerTitle = "射速提升";
                offer.playerDesc = $"枪械射击速度增加 {offer.playerValue:0}%";
                break;
            case PlayerBuffId.MaxHp:
                offer.playerValue = RollInt(25, 30);
                offer.playerTitle = "生命强化";
                offer.playerDesc = $"生命上限增加 {offer.playerValue:0} 并回满血";
                break;
            case PlayerBuffId.Speed:
                // 【P2-A6 · 2026-10-02】原 10~15% 低于人的移动速度感受阈值（约 +20%），
                // 玩家实测“感觉没生效”（代码其实生效了）→ 提到 20~25%。
                offer.playerValue = RollInt(20, 25);
                offer.playerTitle = "移速提升";
                offer.playerDesc = $"移动速度增加 {offer.playerValue:0}%";
                break;
            case PlayerBuffId.Projectile:
                offer.playerValue = RollInt(25, 35);
                offer.playerTitle = "弹道扩大";
                offer.playerDesc = $"弹道判定增大 {offer.playerValue:0}%";
                break;
            case PlayerBuffId.Regen:
                offer.playerValue = RollInt(15, 20);
                offer.playerTitle = "自动回复";
                // 【v0.2dn】原文案 41 字 → 卡内折成 3 行，顶到分隔线。压到两行内。
                offer.playerDesc = $"{offer.playerValue:0}% 生命转为可回复 · 3 秒未受伤每秒回 5 点";
                break;
            case PlayerBuffId.Armor:
                offer.playerValue = RollInt(75, 100);
                offer.playerTitle = "获得护甲";
                offer.playerDesc = $"获得 {offer.playerValue:0} 点护甲（不可恢复）";
                break;
            case PlayerBuffId.Cost:
                offer.playerValue = RollInt(10, 15);
                offer.playerTitle = "节省弹药";
                offer.playerDesc = $"枪械材料消耗减少 {offer.playerValue:0}%";
                break;
            case PlayerBuffId.Lifesteal:
                offer.playerValue = RollInt(10, 12);
                offer.playerValue2 = RollInt(8, 10);
                offer.playerTitle = "吸血";
                offer.playerDesc = $"每击杀 {offer.playerValue:0} 个敌人，恢复 {offer.playerValue2:0} 点生命";
                break;
            case PlayerBuffId.Freeze:
                offer.playerValue = RollInt(25, 30);
                offer.playerTitle = "冰冻";
                offer.playerDesc = $"受击的敌人减速 {offer.playerValue:0}%";
                break;
        }
    }

    static void FillEnemyText(ref BuffOffer offer)
    {
        string who = KindName(offer.enemyKind);
        switch (offer.enemyId)
        {
            case EnemyBuffId.Hp:
                offer.enemyValue = RollInt(30, 40);
                offer.enemyTitle = $"{who} 变强";
                offer.enemyDesc = $"该敌人生命增加 {offer.enemyValue:0}%";
                break;
            case EnemyBuffId.Damage:
                offer.enemyValue = RollInt(40, 60);
                offer.enemyTitle = $"{who} 变强";
                offer.enemyDesc = $"该敌人伤害增加 {offer.enemyValue:0}%";
                break;
            case EnemyBuffId.Speed:
                offer.enemyValue = RollInt(15, 20);
                offer.enemyTitle = $"{who} 变强";
                offer.enemyDesc = $"该敌人速度增加 {offer.enemyValue:0}%";
                break;
            case EnemyBuffId.Size:
                offer.enemyValue = RollInt(20, 25);
                offer.enemyTitle = $"{who} 变强";
                offer.enemyDesc = $"该敌人体积增加 {offer.enemyValue:0}%";
                break;
            case EnemyBuffId.Spawn:
                offer.enemyValue = RollInt(15, 20);
                offer.enemyTitle = $"{who} 变强";
                offer.enemyDesc = $"该敌人生成速度增加 {offer.enemyValue:0}%";
                break;
            case EnemyBuffId.FirstHit:
                offer.enemyValue = RollInt(50, 60);
                offer.enemyTitle = $"{who} 变强";
                offer.enemyDesc = $"该敌人第一次受到的伤害减少 {offer.enemyValue:0}%";
                break;
            case EnemyBuffId.Split:
                int nextCopies = Get(offer.enemyKind).splitCount + 1;
                offer.enemyValue = nextCopies;
                offer.enemyTitle = $"{who} 变强";
                offer.enemyDesc = $"12~15 秒未死亡会分裂，复制数量 +1（将分裂成 {nextCopies + 1} 个：血量/体积减半，速度 +25%）";
                break;
        }

        // 【P3-14 · C 方案】象卡：代价立刻兑现 —— 标题/描述都写明「它会来」
        if (offer.enemyKind == EnemyKind.Elephant)
        {
            offer.enemyTitle = "巨像 变强 + 会来";
            offer.enemyDesc = offer.enemyDesc + $"；并额外多出 {ElephantCardExtra} 只巨像";
        }
    }

    public static void ApplyOffer(BuffOffer offer)
    {
        ApplyPlayer(offer.playerId, offer.playerValue, offer.playerValue2);
        ApplyEnemy(offer.enemyKind, offer.enemyId, offer.enemyValue);

        // 【P3-14 · C 方案】象卡：代价立刻兑现 —— 额外多放象
        if (offer.enemyKind == EnemyKind.Elephant && LevelDirector.instance != null)
            LevelDirector.instance.RequestExtraKind(EnemyKind.Elephant, ElephantCardExtra);
    }

    public static void ApplyPlayer(PlayerBuffId id, float value, float value2 = 0f)
    {
        switch (id)
        {
            case PlayerBuffId.Damage:
                Player.damageMul *= 1f + value / 100f;
                break;
            case PlayerBuffId.FireRate:
                Player.fireRateMul *= 1f + value / 100f;
                break;
            case PlayerBuffId.MaxHp:
                Player.maxHpBonus += Mathf.RoundToInt(value);
                FindPlayer()?.AddMaxHealth(Mathf.RoundToInt(value));
                break;
            case PlayerBuffId.Speed:
                Player.speedMul *= 1f + value / 100f;
                break;
            case PlayerBuffId.Projectile:
                Player.projectileMul *= 1f + value / 100f;
                break;
            case PlayerBuffId.Regen:
                // 封顶（见 RegenFractionCap 注释）。到顶后这张卡就不再有收益，
                // 后续应在 RollThreeOffers 里把已满项排除，别让玩家抽到废卡。
                Player.regenFraction = Mathf.Min(RegenFractionCap, Player.regenFraction + value / 100f);
                FindPlayer()?.AddRegenFraction(value / 100f);
                break;
            case PlayerBuffId.Armor:
                int armor = Mathf.RoundToInt(value);
                Player.armor += armor;
                FindPlayer()?.AddArmor(armor);
                break;
            case PlayerBuffId.Cost:
                Player.costMul *= Mathf.Max(0.05f, 1f - value / 100f);
                break;
            case PlayerBuffId.Lifesteal:
                Lifesteals.Add(new LifestealStack
                {
                    needed = Mathf.Max(1, Mathf.RoundToInt(value)),
                    heal = Mathf.Max(1, Mathf.RoundToInt(value2)),
                    count = 0
                });
                break;
            case PlayerBuffId.Freeze:
                float slow = value / 100f;
                Player.freezeSlow = 1f - (1f - Player.freezeSlow) * (1f - slow);
                Player.freezeSlow = Mathf.Min(0.8f, Player.freezeSlow);
                break;
        }
    }

    public static void NotifyEnemyKilled()
    {
        if (Lifesteals.Count == 0)
            return;

        PlayerHealth p = FindPlayer();
        if (p == null || p.ispd)
            return;

        for (int i = 0; i < Lifesteals.Count; i++)
        {
            LifestealStack stack = Lifesteals[i];
            stack.count++;
            if (stack.count >= stack.needed)
            {
                stack.count = 0;
                p.Heal(stack.heal);
            }
        }
    }

    public static void ApplyEnemy(EnemyKind kind, EnemyBuffId id, float value)
    {
        var s = Get(kind);
        s.buffLayers++;                       // 【P2-A2】记录"这类敌人被强化过几次"
        s.layers[(int)id]++;                  // 【P2-C2】同时记明细（进化板/卡片显示层数用）
        switch (id)
        {
            case EnemyBuffId.Hp:
                s.hpMul *= 1f + value / 100f;
                ApplyHpToLive(kind, 1f + value / 100f);   // 【P2-A1】即时生效
                break;
            case EnemyBuffId.Damage:
                s.dmgMul *= 1f + value / 100f;
                break;
            case EnemyBuffId.Speed:
                s.speedMul *= 1f + value / 100f;
                break;
            case EnemyBuffId.Size:
                s.sizeMul *= 1f + value / 100f;
                ApplySizeToLive(kind, 1f + value / 100f); // 【P2-A1】即时生效
                break;
            case EnemyBuffId.Spawn:
                s.spawnMul *= 1f + value / 100f;
                break;
            case EnemyBuffId.FirstHit:
                float incoming = value / 100f;
                s.firstHitReduce = 1f - (1f - s.firstHitReduce) * (1f - incoming);
                s.firstHitReduce = Mathf.Min(0.95f, s.firstHitReduce);
                break;
            case EnemyBuffId.Split:
                s.splitCount += 1;
                break;
        }

        RefreshMarkers(kind);                 // 【P2-A2】场上同类敌人立刻刷新标记
    }

    /// 【P2-A2 · 2026-10-02】把"这类敌人被强化了"变成战局里看得见的东西
    /// （亮点三「敌人即风险标签」的兜现：颜色越红 = 被强化越多）。
    static void RefreshMarkers(EnemyKind kind)
    {
        var all = UnityEngine.Object.FindObjectsOfType<EnemyHealth>();
        for (int i = 0; i < all.Length; i++)
        {
            var e = all[i];
            if (e == null || e.isdead || e.kind != kind)
                continue;
            e.RefreshTint();
        }
    }

    /// 【P2-A1 · 2026-10-02】生命/体积原本只在 EnemyHealth.Start() 里读 →
    /// 只有"新刷出来"的敌人才变强，场上已有的老怪不变
    /// （玩测实测："老怪感觉不到变化、新怪稍显更硬"）。
    /// 这里把增量立刻补给场上同类活体，让 4 种体感型副作用的生效时机一致。
    static void ApplyHpToLive(EnemyKind kind, float mul)
    {
        var all = UnityEngine.Object.FindObjectsOfType<EnemyHealth>();
        for (int i = 0; i < all.Length; i++)
        {
            var e = all[i];
            if (e == null || e.isdead || e.kind != kind)
                continue;
            e.ScaleCurrentHp(mul);
        }
    }

    static void ApplySizeToLive(EnemyKind kind, float mul)
    {
        var all = UnityEngine.Object.FindObjectsOfType<EnemyHealth>();
        for (int i = 0; i < all.Length; i++)
        {
            var e = all[i];
            if (e == null || e.isdead || e.kind != kind)
                continue;
            e.ScaleSize(mul);
        }
    }

    static PlayerHealth FindPlayer()
    {
        return UnityEngine.Object.FindObjectOfType<PlayerHealth>();
    }

    static void Shuffle<T>(T[] arr)
    {
        for (int i = arr.Length - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T tmp = arr[i];
            arr[i] = arr[j];
            arr[j] = tmp;
        }
    }

    static void Shuffle<T>(System.Collections.Generic.List<T> arr)
    {
        for (int i = arr.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            T tmp = arr[i];
            arr[i] = arr[j];
            arr[j] = tmp;
        }
    }
}
