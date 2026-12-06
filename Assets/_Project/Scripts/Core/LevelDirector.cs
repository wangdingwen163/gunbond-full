using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【P2.5-82 · P3-01】关卡导演：把「无限刷怪」改成一条有节奏、能打完的关卡线。
///
/// 关卡线（全部数值挂 Inspector，随时可调）：
///   准备(3s) -> 第1波 -> 强化① -> 第2波 -> 强化② -> 第3波 -> 强化③ -> 小Boss -> 结算
///
/// 为什么要有它（P3-01 的缺口）：
///   原来 enemymanager 上挂 3 个 EnemySpawner（2s / 5s / 10s）**无限刷**，
///   没有开始、没有高潮、没有结束，玩家永远打不完一局。垂直切片要的是一条能走完的线。
///
/// 和旧系统的关系：
///   * 本组件装在 enemymanager 上，把三个 EnemySpawner 关掉（无限刷怪不再跑），
///     但**继续沿用它们的预制体 / 外观变体 / 出生点 / 登场方式**，不重复配置资产。
///   * useDirector = false 时自动把三个 EnemySpawner 打开，退回旧行为（安全阀）。
///   * 「敌人被强化」那套动态平衡完全保留：强化节点的三选一还是 BuffRuntime/BuffChoiceUI。
/// </summary>
public class LevelDirector : MonoBehaviour
{
    public enum Phase { Idle, Prepare, Fighting, Upgrade, Boss, Result }

    [System.Serializable]
    public class WaveDef
    {
        public string name = "第 1 关 · 波 1";
        public int level = 1;       // 【P3-12】这一波属于第几关（1 基）—— 一关的最后一波才开休整面板
        public int fast = 5;        // 小骷髅（EnemyKind.Bunny）
        public int tank = 0;        // 中骷髅（EnemyKind.Bear）
        public int big = 0;         // 大骷髅（EnemyKind.Elephant）
        public float window = 8f;   // 这一波摊在多长时间里放出来
        public bool upgradeAfter = true;

        // 【P4-2 · B1】行为原型构成（只改"谁出场"，不改只数、不改血量）。
        //   留空 = 走 Req(kind) 的老逻辑（随机换皮）。池子必须属于同一个 kind 桶：
        //   兔桶 Grunt/Runner ｜ 熊桶 Bulwark/Caster/Summoner ｜ 象桶 Behemoth
        public EnemyRole[] rosterFast;
        public EnemyRole[] rosterTank;
        public EnemyRole[] rosterBig;

        // 【P4-2 · B2】本波额外塞几只术士（从 tank 桶里拆，不额外加只数）。
        //   试水用：先只在第 3 波上 1 只，看会不会把战斗节奏打崩。
        public int caster;

        // 【P4-2 · B3】本波额外塞几只召唤者（同样从 tank 桶拆，不加只数/血量）。
        public int summoner;

        /// <summary>【2026-11-14 · 4a②甲】**守卫长专属波**：这一波不出小怪，只出守卫长。
        ///   原来守卫长被 AddCaptain 塞进“本关最后一波”的同一个刷怪队列 → 清场时混着一堆小怪，
        ///   单枪打守卫长最快 15s、AR 要 30s，还要分心清小怪 → 超时根源。</summary>
        public bool captainWave;
    }

    /// <summary>【P4-4 · 2a】一层的定义。
    ///   此前「3 关」的差异只有 levelSpeedStep（每关移速 +8%），玩家感知不到「换了一层」。
    ///   现在把「名字 / 副标题 / 守卫长 / 色温」收到这里；波的分组仍由 WaveDef.level 决定。</summary>
    [System.Serializable]
    public class LevelDef
    {
        public string name = "第 1 关";
        public string subtitle = "";
        public EnemyRole emphasis = EnemyRole.Grunt;
        /// <summary>本层末是否出守卫长（A2：5 层全出）。</summary>
        public bool hasCaptain = true;
        public int captainVariant = 0;      // 0 盾兵 / 1 术士 / 2 巨像
        public int captainHp = 220;         // 绝对血，不吃乘区
        /// <summary>【2b 色温】环境光与雾的乘色，(1,1,1) = 不动。</summary>
        public Color tint = Color.white;
        /// <summary>本层雾密度；<= 0 表示不改。</summary>
        public float fogDensity = -1f;
    }

    public static LevelDirector instance;

    // 【M4 · 成就】单局统计：守卫长击杀数（ACH_CAPTAIN_ALL）
    public static int captainsKilledThisRun;
    public static void NotifyCaptainKilled()
    {
        if (instance == null) return;
        captainsKilledThisRun++;
        Debug.Log("[M4] 守卫长击杀 " + captainsKilledThisRun + "/5");
    }

    /// <summary>【v0.2e】写进 `[RUN] start ... ver=` 的版本号 —— 以后汇总日志不用再靠文件时间猜版本。
    ///   只追加在日志末尾：`解析日志.py` 的 `start tier=(\d+).*?waves=` 不受影响。</summary>
    public const string RunVersion = "0.2gh29";

    [Header("总开关（关掉 = 退回原来的无限刷怪）")]
    public bool useDirector = true;

    [Header("节奏（秒）")]
    public float prepareTime = 3f;
    public float betweenSpawn = 0.30f;   // 【P3-12】0.55 -> 0.30：出场更密（同时在场 15~25）
    public float betweenWaveGap = 1.2f;  // 【P3-12】同一关内 波与波 之间的短喘息（不给强化）
    public float waveClearDelay = 1.2f;
    public float waveTimeout = 55f;     // 【P3-7】原来 150s -> 0 输出时空转 2.5 分钟；收窄到 55s
    // 【甲·2026-11-01】保底时间：最后一只出场后再给这么多秒。
    //   证据（19:32 局）：L2/L3 超时残留的巨像 nav=on-nav / 路径=有 / 距玩家 8~10m ——
    //   不是卡住，是**血太厚没打完**。deadline 从「开波 +55s」改成「max(开波+55s, 末只出场+25s)」。
    //   新增字段，C# 默认值直接生效（不动已烘死的场景）。
    public float waveSpawnGrace = 25f;

    /// <summary>【2026-11-14 · 4a A甲】守卫长波的**硬限时**（不吃 55s、不吃末只保底、不吃血宽限）。
    ///   为什么：`WaveDef.window` 只是"出场摊派"，对单只守卫长毫无约束 —— 实测五场守卫长
    ///   17~28s 打完，真正限时 55s 根本碰不到，玩家「没感觉」。
    ///   现在：到点没打死 = 守卫长逃脱 → 扣 30 料 + 销毁它 + 提示条，层数照常推进。</summary>
    // 【2026-11-15 · A甲】35 -> 28。依据：第三轮实测 L1 21.1s 打死 / L2 35.0s / L3 35.0s 逃 /
    //   L4 35.0s 逃 / L5 33.7s 打死。鼎文原话「35s 其实时间不短，之所以没在 35s 前杀掉是想看提示词」
    //   → 35s 长到能让人闲着看提示，收到 28s（25~30 的中值）。
    // 【2026-11-15】28 -> 32。依据第三轮实测：L1 21.4 / L2 20.0 / L3 28.6 / L4 24.9 / L5 18.9s
    //   → 28s 会让 L3 差 0.6 秒逃脱，32s 给 3.4s 余量。真值在 Awake 里锁定。
    public float captainWaveTimeout = 32f;

    /// <summary>守卫长逃脱扣的材料</summary>
    public int captainEscapePenalty = 30;
    public float bossTimeout = 120f;    // 【P3-7】首领阶段上限（原来写死 240s）

    [Header("弹药节奏（P3-7 / ISS-23）")]
    // 【M15 · 2026-11-27】这两个字段**已不生效**（场景里烘死过、改默认值无效）。真值见 EconomyTuning。
    [System.Obsolete("见 EconomyTuning.WaveSupplyMin")] public int waveSupply = 10;         // 每波开始补的「料」（材料 = 子弹）—— 【P3-12】现在当「每波最少补给」
    [System.Obsolete("见 EconomyTuning.SupplyPerEnemy")] public float supplyPerEnemy = 1.0f; // 【P3-12】每波补给 = max(waveSupply, 怪数 × 本值)：怪多了弹药跟着涨
    // 【B6】补给补偿乘区：单独一个 non-serialized 字段，避免场景里烘死的 1.0 把新默认值盖掉（B6 实测踩过）
    // 【2026-10-31 · 二轮】10 波后：1.66 -> 2.00 -> **2.05**
    //   波表总量 241 只 / 3340 血 → 283 只 / 4000 血（+17.4% 只数、+19.8% 血）
    //   按 B1 以来的口径「改总量必须补料」：料/血 比从 492/3340 = 0.1473 对齐到 591/4000 = 0.1478
    // 【2026-11-14 · 4a④】经济收紧：2.05 → **1.2**。原 2.05 是“改波表就补料”的一次性补偿，
    //   但 4a-4 实测“没有一把因为料不够而卡住”→ 说明经济从来不是瓶颈，反而太宽。
    //   收到 1.2 后，料要真的用在刀刃上（SG 的料耗感才会出来）。
    [System.NonSerialized] public float supplyB6Mul = 1.2f;

    /// <summary>【4a A甲·2】守卫长逃脱前的预警：剩这么多秒时喊一次</summary>
    public float captainWarnSeconds = 6f;
    bool captainWarned;

    /// <summary>【4a 2026-11-15】守卫长逃脱的说明，交给休整面板显示（提示条会被面板挂起）</summary>
    string escapeNote;

    /// <summary>【4a】本局融合次数（结算用）。旧口径只数"图鉴新发现"，图鉴满 30 后永远 0。</summary>
    /// 【2026-11-15 · 修】改静态真值：实例字段在「多实例 / 结算实例不是计数实例」时会丢，
    ///   实测「真合了 3 次 → 结算读 0」。对外仍暴露 fusionsThisRun 属性，读的就是这个静态值。
    static int fusionCountRun;
    public int fusionsThisRun { get { return fusionCountRun; } }

    /// <summary>【2026-11-15 · 丙】用当前枪估算打死巨像长的秒数，给一条能落地的提示。
    ///   只是提示，不进战斗判定；伤害按基础值算（不含局内强化），够用来分"行/不行"。</summary>
    string ElephantCaptainTip(int hp)
    {
        float perShot = 0f, interval = 1f;
        bool ignore = false;
        string gunName = "当前枪";

        var gm = GunManager.instance;
        if (gm != null && gm.CurrentDef != null)
        {
            var d = gm.CurrentDef;
            gunName = string.IsNullOrEmpty(d.displayName) ? d.id : d.displayName;
            perShot = Mathf.Max(d.damage, d.explosionDamage);
            interval = Mathf.Max(0.05f, d.fireInterval);
            ignore = d.ignoreBoneArmor;
        }

        // 【S3·i18n-3 · 2026-11-26】鼎文真机截图：「巨像长 280 血 · 骨甲 −35% · 破片榴弹 约需 36s／限时 32s…」
        //   整句仍是中文 —— 这是运行时拼的提示条，LTexts 扫不到、也没走 L.T。按语言分两套。
        bool en = L.IsEN;
        string head = en ? ("Colossus Captain · " + hp + " HP · bone armor −35%")
                         : ("巨像长 " + hp + " 血 · 骨甲 −35%");
        if (perShot <= 0.01f)
            return head + (en ? " · switch to blast or pierce" : " · 换爆炸/穿透更省劲");

        float eff = ignore ? perShot : Mathf.Max(1f, perShot * (1f - EnemyHealth.BoneArmorReduction));
        int ttk = Mathf.RoundToInt(Mathf.Ceil(hp / eff) * interval);
        float limit = captainWaveTimeout;

        if (ttk > limit * 0.85f)
            return en
                ? (head + " · " + L.T(gunName) + " needs ~" + ttk + "s / limit " + limit.ToString("0")
                   + "s → fuse blast or pierce")
                : (head + " · " + gunName + " 约需 " + ttk + "s／限时 " + limit.ToString("0")
                   + "s → 建议融合爆炸/穿透");
        return en ? (head + " · " + L.T(gunName) + " kills it in ~" + ttk + "s")
                  : (head + " · " + gunName + " 约 " + ttk + "s 可破");
    }

    public void NotifyFusion()
    {
        fusionCountRun++;
        Debug.Log("[FUSION] 实际融合次数 → " + fusionCountRun
            + "（LevelDirector id=" + GetInstanceID() + "）");
    }
    // 【P3-7 治根】波内枯竭交给 FamineGuard 的「危机窗口」（A）；
    //   原先的「饥荒救援 +5/10s」与 A 语义打架，已删除 —— 波间补给是节奏，波内枯竭是张力。
    [Tooltip("枯竭期刷怪提速倍数，由 FamineGuard 运行时改写")]
    public float spawnRateMul = 1f;

    [Header("难度分档（P3-10 · B 类「结构」修正）")]
    [Tooltip("0 = 保守 / 1 = 中 / 2 = 激进；Start 时 ApplyDifficultyTier 会把它写进敌人移速与波间准备时间")]
    [Range(0, 2)] public int difficultyTier = 1;

    /// <summary>【P3-10】三档的敌人移速乘区（Fast 4.4 → 4.4 / 5.28 / 6.07；玩家仍 6.0）。</summary>
    public static readonly float[] TierEnemySpeed = { 1.00f, 1.20f, 1.38f };
    /// <summary>【P3-10】三档的波间准备时间（保守沿用旧的 3s）。</summary>
    public static readonly float[] TierPrepareTime = { 3.0f, 1.6f, 0.8f };
    /// <summary>【P3-12】每往下一关，敌人移速再乘 (1 + step)；第 1 关 = 档位基线。</summary>
    public float levelSpeedStep = 0.08f;

    public static string TierName(int t) { return t == 0 ? "保守" : (t == 1 ? "中" : "激进"); }

    /// <summary>【P3-10】把难度档写进实处：敌人移速乘区 + 波间准备时间。可在局中热切换（DebugPanel F5 / harness）。</summary>
    /// <summary>自测用：GB_TIER=0/1/2 强制难度档（不解锁也能验）</summary>
    static int EnvironmentTierOverride(int fallback)
    {
        string s = System.Environment.GetEnvironmentVariable("GB_TIER");
        int v;
        if (!string.IsNullOrEmpty(s) && int.TryParse(s, out v)) return Mathf.Clamp(v, 0, 2);
        return fallback;
    }

    public void ApplyDifficultyTier(int tier)
    {
        difficultyTier = Mathf.Clamp(tier, 0, 2);
        prepareTime = TierPrepareTime[difficultyTier];
        ApplyLevelSpeed();   // 【P3-12】敌人移速 = 档位基线 × 关号步进
        Trace("难度档 = " + TierName(difficultyTier)
            + "（敌人移速 x" + EnemyMovement.difficultySpeedMul.ToString("F2")
            + " -> Fast " + (4.4f * EnemyMovement.difficultySpeedMul).ToString("F1")
            + " / 玩家 4.8 ｜ 波间准备 " + prepareTime.ToString("F1") + "s）");
    }

    /// <summary>【P3-12】敌人移速乘区 = TierEnemySpeed[档] × (1 + levelSpeedStep×(关-1))；第 1 关 = 档位基线。</summary>
    void ApplyLevelSpeed()
    {
        int lv = 1;
        if (waves != null && waves.Length > 0)
            lv = Mathf.Max(1, waves[Mathf.Clamp(waveIndex, 0, waves.Length - 1)].level);
        // 【四轮 · 2026-10-31】关号移速步进**封顶到第 3 关**。
        //   原式 5 层时 L5 = 1.20×(1+0.08×4) = 1.584 → 兔 6.97 m/s，玩家只有 4.8（+45%）：
        //   等于“永远跑不掉”，玩家怎么打都是“不好过”。3 关时代 L3 就是 1.392（+27%）且已被接受。
        //   封顶后 L4/L5 沿用 L3 的速度（≈6.12），不再随层数线性失控。
        int stepLv = Mathf.Min(Mathf.Max(1, lv), 3);
        EnemyMovement.difficultySpeedMul = TierEnemySpeed[difficultyTier] * (1f + levelSpeedStep * (stepLv - 1));
        Trace("分层移速：第 " + lv + " 层 → 乘区 x" + EnemyMovement.difficultySpeedMul.ToString("F3")
            + "（Fast " + (4.4f * EnemyMovement.difficultySpeedMul).ToString("F2") + " / 玩家 4.8）");
    }

    [Header("波次（level 决定它属于第几层；一层的最后一波才开休整面板）")]
    public WaveDef[] waves;

    /// <summary>【2026-10-31 · 二轮】10 波 / 5 层 = 2/2/2/2/2。
    ///
    /// 为什么不用场景里烘的那张 8 波表：`waves` 是场景序列化字段，C# 默认值管不到已存场景
    ///   （实测场景里是 13/2,16/4,18/5/1,21/6/1,23/7/2,25/8/2,28/10/3,30/12/4 = 241 只）。
    ///   所以这里改成 **开局按代码整表重建**，代码是唯一真源（与 `levels` 同一套做法）。
    ///
    /// 改动取向（鼎文反馈「L4/L5 只有 1 波不够」）：
    ///   · 只拆 L4 / L5，L1~L3 的每波只数与窗口**逐字不动**；
    ///   · 拆的时候**保持每秒压力不变**（旧 L4 = 41 只 / 26s = 1.58 只/s；新 = 28/18 + 31/20 = 1.56 + 1.55）；
    ///   · 于是「一层的总时长翻倍」但「同一时刻的压力不变」——是两段战斗，不是两倍强度。
    ///   · 总量 241 → 283（+42，+17%）；【四轮】再回落到 **233**（L4/L5 只砍 fast 桶）。
    ///   · 【四轮】L4/L5 “不好过”的双主因：① 关号移速步进在 5 层下失控到 +45%（已在
    ///     ApplyLevelSpeed 里封顶到第 3 关）；② 每秒压力仍偏高 → L4 1.43→1.23、L5 1.50→1.31。
    /// </summary>
    static WaveDef[] BuildDefaultWaves()
    {
        // 【42026-11-14 · 4a②甲】波表 10 → **15 波**：每层 = 普通波 ×2 + **守卫长波 ×1**。
        //   只是把守卫长从“末波混排”拆成“自己一波”，**怪物总量、总血量一分不变**。
        return new WaveDef[]
        {
            new WaveDef { level = 1, name = "第 1 关 · 波 1", fast = 13, tank = 2,  big = 0, window = 14f },
            new WaveDef { level = 1, name = "第 1 关 · 波 2", fast = 16, tank = 4,  big = 0, window = 18f },
            new WaveDef { level = 1, name = "第 1 关 · 守卫长", fast = 0, tank = 0, big = 0, window = 20f, captainWave = true },

            new WaveDef { level = 2, name = "第 2 关 · 波 1", fast = 18, tank = 5,  big = 1, window = 20f },
            new WaveDef { level = 2, name = "第 2 关 · 波 2", fast = 21, tank = 6,  big = 1, window = 22f },
            new WaveDef { level = 2, name = "第 2 关 · 守卫长", fast = 0, tank = 0, big = 0, window = 20f, captainWave = true },

            new WaveDef { level = 3, name = "第 3 关 · 波 1", fast = 23, tank = 7,  big = 2, window = 24f },
            new WaveDef { level = 3, name = "第 3 关 · 波 2", fast = 25, tank = 8,  big = 2, window = 24f },
            new WaveDef { level = 3, name = "第 3 关 · 守卫长", fast = 0, tank = 0, big = 0, window = 20f, captainWave = true },

            new WaveDef { level = 4, name = "第 4 关 · 波 1", fast = 11, tank = 5,  big = 1, window = 14f },
            new WaveDef { level = 4, name = "第 4 关 · 波 2", fast = 12, tank = 6,  big = 2, window = 16f },
            new WaveDef { level = 4, name = "第 4 关 · 守卫长", fast = 0, tank = 0, big = 0, window = 20f, captainWave = true },

            new WaveDef { level = 5, name = "第 5 关 · 波 1", fast = 12, tank = 6,  big = 2, window = 15f },
            new WaveDef { level = 5, name = "第 5 关 · 波 2", fast = 13, tank = 7,  big = 2, window = 17f },
            new WaveDef { level = 5, name = "第 5 关 · 守卫长", fast = 0, tank = 0, big = 0, window = 20f, captainWave = true }
        };
    }

    [Header("【P4-4 · 2a】分层")]
    /// <summary>【P4-4】5 层定义。★ 场景里可能被序列化成空数组 → 启动时 EnsureLevels() 兜底重建。</summary>
    public LevelDef[] levels;

    static LevelDef[] BuildDefaultLevels()
    {
        var a = new LevelDef[5];
        a[0] = new LevelDef { name = "石桥", subtitle = "只有近战：先把走位和补弹练熟",
            emphasis = EnemyRole.Grunt, captainVariant = 0, captainHp = 220, tint = Color.white };
        // 【2026-10-31 · 二轮】L2~L5 改「春夏秋冬」：光色 + 空气层（SeasonFx）配套
        a[1] = new LevelDef { name = "弩廊", subtitle = "术士在后排抛弹：不推进就会被耗死",
            emphasis = EnemyRole.Caster, captainVariant = 1, captainHp = 320,
            tint = new Color(0.86f, 1.02f, 0.94f), fogDensity = 0.0145f };   // 春 · 冷青带绿（潮）
        a[2] = new LevelDef { name = "铁墙", subtitle = "盾兵正面减伤：必须绕后或用爆炸",
            emphasis = EnemyRole.Bulwark, captainVariant = 2, captainHp = 420,
            tint = new Color(1.07f, 1.03f, 0.94f), fogDensity = 0.0105f };   // 铁墙：干燥、通透（薄雾 + 暖色浮尘）
        a[3] = new LevelDef { name = "裂谷", subtitle = "巨像冲锋＋召唤补兵：不能站桩清场",
            emphasis = EnemyRole.Behemoth, captainVariant = 2, captainHp = 420,
            tint = new Color(1.12f, 0.91f, 0.74f), fogDensity = 0.0150f };   // 秋 · 暖橙（落叶）
        a[4] = new LevelDef { name = "王座", subtitle = "全种类混编＋首领：三阶段",
            emphasis = EnemyRole.Behemoth, captainVariant = 2, captainHp = 420,
            tint = new Color(0.82f, 0.92f, 1.12f), fogDensity = 0.0155f };   // 王座：冷蓝 + 较厚的冷雾（雪已删，靠雾做「冷」）
        return a;
    }

    void EnsureLevels()
    {
        // 【2026-10-31 · 二轮】★ 教训复用：`levels` 是场景序列化字段，改 C# 默认值动不了已存场景。
        //   五层的名字/副标题/色温/雾全部只写在代码里 → **每次开局都按代码重建**，代码才是唯一真源。
        int before = levels != null ? levels.Length : 0;
        levels = BuildDefaultLevels();
        Trace("【P4-4】levels 按代码重建（原 " + before + " 层）");
    }

    public LevelDef DefOf(int lv)
    {
        if (levels == null || levels.Length == 0) return null;
        int i = Mathf.Clamp(lv - 1, 0, levels.Length - 1);
        return levels[i];
    }

    /// <summary>【2026-10-31 · 二轮】把波表**整表按代码重建**。
    ///   场景里烘的是旧 8 波（241 只）；这里是 10 波（283 只）。
    ///   ★ 老坑：`waves` 是场景序列化数据，改 C# 默认值动不了已存场景；
    ///     上一版只「就地改 level/名字」，这次连只数/窗口一起按代码走 —— 代码才是唯一真源。</summary>
    void EnsureWavePlan()
    {
        int before = waves != null ? waves.Length : 0;
        waves = BuildDefaultWaves();
        Trace("【P4-4】波表按代码重建：" + before + " 波 → " + waves.Length + " 波（5 层 × 3 波：普通×2 + 守卫长×1）");
    }

    [Header("小 Boss")]
    public string bossName = "骷髅巨像";
    public float bossHpMul = 4f;
    /// <summary>【P4-3】首领绝对血量（B5 末只有 160，比第三关守卫长 420 还软）。三阶段门槛 50% / 25%。</summary>
    public int bossHp = 720;
    public float bossScale = 1.45f;
    /// <summary>【P3-14】首领速度乘区。★ 注意：首领是 clone，`EnemyMovement` 的 clone 分支
    ///   会把难度关卡乘区约掉（`nav.speed/mul` 再 `*mul`）⇒ 首领的有效速度 = 3.2 × 本值。
    ///   要「≈8.0 m/s（比玩家 4.8 快 67%）」就写 2.5；写 1.8 只有 5.76（比玩家快 20%）。</summary>
    public float bossSpeedMul = 2.5f;
    public int bossEscortFast = 7;   // 【P3-12】3 -> 7（首领护卫合计 10）
    public int bossEscortTank = 3;   // 【P3-12】1 -> 3

    [Header("HUD")]
    public int hudSortingOrder = 20;

    // ==================== 运行时 ====================
    class SpawnReq
    {
        public GameObject prefab;
        public GameObject[] variants;
        public Transform point;
        public EntranceStyle entrance;
        public bool boss;
        // 【P4-2 · B1】按行为原型指定的出场（hasRole=false 时走老的"随机换皮"逻辑）
        public EnemyRole role = EnemyRole.Grunt;
        public bool hasRole;
        // 【P4-2 · B3】这一只属于哪个数值桶（召唤只允许拉 Bunny 桶，否则总血量会变）
        public EnemyKind kind;
        // 【P4-2 · B6】精英 / 守卫长
        public bool elite;
        public float eliteHpMul = 1f, eliteScaleMul = 1f;
        public int eliteLoot = 1;
        public bool captain;
        public int captainVariant;
        public int captainHp;
    }

    Phase phase = Phase.Idle;
    int waveIndex;
    int waveTotal;
    float phaseEnd;
    float deadline;
    float lastSpawnAt;
    bool deadlineExtended;
    int hpGraceExtends;                       // 【乙】本波已用血量宽限次数
    const int HpGraceMaxExtends = 3;          // 最多延 3 次
    const float HpGraceCap = 20f;             // 单次上限 20s
    float runStartAt;
    int killsAtStart;
    int offersAtStart;
    int fusionAtStart;
    float peakMat;
    bool resultShown;
    EnemyHealth bossRef;
    BossPhase bossPhase;

    // 【P4-2 · B1】每种行为原型"首次出场"打一行日志（自证 role -> prefab 真的接上了）
    readonly HashSet<EnemyRole> roleSeen = new HashSet<EnemyRole>();
    readonly Dictionary<GameObject, EnemyRole> roleCache = new Dictionary<GameObject, EnemyRole>();

    readonly Queue<SpawnReq> queue = new Queue<SpawnReq>();
    /// <summary>【P4-2 · B3 修】召唤预备池：开波时先从队列里扣住的几只兔（10 血 = Minion 血量）。
    ///   为什么必须有：整波按 window 铺开刷完（3-1 的 35 只 24s 就出完），而召唤者从传送口走到
    ///   12~15m 要 8~10s —— 等它就位队列已经空了，实测一轮 3 次召唤有 2 次"拉到 0 只"。
    ///   扣住后总只数/总血量不变：它们只是换了个出场时机（在召唤者脚边出来）。</summary>
    readonly List<SpawnReq> summonReserve = new List<SpawnReq>();
    readonly List<EnemySpawner> spawners = new List<EnemySpawner>();
    /// <summary>【P3-14】象卡代价：选卡时多放出来的象（非战斗期先记着，下一波开场一起排）。</summary>
    readonly Dictionary<EnemyKind, int> pendingExtra = new Dictionary<EnemyKind, int>();

    Font uiFont;
    Sprite white;
    GameObject hudRoot;
    SpacedText waveTitle;      // 【v0.2dz】逐字排版（字距 2）
    SpacedText waveSub;        // 剩余敌人（字距 1）
    // 【v0.2dx】④ 排版：主标题 · 剩余敌人 同一行居中，上下金细线，无底板
    Text dotText;
    Image hairTop, hairBot;
    string lastWaveMain = "", lastWaveSub = "";
    bool waveBossStyle;   // 【v0.2eb】首领战单独一档样式
    GameObject bossBar;
    /// <summary>【v0.2ep】首领血条总宽 —— 之前 800 这个数字散在容器/底座/轨道/分段公式四处，
    ///   改一个漏三个，统一收到这里。缩到 640（-20%）。</summary>
    const float BossBarW = 640f;
    bool hairLogged;
    // 【v0.2ei】A 方案：名字靠左（暖白 · 字距 2 · 1px 描边），数字靠右（19px 三段色）
    SpacedText bossNameLabel;
    Text bossNum;
    Image bossHair;      // 名字与数字之间的渐隐发丝线
    // 【v0.2eg】三阶段血条：800x20 拆三段，段缝 4px，只靠当前段变亮表达阶段
    readonly Image[] bossSegFills = new Image[3];
    readonly Image[] bossSegEdges = new Image[3];   // 每段右缘 1px 金属高光
    float bossSegW;   // 单段步进宽（含缝）
    float bossSegInnerW;   // 单段实际绘制宽（步进 - 缝，缝才是 4px）

    /// <summary>导演的全过程记录（无头试玩时由 harness 取出来看）。</summary>
    [System.NonSerialized] public List<string> trace = new List<string>();
    public bool IsRunning { get { return phase != Phase.Idle && phase != Phase.Result; } }
    public Phase CurrentPhase { get { return phase; } }
    // 【2026-10-28】截图取证用只读状态（不影响任何逻辑）
    public int WaveLevel { get { return (waves != null && waveIndex >= 0 && waveIndex < waves.Length) ? waves[waveIndex].level : 0; } }
    public int WaveNo { get { return waveIndex + 1; } }
    public int WaveTotal { get { return waves != null ? waves.Length : 0; } }

    /// <summary>【2026-10-27 · P0】进入 Upgrade 的时间点（-1 = 未进入）。给看门狗用。</summary>
    [System.NonSerialized] float upgradeSince = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; fusionCountRun = 0; }

    /// <summary>兜底：万一场景里没装，也能自己起来（装了就不重复建）。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null)
            return;
        var go = new GameObject("LevelDirector");
        go.AddComponent<LevelDirector>();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
        // 【2026-11-15 · 修·重要】实测「C# 默认值改成 28，运行起来还是 35」，
        //   而同批 const（巨像封顶 280）生效 → 实例字段被场景/metadata 的旧值覆盖。
        //   Awake 在反序列化之后执行，这里锁定必定生效；以后改节奏参数以这里为准。
        float capBefore = captainWaveTimeout;      // 赋值前的真实值（取证：35 说明被场景/metadata 覆盖）
        int penBefore = captainEscapePenalty;
        captainWaveTimeout = 32f;
        captainEscapePenalty = 30;
        captainWarnSeconds = 6f;
        Debug.Log("[PACE] 守卫长硬限时 赋值前=" + capBefore.ToString("0") + "s → 锁定后 "
            + captainWaveTimeout.ToString("0") + "s · 逃脱罚料 " + penBefore + "→" + captainEscapePenalty
            + " · 预警 " + captainWarnSeconds.ToString("0") + "s");
        HarvestSpawners();
        ApplyDefaultRosters();   // 【P4-2 · B1】
    }

    void Start()
    {
        if (!useDirector)
        {
            for (int i = 0; i < spawners.Count; i++)
                if (spawners[i] != null) spawners[i].enabled = true;
            Trace("useDirector = false -> 退回无限刷怪");
            enabled = false;
            return;
        }

        for (int i = 0; i < spawners.Count; i++)
            if (spawners[i] != null) spawners[i].enabled = false;

        Trace("导演就位：接管 " + spawners.Count + " 个 EnemySpawner（无限刷怪已关）");
        // 【P4-5b】默认难度固定为「保守」—— scene 里序列化的是 1，改 C# 默认值管不到，
        //   所以必须运行时显式写。中/激进靠残响解锁（MetaUnlock.MaxTier）。
        difficultyTier = EnvironmentTierOverride(MetaUnlock.EffectiveTier);
        ApplyDifficultyTier(difficultyTier);   // 【P3-10】
        BuildHud();
    }

    void HarvestSpawners()
    {
        spawners.Clear();
        EnemySpawner[] all = FindObjectsOfType<EnemySpawner>();
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null) spawners.Add(all[i]);
    }

    EnemySpawner SpawnerFor(EnemyKind kind)
    {
        for (int i = 0; i < spawners.Count; i++)
        {
            EnemySpawner s = spawners[i];
            if (s == null || s.enemy == null) continue;
            if (BuffRuntime.DetectKind(s.enemy) == kind) return s;
        }
        for (int i = 0; i < spawners.Count; i++)
            if (spawners[i] != null && spawners[i].enemy != null) return spawners[i];
        return null;
    }

    // ==================== 主循环 ====================
    void Update()
    {
        if (!useDirector) return;

        if (phase == Phase.Idle)
        {
            if (CanStartRun()) StartRun();
            RefreshHud();
            return;
        }

        if (phase == Phase.Result) { RefreshHud(); return; }

        float m = (float)MaterialWallet.mat;
        if (m > peakMat) peakMat = m;

        // 【P3-7 治根】波内枯竭由 FamineGuard 接管（危机窗口 + 判负），这里不再自动救援

        PlayerHealth p = FindObjectOfType<PlayerHealth>();
        if (p != null && p.ispd) { ShowResult(false); return; }

        switch (phase)
        {
            case Phase.Prepare:
                if (Time.time >= phaseEnd) BeginWave();
                break;
            case Phase.Fighting:
                TickWave();
                break;
            case Phase.Upgrade:
                // 【2026-10-27 · P0】之前只问门闩 `IntermissionUI.IsOpen`：
                //   跨场景重载后这个静态值会卡在 true → 导演永久停摆，
                //   而 HUD 在 Upgrade 阶段本来就是隐藏的 ⇒ 屏幕全空、点不动、退不出。
                //   现在问「面板真的活着吗」，再加 8s 看门狗兜底。
                if (IntermissionUI.IsLive)
                {
                    upgradeSince = -1f;
                    imWarned = false;   // 面板正常了，解除报警
                    break;
                }
                if (upgradeSince < 0f) upgradeSince = Time.time;
                // 【铁律·2026-11-01】**永不自动选**。
                //   曾经 3s 兜底选「修补」，把「面板其实没画出来」这个真问题盖住了 ——
                //   玩家看到的是"三选一消失了"。兜底默认值永远比"什么都不做"更危险。
                if (Time.time - upgradeSince > 15f && !imWarned)
                {
                    imWarned = true;
                    Trace("【休整·异常】面板 15s 不在屏上 —— 不自动选，等玩家操作（配 P3-11·状态 日志查渲染）");
                    break;
                }
                if (BuffRuntime.pendingOffers <= 0 && !BuffRuntime.uiOpen) AfterUpgrade();
                break;
            case Phase.Boss:
                TickBoss();
                break;
        }

        RefreshHud();
    }

    /// <summary>【诊断】休整面板异常只报警一次，**永不自动选**。</summary>
    bool imWarned;

    bool CanStartRun()
    {
        // 【v0.2e P0-c】教学切片未完成（前 3 步）不放行 —— 导演停在 Idle，不刷怪
        if (!TutorialSlice.GateOpen) return false;
        if (GameManager.State != GameState.Playing) return false;
        if (CoverUI.IsShowing || GunSelectUI.IsShowing) return false;
        if (PauseMenu.isOpen || BuffRuntime.uiOpen) return false;
        if (ResultScreenUI.isOpen) return false;
        return FindObjectOfType<PlayerHealth>() != null;
    }

    void StartRun()
    {
        // 【v0.2en · 诊断】GB_BANNERTEST=1：开局立刻弹一次换层卡，专用于版面验收
        if (System.Environment.GetEnvironmentVariable("GB_BANNERTEST") == "1")
            LevelBannerUI.Show(2, LevelCount(), "弩廊", "换层提示 · 版面验收", new Color(0.9f, 0.6f, 0.3f));

        TipToast.ResetRun();   // 【修】每局第一次遇敌提示用的运行时记录
        BgmDirector.ResetBossLatch();   // 【v0.2cw】新一局不能还锁着上局的首领曲
        UpgradeManager.ResetTeachRun(); // 【v0.2cy】融合教学：每局教一次

        // 【v0.2dd · 自测】GB_SPLITTEST=1：强制三种敌人都会分裂，用来验收 TempVisual 剥离
        if (System.Environment.GetEnvironmentVariable("GB_SPLITTEST") == "1")
        {
            for (int i = 0; i < 3; i++) BuffRuntime.Get((EnemyKind)i).splitCount = 2;
            Trace("[自测] GB_SPLITTEST：三种敌人 splitCount=2");
        }
        // 【M4 · 成就】单局计数清零
        captainsKilledThisRun = 0;
        PlayerHealth.ResetRunDamage();
        FamineGuard.ResetRunStats();

        runStartAt = Time.time;
        peakMat = (float)MaterialWallet.mat;
        killsAtStart = ScoreBoard.scroes / 10;
        offersAtStart = BuffRuntime.offersGiven;
        fusionAtStart = FusionCodex.Count;
        fusionCountRun = 0;
        waveIndex = 0;
        roleSeen.Clear();
        // 【P4-11 · 2026-11-01】开局先把上一局的环境音停掉。
        //   AmbientDirector 是 DontDestroyOnLoad，StopAll 又从来没被调用过
        //   ⇒ 上一局停在 L2 的雨会跨局、跨菜单一直播（鼎文「开局就有雨声」）。
        AmbientDirector.StopAll();
        EnsureWavePlan();     // 【二轮】波表整表按代码重建（8 波 → 10 波）
        // ★ 必须在这里重填一次 roster：ApplyDefaultRosters 在 Awake 跑过一次，
        //   那时填的是场景里的旧 8 波；上面刚把 waves 换成一整张新表 → roster 全空。
        //   不补这一行的后果（已实测）：所有怪 `hasRole=false` → **一格精英都没有**（日志「精英 0 只」）、术士/召唤者也全没了。
        ApplyDefaultRosters();
        EnsureLevels();       // 【P4-4】levels 兜底
        if (System.Environment.GetEnvironmentVariable("GB_LAYERDUMP") == "1") DumpLayerPlan();
        // 【P4-4 · 自测】GB_STARTLAYER=N 直接从那层第一波开局（验收 5 层色温与休整面板，不用真打通）
        string sl = System.Environment.GetEnvironmentVariable("GB_STARTLAYER");
        if (!string.IsNullOrEmpty(sl))
        {
            int want = 0;
            if (int.TryParse(sl, out want) && want >= 1)
            {
                for (int i = 0; i < waves.Length; i++)
                {
                    if (waves[i].level != want) continue;
                    waveIndex = i;
                    break;
                }
                Trace("[P4-4] GB_STARTLAYER=" + want + " → 从波 " + (waveIndex + 1) + " 开局");
            }
        }
        Debug.Log("[ROLE] 波表 HP 合计 = " + TotalWaveHp()
            + "（B1 只改出场构成、不改 starth，应与改动前完全一致）");
        EconomyTuning.ApplyTier();
        Debug.Log(EconomyTuning.Tag);
        Debug.Log("[RUN] start tier=" + difficultyTier + " waves=" + (waves != null ? waves.Length : 0) + " levels=" + LevelCount() + " ver=" + RunVersion);
        Trace("=== 开局：共 " + LevelCount() + " 关 / " + waves.Length + " 波 + 首领（总怪量 "
            + TotalEnemies() + " 只）===");
        StartPrepare();
    }

    // ============ 【P4-4 · 2b】层间色温（只动环境光与雾，不动材质/曝光/Bloom） ============
    static bool vBaseSaved;
    static Color vSky, vEq, vGround, vFog;
    static float vFogDensity;

    static Light vKey, vFill;
    static Color vKeyBase = Color.white, vFillBase = Color.white;

    void CacheLights()
    {
        var go = GameObject.Find("GUNBOND_KeyLight");
        if (go != null) { vKey = go.GetComponent<Light>(); if (vKey != null) vKeyBase = vKey.color; }
        go = GameObject.Find("GUNBOND_FillLight");
        if (go != null) { vFill = go.GetComponent<Light>(); if (vFill != null) vFillBase = vFill.color; }
        Trace("[P4-4] 层色温：已接管 KeyLight/FillLight 颜色（基准 "
            + vKeyBase.ToString("F2") + " / " + vFillBase.ToString("F2") + "）");
    }

    static Color Mul(Color c, Color k)
    {
        return new Color(Mathf.Clamp01(c.r * k.r), Mathf.Clamp01(c.g * k.g), Mathf.Clamp01(c.b * k.b), c.a);
    }

    void ApplyLevelVisual(int lv)
    {
        if (!vBaseSaved)
        {
            vSky = RenderSettings.ambientSkyColor;
            vEq = RenderSettings.ambientEquatorColor;
            vGround = RenderSettings.ambientGroundColor;
            vFog = RenderSettings.fogColor;
            vFogDensity = RenderSettings.fogDensity;
            vBaseSaved = true;
        }
        LevelDef d = DefOf(lv);
        Color k = d != null ? d.tint : Color.white;
        RenderSettings.ambientSkyColor = Mul(vSky, k);
        RenderSettings.ambientEquatorColor = Mul(vEq, k);
        RenderSettings.ambientGroundColor = Mul(vGround, k);
        RenderSettings.fogColor = Mul(vFog, k);
        RenderSettings.fogDensity = (d != null && d.fogDensity > 0f) ? d.fogDensity : vFogDensity;
        // 【P4-4 · 2b】环境光乘色在实测里几乎看不见（地面亮度由 KeyLight 主导）→ 再叠一层极淡的全屏滤镜。
        //   不碰材质 / 灯光 / PostFx；alpha 很低，只做「这一层偏冷/偏暖」的读感。
        // 【2026-10-31 改法】★ 不再用「全屏淡色遮罩」——那等于给整屏蒙一层雾，黑位被抬高、画面发灰。
        //   改为**直接乘主光颜色**：黑还是黑，对比度不损失，色温一样能读出来。
        if (vKey == null || vFill == null) CacheLights();
        if (vKey != null) vKey.color = Mul(vKeyBase, k);
        if (vFill != null) vFill.color = Mul(vFillBase, k);

        // 【2026-10-31 · 二轮】空气层（雨 / 浮尘 / 落叶）。只加新渲染对象，不碰材质贴图。
        SeasonFx.Apply(lv);
        // 【2026-10-31 · 三轮】分层环境音（雨 / 风+闷雷 / 急风 / 低频空间），音量 = BGM × 0.30
        AmbientDirector.Apply(lv);
    }

    void TraceLevel(int lv)
    {
        LevelDef d = DefOf(lv);
        int first = -1, last = -1;
        for (int i = 0; i < waves.Length; i++)
        {
            if (waves[i].level != lv) continue;
            if (first < 0) first = i;
            last = i;
        }
        int cnt = 0, hp = 0;
        for (int i = 0; i < waves.Length; i++)
        {
            if (waves[i].level != lv) continue;
            cnt += waves[i].fast + waves[i].tank + waves[i].big;
            hp += waves[i].fast * BucketHp(EnemyKind.Bunny) + waves[i].tank * BucketHp(EnemyKind.Bear)
                + waves[i].big * BucketHp(EnemyKind.Elephant);
        }
        Trace("[层] " + lv + "/" + LevelCount() + " " + (d != null ? d.name : "?")
            + "（" + (d != null ? d.subtitle : "") + "）"
            + " ｜ 波 " + (first + 1) + "~" + (last + 1) + " ｜ 只数 " + cnt + " ｜ 总血 " + hp
            + " ｜ 守卫长 " + (d != null && d.hasCaptain ? (d.captainHp + " 血") : "无")
            + " ｜ 色温 (" + (d != null ? d.tint.r.ToString("F2") + "," + d.tint.g.ToString("F2") + "," + d.tint.b.ToString("F2") : "-") + ")");
    }

    /// <summary>【P4-4 · 自测】`GB_LAYERDUMP=1` 时开局直接把 5 层的表打出来（不用真打通）。</summary>
    public void DumpLayerPlan()
    {
        if (waves == null || waves.Length == 0) { Trace("[层dump] waves 为空"); return; }
        int sup = 0;
        for (int lv = 1; lv <= LevelCount(); lv++)
        {
            TraceLevel(lv);
            for (int i = 0; i < waves.Length; i++)
            {
                if (waves[i].level != lv) continue;
                int n = waves[i].fast + waves[i].tank + waves[i].big;
                LevelDef d = DefOf(lv);
                if (waves[i].captainWave && (d == null || d.hasCaptain)) n += 1;
                // 【M15】补给口径统一走 EconomyTuning（场景里烘死的 waveSupply/supplyPerEnemy 不再生效）
                int gs = Mathf.Max(EconomyTuning.WaveSupplyMin,
                    Mathf.RoundToInt(n * EconomyTuning.SupplyPerEnemy * supplyB6Mul));
                sup += gs;
                Trace("    波 " + (i + 1) + "（层内第 " + WaveIndexInLevel(i) + "/" + WaveCountInLevel(i)
                    + "）只数含守卫长 " + n + " → 补给 +" + gs);
            }
        }
        Trace("[层dump] 波内补给合计 " + sup + " ｜ 波表总怪 " + TotalEnemies()
            + " ｜ 波表总血 " + TotalWaveHp() + " ｜ 层数 " + LevelCount());
    }

    void StartPrepare()
    {
        phase = Phase.Prepare;
        ApplyLevelSpeed();   // 【P3-12】进入新关 -> 敌人移速乘区跟着关卡递进
        int lv = waves[waveIndex].level;
        bool sameLevel = waveIndex > 0 && waves[waveIndex - 1].level == lv;
        if (!sameLevel)
        {
            ApplyLevelVisual(lv);
            TraceLevel(lv);
            // 【P4-13 · B7】换层提示：第 1 关不弹（已有选枪卡 + 教学切片卡，横幅属重复噪音）
            //   第 2 关起才弹，作为「换层」唯一锚点。
            if (lv > 1)
            {
                LevelDef bd = DefOf(lv);
                LevelBannerUI.Show(lv, LevelCount(),
                    bd != null ? bd.name : "",
                    bd != null ? bd.subtitle : "",
                    bd != null ? bd.tint : Color.white);
            }
            else
            {
                Debug.Log("[层名] 第 1 关不弹横幅（B7 甲方案）");
            }
        }
        float t = sameLevel ? betweenWaveGap : prepareTime;
        phaseEnd = Time.time + t;
        Trace("准备 " + (waveIndex + 1) + "/" + waves.Length + "：" + waves[waveIndex].name
            + "（第 " + lv + " 关 · 波 " + WaveIndexInLevel(waveIndex) + "/" + WaveCountInLevel(waveIndex)
            + "，敌人 x" + EnemyMovement.difficultySpeedMul.ToString("F2")
            + "，" + t.ToString("F1") + "s 后开始）");
    }

    void BeginWave()
    {
        WaveDef w = waves[waveIndex];
        queue.Clear();

        var list = new List<SpawnReq>();
        // 【P4-2 · B1】按 roster 摊到行为原型上；roster 为空则退回原逻辑（只数/血量都不变）
        // 【P4-2 · B2/B3】caster / summoner 都从 tank 只数里拆（只数/血量都不变，只是"这几只换个身份"）
        int nCaster = Mathf.Clamp(w.caster, 0, w.tank);
        int nSummon = Mathf.Clamp(w.summoner, 0, w.tank - nCaster);
        AddBucket(list, EnemyKind.Bunny, w.fast, w.rosterFast);
        AddBucket(list, EnemyKind.Bear, Mathf.Max(0, w.tank - nCaster - nSummon), w.rosterTank);
        for (int i = 0; i < nCaster; i++) list.Add(ReqRole(EnemyKind.Bear, EnemyRole.Caster, false));
        for (int i = 0; i < nSummon; i++) list.Add(ReqRole(EnemyKind.Bear, EnemyRole.Summoner, false));
        AddBucket(list, EnemyKind.Elephant, w.big, w.rosterBig);

        // 【P3-14】象卡预排的额外敌人
        int extraN = 0;
        foreach (var kv in pendingExtra)
            for (int i = 0; i < kv.Value; i++) { list.Add(Req(kv.Key, false)); extraN++; }
        if (extraN > 0) { Trace("（并入象卡预排 " + extraN + " 只）"); pendingExtra.Clear(); }

        // 【P4-2 · B6】精英 1 换 1（不加只数）+ 关末守卫长（净增 1 只，料由 supplyPerEnemy 补）
        ApplyElites(list, w.level);
        if (w.captainWave) AddCaptain(list, w.level);

        Shuffle(list);
        // 【B6】守卫长可能被 shuffle 到队尾：6s 超时的冒烟局里队列没走完就换波 → 一只都见不到。
        //   挪到队首，保证"每关末尾一定有守卫长"（顺序不影响强度，它本来就是领队冲的）。
        for (int i = 0; i < list.Count; i++)
            if (list[i].captain) { var cap0 = list[i]; list.RemoveAt(i); list.Insert(0, cap0); break; }
        // 【P4-2 · B3】★ 教训：曾试过"把远程/召唤型排到队首先出场"，
        //   实测反效果 —— 它们带头冲锋、20m 外就被点掉，0 开火 0 召唤。
        //   正确解法是「就位冲刺」（见 EnemyKeeperBase.Speed），不改出场顺序。
        for (int i = 0; i < list.Count; i++) queue.Enqueue(list[i]);

        waveTotal = list.Count;
        phase = Phase.Fighting;
        BuffRuntime.combatActive = true;   // 【v0.2fj】战斗中 → 25s 节流生效
        bool capWave = w.captainWave;
        deadline = Time.time + (capWave ? captainWaveTimeout : waveTimeout);
        deadlineExtended = false;
        hpGraceExtends = 0;          // 【乙】本波的血量宽限次数清零
        captainWarned = false;       // 【4a A甲·2】守卫长预警每波重置
        lastSpawnAt = Time.time - 999f;
        float stepNow = Mathf.Max(betweenSpawn, w.window / Mathf.Max(1, waveTotal));
        Trace("开波 " + w.name + "：共 " + waveTotal + " 只，摊在 " + w.window.ToString("F1") + "s 里出场"
            + (waveTotal > 0 ? "（每 " + stepNow.ToString("F2") + "s 一只 ≈ "
                + (1f / Mathf.Max(0.01f, stepNow)).ToString("F1") + " 只/s）" : "")
            + (capWave ? (" ｜【守卫长硬限时 " + captainWaveTimeout.ToString("0") + "s，到点即逃脱 -" + captainEscapePenalty + " 料】") : ""));
        Trace("  来源：" + PointOf(EnemyKind.Bunny) + " 兔 " + w.fast
            + " ｜ " + PointOf(EnemyKind.Bear) + " 熊 " + w.tank
            + " ｜ " + PointOf(EnemyKind.Elephant) + " 象 " + w.big
            + "（本波合计 " + waveTotal + "）");
        TraceRoleComposition(list);
        int sup = Mathf.Max(EconomyTuning.WaveSupplyMin,
            Mathf.RoundToInt(waveTotal * EconomyTuning.SupplyPerEnemy * supplyB6Mul));   // 【M15】
        GrantSupply(sup, w.name + " 开场");

        // 【P4-2 · B3 修】扣住召唤者的口粮（放在只数/血量/构成日志之后，验收基线不变）
        ExtractSummonReserve(nSummon);
    }

    void TickWave()
    {
        // 【P4-2 · B3 修】召唤者都不在了就把预备还回队列（先于清波判定，避免这波永远清不掉）
        ReleaseSummonReserveIfIdle();

        // 【v0.2fi · P0】超时前 3 秒就开始每 2 秒抓一次残留状态。
        //   原版只在 EndWave(timeout) 抓一次，等抓到时代码已经推进到下一波，
        //   看不到"它到底卡了多久、卡住前在干什么"。
        if (Time.time > deadline - 3f && Time.time >= nextLeftoverDump)
        {
            nextLeftoverDump = Time.time + 2f;
            Trace("  [残留·预警] 距结算 " + Mathf.Max(0f, deadline - Time.time).ToString("F1") + "s");
            LeftoverScan(true);
            DumpLeftovers();
        }

        WaveDef w = waves[waveIndex];

        // 【4a A甲·2】守卫长逃离预警：到点前 6 秒喊一次，别让玩家"看着它就消失了"
        if (w.captainWave && !captainWarned && AliveCount() > 0
            && deadline - Time.time <= captainWarnSeconds)
        {
            captainWarned = true;
            float left = Mathf.Max(0f, deadline - Time.time);
            TipToast.ShowNow(L.T("守卫长要跑了！还有 {0} 秒", Mathf.CeilToInt(left)), new Color(1f, 0.55f, 0.30f));
            Trace("【守卫长预警】剩 " + left.ToString("F1") + "s");
        }

        float step = Mathf.Max(betweenSpawn, w.window / Mathf.Max(1, waveTotal))
                     / Mathf.Max(1f, spawnRateMul);   // 【P3-7 A】枯竭期加压刷怪

        if (queue.Count > 0 && Time.time - lastSpawnAt >= step)
        {
            SpawnOne(queue.Dequeue());
            lastSpawnAt = Time.time;
            deadlineExtended = false;      // 退了预备又出新怪 -> 允许按新的末只重算
        }

        // 【甲】保底：队列清空后，结算时间不得早于「末只出场 + waveSpawnGrace」
        if (queue.Count == 0 && !deadlineExtended && !w.captainWave)   // 【4a A甲】守卫长波不吃末只保底
        {
            deadlineExtended = true;
            float need = lastSpawnAt + waveSpawnGrace;
            if (need > deadline)
            {
                Trace("  保底延长：末只出场 " + lastSpawnAt.ToString("F1") + "s → 结算 "
                    + need.ToString("F1") + "s（+" + (need - deadline).ToString("F1") + "s）");
                deadline = need;
            }
        }

        // 【乙 · 2026-11-13 鼎文拍板】超时前按「剩余血量」再给宽限。
        //   实测：10 波里 6 波超时，残留全是 182~420 血的巨像（nav 正常、速度正常，就是打不死）。
        //   固定 55s 时限对着「血量被强化过的巨像」必然不够 —— 按残血补时间，而不是让玩家白等。
        if (queue.Count == 0 && AliveCount() > 0 && !w.captainWave   // 【4a A甲】守卫长波不吃血宽限
            && Time.time > deadline - 0.6f && hpGraceExtends < HpGraceMaxExtends)
        {
            float add = CalcHpGrace();
            if (add > 0.5f)
            {
                deadline += Mathf.Min(add, HpGraceCap);
                hpGraceExtends++;
                Trace("  【乙】超时宽限 +" + Mathf.Min(add, HpGraceCap).ToString("F1") + "s（剩 "
                    + AliveCount() + " 只 · 第 " + hpGraceExtends + "/" + HpGraceMaxExtends + " 次）");
            }
        }

        LeftoverScan();   // 【2026-11-13】运行中每 8s 扫一次（GB_LEFTLOG=1 才打日志）

        if (queue.Count == 0 && AliveCount() == 0 && Time.time - lastSpawnAt > waveClearDelay)
            EndWave(false);
        else if (!FamineGuard.isFamine && Time.time > deadline)   // 【P3-7 A】枯竭期间波不推进，保证窗口完整
        {
            // 【v0.2gg · 2026-11-20】守卫长波：队长已死 + 队列已空 ⇒ 到点改判「清波」，不判超时。
            //   实机：守卫长早被打死，但 2 只巨像（移速 3.81）从 40.7 米外走过来要 10s+，
            //   32s 硬限时到点照样判超时 ⇒ 白丢一张强化卡（[P3-11] 本波超时，强化不可选）。
            //   残留小怪不销毁，照旧留给下一波。
            if (w.captainWave && queue.Count == 0 && !CaptainAlive())
            {
                Trace("【守卫长已死】到点改判清波：残留 " + AliveCount() + " 只小怪留给下一波（不吞强化卡）");
                EndWave(false);
            }
            else EndWave(true);
        }
    }

    /// <summary>【v0.2gg】场上还有活着的守卫长吗（与 EndWave 的逃脱判定同一口径）。</summary>
    bool CaptainAlive()
    {
        var all = EnemyHealth.All;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyHealth e = all[i];
            if (e == null || e.isdead) continue;
            if (e.GetComponent<EnemyCaptain>() != null) return true;
        }
        return false;
    }

    /// <summary>【乙】按剩余活怪的血量估「还需要多久」：小怪 2s / 中怪 4s / 巨像 8s。</summary>
    float CalcHpGrace()
    {
        var all = EnemyHealth.All;
        float sum = 0f;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyHealth e = all[i];
            if (e == null || e.isdead) continue;
            int hp = e.starth;
            sum += hp <= 50 ? 2f : (hp <= 150 ? 4f : 8f);
        }
        return sum;
    }

    /// <summary>【取证】超时后还剩 1~4 只 —— 打印它们卡在哪：坐标 / 距玩家 / NavMesh 状态 / 有没有路径。
    ///   判读：`OFF-NAV` = 掉出导航网格（卡墙/卡地形）；`无路径` = 被挡住；都正常但距离一直不变 = 卡几何。</summary>
    float nextLeftoverDump;

    // 【2026-11-13 · 第 2 批】静止时长跟踪：每 8s 扫一次位置，位置没动的累加一格。
    //   这样不用给每个敌人加 Update（几百个敌人时那是实打实的开销）。
    static readonly System.Collections.Generic.Dictionary<int, Vector3> leftLastPos
        = new System.Collections.Generic.Dictionary<int, Vector3>();
    static readonly System.Collections.Generic.Dictionary<int, int> leftStill
        = new System.Collections.Generic.Dictionary<int, int>();
    float leftScanAt;
    const float LeftScanGap = 8f;
    static bool leftSelfDone;

    /// <summary>【2026-11-13】定期扫描：位置连续不变就累加「静止格数」，并给每个残留一句归因。</summary>
    void LeftoverScan(bool force = false)
    {
        if (!force && Time.time - leftScanAt < LeftScanGap) return;
        leftScanAt = Time.time;

        bool log = force || System.Environment.GetEnvironmentVariable("GB_LEFTLOG") == "1";
        EnemyHealth[] all = FindObjectsOfType<EnemyHealth>();
        int stuck = 0;

        // 【自测】GB_LEFTSELFTEST=1：把第一只敌人的导航关掉，制造一个「真·卡住」的样本，
        //   验证「静止时长累积 + 归因判定」这条链路真的会报出来（不是空转）。
        if (!leftSelfDone && System.Environment.GetEnvironmentVariable("GB_LEFTSELFTEST") == "1")
        {
            for (int i = 0; i < all.Length; i++)
            {
                EnemyHealth e0 = all[i];
                if (e0 == null || e0.isdead || !e0.gameObject.activeInHierarchy) continue;
                var na = e0.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (na != null) { na.enabled = false; leftSelfDone = true;
                    Trace("[滞留·自测] 已关掉 " + e0.name + " 的导航 → 下一轮扫描应判为「导航被关」"); }
                break;
            }
        }

        for (int i = 0; i < all.Length; i++)
        {
            EnemyHealth e = all[i];
            if (e == null || !e.gameObject.activeInHierarchy || e.isdead) continue;
            int id = e.GetInstanceID();
            Vector3 p = e.transform.position;

            Vector3 prev;
            bool moved = true;
            if (leftLastPos.TryGetValue(id, out prev)) moved = (p - prev).sqrMagnitude > 0.09f;   // >0.3m
            leftLastPos[id] = p;

            int s0;
            leftStill.TryGetValue(id, out s0);
            s0 = moved ? 0 : s0 + 1;
            leftStill[id] = s0;

            if (!moved && s0 >= 1) stuck++;

            if (log && !moved && s0 >= 1)
            {
                var nav = e.GetComponent<UnityEngine.AI.NavMeshAgent>();
                EnemyRoleTag rt = e.GetComponent<EnemyRoleTag>();
                string why = Classify(e, nav);
                Trace("  [滞留] " + e.name
                    + " 静止≈" + (s0 * LeftScanGap).ToString("F0") + "s"
                    + " hp=" + e.starth + "/" + e.maxHp
                    + " 距玩家=" + Vector3.Distance(p, PlayerPos()).ToString("F1")
                    + " nav=" + (nav != null ? (nav.enabled ? (nav.isOnNavMesh ? "on-nav" : "OFF-NAV") : "disabled") : "无")
                    + " 路径=" + (nav != null ? nav.pathStatus.ToString() : "-")
                    + " 剩余=" + (nav != null && nav.hasPath ? nav.remainingDistance.ToString("F1") + "m" : "-")
                    + " 角色=" + (rt != null ? rt.role.ToString() : "无")
                    + " → 判定=" + why);
            }
        }

        if (log && stuck > 0 && !force)
            Trace("  [滞留·汇总] 场上静止 " + stuck + " 只（扫描间隔 " + LeftScanGap + "s）");
    }

    static Vector3 PlayerPos()
    {
        PlayerHealth p = FindObjectOfType<PlayerHealth>();
        return p != null ? p.transform.position : Vector3.zero;
    }

    /// <summary>【2026-11-13】把「为什么不动」归成一类，别让人对着一堆数字猜。</summary>
    string Classify(EnemyHealth e, UnityEngine.AI.NavMeshAgent nav)
    {
        if (nav == null) return "无 NavMeshAgent（不该出现）";
        if (!nav.enabled) return "导航被关（异常）";
        if (!nav.isOnNavMesh) return "掉出 NavMesh（卡墙/卡边）";
        if (nav.pathStatus == UnityEngine.AI.NavMeshPathStatus.PathInvalid) return "寻路失败（目标不可达）";
        if (nav.pathStatus == UnityEngine.AI.NavMeshPathStatus.PathPartial) return "只找到部分路径（被隔断）";
        if (!nav.hasPath) return "没有路径（可能刚到/在等）";
        if (nav.remainingDistance > 40f) return "离目标极远（掉队）";
        return "正常行进中被你抓到了这一帧";
    }

    void DumpLeftovers()
    {
        PlayerHealth p = FindObjectOfType<PlayerHealth>();
        Vector3 pp = p != null ? p.transform.position : Vector3.zero;
        EnemyHealth[] all = FindObjectsOfType<EnemyHealth>();
        int n = 0;
        for (int i = 0; i < all.Length; i++)
        {
            EnemyHealth e = all[i];
            if (e == null || !e.gameObject.activeInHierarchy) continue;
            // 【P4-13 修·负数血】尸体（isdead）不进残留清单：
            //   它已经不参与 AliveCount / 清波判定，只是还没下沉完。
            //   之前把它一起列出来（hp=0 / hp=-1 + nav=disabled），排查时会被当成"卡住的怪"。
            if (e.isdead) continue;
            n++;
            if (n > 8) continue;

            var nav = e.GetComponent<UnityEngine.AI.NavMeshAgent>();
            string navS = "无";
            string pathS = "-";
            if (nav != null)
            {
                navS = !nav.enabled ? "disabled" : (nav.isOnNavMesh ? "on-nav" : "OFF-NAV");
                pathS = nav.hasPath ? "有" : "无";
            }
            UnityEngine.AI.NavMeshHit hit;
            bool near = UnityEngine.AI.NavMesh.SamplePosition(e.transform.position, out hit, 3f, UnityEngine.AI.NavMesh.AllAreas);

            string hpS = e.maxHp > 0 ? ((100 * e.starth / e.maxHp) + "%") : "?";
            string spdS = nav != null ? nav.velocity.magnitude.ToString("F2") : "-";
            int s0; leftStill.TryGetValue(e.GetInstanceID(), out s0);
            Trace("  [残留] " + e.name
                + " hp=" + e.starth + "/" + e.maxHp + "(" + hpS + ")"
                + " pos=" + e.transform.position.ToString("F1")
                + " 距玩家=" + Vector3.Distance(e.transform.position, pp).ToString("F1")
                + " nav=" + navS
                + " 速度=" + spdS
                + " 路径=" + pathS
                + " 离网格=" + (near ? hit.distance.ToString("F2") + "m" : ">3m")
                + " 静止≈" + (s0 * LeftScanGap).ToString("F0") + "s"
                + " 路径状态=" + (nav != null ? nav.pathStatus.ToString() : "-")
                + " 角色=" + (e.GetComponent<EnemyRoleTag>() != null ? e.GetComponent<EnemyRoleTag>().role.ToString() : "无")
                + " → " + Classify(e, nav));
        }
        Trace("  [残留] 合计 " + n + " 只（最多列 8 只）");
    }

    void EndWave(bool timeout)
    {
        WaveDef w = waves[waveIndex];
        Trace((timeout ? "【超时】" : "清波 ") + w.name + "（场上还剩 " + AliveCount() + " 只）");
        if (timeout && AliveCount() > 0) DumpLeftovers();

        // 【4a A甲】守卫长逃脱：25s 内没打死 → 扣料 + 它撤场，层数照常推进
        if (timeout && w.captainWave)
        {
            // 【2026-11-15 · 修】先确认场上**真有活着的守卫长**。
            //   实机数据：L2 那次超时是「波 2 残留 1 只小怪」拖到点，守卫长早被打死了，
            //   结果照样扣了 30 料（日志 `【守卫长逃脱】撤离 0 只`）—— 不能这么罚。
            int aliveCap = 0;
            var scanAll = EnemyHealth.All;
            for (int i = 0; i < scanAll.Count; i++)
            {
                var e2 = scanAll[i];
                if (e2 == null || e2.isdead) continue;
                if (e2.GetComponent<EnemyCaptain>() != null) aliveCap++;
            }
            if (aliveCap == 0)
            {
                Trace("【守卫长逃脱】跳过罚料：场上无守卫长（残留小怪 " + AliveCount() + " 只才是超时原因）");
                goto skipEscape;
            }

            if (MaterialWallet.mat > 0)
            {
                decimal before = MaterialWallet.mat;
                MaterialWallet.mat = System.Math.Max(0m, MaterialWallet.mat - captainEscapePenalty);
                Trace("【守卫长逃脱】材料 " + ((long)before) + " -> " + ((long)MaterialWallet.mat)
                      + "（-" + captainEscapePenalty + "）");
            }
            int n = 0;
            var all = EnemyHealth.All;
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var e = all[i];
                if (e == null || e.isdead) continue;
                if (e.GetComponent<EnemyCaptain>() == null) continue;
                e.transform.position += Vector3.up * 200f;   // 挪出战场，避免它继续追人
                Object.Destroy(e.gameObject);
                n++;
            }
            Trace("【守卫长逃脱】撤离 " + n + " 只");
            // 【2026-11-15】不再用提示条：逃脱必然紧接休整面板，而面板会把提示条挂起
            //   → 实机表现为「到了下一关才看到」。改成写进休整面板的副标题（宿主就在眼前）。
            escapeNote = L.T("守卫长逃脱 · 材料 -{0}", captainEscapePenalty);
        }
        skipEscape: ;

        // 【P3-10】② 超时**不再白送**强化；【P3-12】③ 只有「这一关的最后一波」才开休整面板。
        bool levelEnd = IsLevelEnd(waveIndex);
        // 【M4 · 成就】本层无伤（必须在清零之前判）
        if (levelEnd)
        {
            if (PlayerHealth.DamageTakenThisFloor == 0) Achievements.UnlockFloorClean();
            PlayerHealth.ResetFloorDamage();
        }
        // 【甲·2026-11-01】超时也开休整面板（原来超时=整个面板跳过，L3/L4/L5 一次休整都没有）。
        //   惩罚改成"强化不可选"，补给/修补照给 —— 不掉血进下一关。
        if (levelEnd)
        {
            phase = Phase.Upgrade;
            BuffRuntime.combatActive = false;   // 【v0.2fj】休整期 → 卡片不再被 25s 节流拆散
            IntermissionUI.EnsureExists();                      // 【P3-11 · 小改】关间休整
            string note = escapeNote;
            escapeNote = null;
            if (IntermissionUI.instance != null)
                IntermissionUI.instance.Open(waves[waveIndex].level - 1, LevelCount(), !timeout, note);
            else BuffRuntime.GrantOffer();                      // 兜底：面板没建起来就按老规矩白送
            Trace("-> 关间休整（第 " + waves[waveIndex].level + " 关 / 共 " + LevelCount() + " 关）");
        }
        else
        {
            if (timeout && levelEnd) Trace("-> 【超时】不送强化（P3-10）");
            NextWaveOrBoss();
        }
    }

    void AfterUpgrade()
    {
        Trace("强化结束");
        // 【v0.2cu】休整面板会给 Time.timeScale = 0；只要有任何路径绕过 IntermissionUI.Pick
        //   （调试直选 / 自动验收 / 以后新增的快捷键），时间就会永久停在 0，后面的
        //   「准备 3/10」按游戏时间倒计时 —— 永远不走，整局卡死。这里做单点兜底。
        if (IntermissionUI.instance != null) IntermissionUI.instance.Close();
        else PauseHub.ForceResume("休整兜底：面板不存在");
        IntermissionUI.IsOpen = false;
        BuffRuntime.uiOpen = false;
        NextWaveOrBoss();
    }

    void NextWaveOrBoss()
    {
        waveIndex++;
        if (waveIndex < waves.Length) StartPrepare();
        else StartBoss();
    }

    /// <summary>【2026-10-27】调试直通：跳过全部波次直接进首领战。
    ///   仅供 `GB_BOSSSKIP=1` 使用（鼎文要 30 秒验三阶段/处决窗口，否则得先打通三关）。</summary>
    public void DebugStartBossNow()
    {
        if (waves != null && waves.Length > 0) waveIndex = waves.Length - 1;
        queue.Clear();
        summonReserve.Clear();
        if (IntermissionUI.instance != null) IntermissionUI.instance.Close();
        IntermissionUI.IsOpen = false;
        BuffRuntime.uiOpen = false;
        // 【2026-10-27】鼎文实测：直通过去只有 10 料，打不动。给一个够打完 720 血的弹药池
        //   720 血 / AR 约 0.18 料一发 × 5 伤 ≈ 26 料理论值，留 10 倍余量给手残与被盾消耗。
        GrantSupply(260, "GB_BOSSSKIP 直通补给");
        StartBoss();
    }

    void StartBoss()
    {
        phase = Phase.Boss;
        queue.Clear();
        summonReserve.Clear();
        var list = new List<SpawnReq>();
        for (int i = 0; i < bossEscortFast; i++) list.Add(Req(EnemyKind.Bunny, false));
        for (int i = 0; i < bossEscortTank; i++) list.Add(Req(EnemyKind.Bear, false));
        Shuffle(list);
        for (int i = 0; i < list.Count; i++) queue.Enqueue(list[i]);

        SpawnOne(Req(EnemyKind.Elephant, true));
        lastSpawnAt = Time.time;
        deadline = Time.time + bossTimeout;
        GrantSupply(EconomyTuning.WaveSupplyMin, "首领战");   // 【M15】
        Trace("首领登场：" + bossName + "（hp x" + bossHpMul.ToString("F1")
            + " / 体型 x" + bossScale.ToString("F2") + "，护卫 " + list.Count + " 只）");

        // 【v0.2cx】登场重音：BGM 换轨在混战里会被枪声/爆炸淹没（鼎文两轮都听不出），
        //   用一次性的 2.4s 重音做「一耳朵」的锚点。不循环，走 SfxVolume。
        AudioClip sting = Resources.Load<AudioClip>("GUNBOND/SFX_BossSting");
        if (sting != null) AudioManager.PlayOneShot(sting, 0.95f);
        else Debug.Log("[BOSS] 登场重音缺失：GUNBOND/SFX_BossSting");
    }

    void TickBoss()
    {
        if (queue.Count > 0 && Time.time - lastSpawnAt >= 1.1f)
        {
            SpawnOne(queue.Dequeue());
            lastSpawnAt = Time.time;
        }

        bool bossDown = bossRef == null || bossRef.isdead;
        if (bossDown && queue.Count == 0)
            ShowResult(true);
        else if (!FamineGuard.isFamine && Time.time > deadline)
        {
            // 【P3-7 治根】原先超时判**胜** —— 等于「打不动首领也能通关」。
            //   改成判负：没有击败首领就是没打完。
            Trace("【超时】首领未被击败");
            ShowResultWithSubtitle(false, "首领未被击败 · 超时", true);
        }
    }

    // ==================== 生成 ====================
    SpawnReq Req(EnemyKind kind, bool boss)
    {
        var r = new SpawnReq();
        r.boss = boss;
        EnemySpawner s = SpawnerFor(kind);
        if (s != null)
        {
            r.prefab = s.enemy;
            r.variants = s.variants;
            r.point = s.point != null ? s.point.transform : null;
            r.entrance = s.entrance;
        }
        r.kind = kind;
        if (r.point == null) r.point = transform;
        return r;
    }

    // ==================== 【P4-2 · B1】行为原型（EnemyRole）====================

    /// <summary>默认构成：只在 WaveDef.roster 为空时填（waves 是场景序列化数据）。
    ///   ★ 只填空的，绝不覆盖场景/Inspector 里已经配好的。</summary>
    void ApplyDefaultRosters()
    {
        if (waves == null) return;
        for (int i = 0; i < waves.Length; i++)
        {
            WaveDef w = waves[i];
            if (w == null) continue;
            if (w.rosterFast == null || w.rosterFast.Length == 0) w.rosterFast = DefaultFastRoles();
            if (w.rosterTank == null || w.rosterTank.Length == 0) w.rosterTank = DefaultTankRoles(w.level);
            if (w.rosterBig == null || w.rosterBig.Length == 0) w.rosterBig = DefaultBigRoles();
            // 【P4-2 · B2】术士只数（从 tank 桶里拆，**不加只数、不加血量**）。
            //   实测：一只 20 血术士 0.8s 内就被打死，死前只来得及打 1 发（8 点）。
            //   所以压力只能靠"数量"，不能靠"更肉" —— 加血会破 3340 的总血量预算。
            if (w.caster <= 0) w.caster = CasterCountForWave(i);
            if (w.summoner <= 0) w.summoner = SummonerCountForWave(i);
        }
        Trace("role 构成表：兔=Grunt+Runner ｜ 熊=L1 Bulwark / L2 +Caster / L3 +Summoner ｜ 象=Behemoth");
    }

    /// <summary>【P4-2 · B3】每波召唤者只数：第 3 关才上（前两关先让玩家熟悉术士）。</summary>
    int SummonerCountForWave(int waveIndex)
    {
        int lv = LevelOfWave(waveIndex);
        int k = WaveNoInLevel(waveIndex);
        if (lv <= 2) return 0;
        if (lv == 3) return k == 0 ? 1 : 2;
        if (lv == 4) return 1;
        return 1;                                   // L5（tank 只有 6~7 只，不能再拆）
    }

    /// <summary>【P4-2 · B2】每波术士只数：前两波教学不上，第 3 波 1 只认识威胁，之后逐关递增。</summary>
    /// <summary>【2026-10-31】改按「层 + 层内第几波」算 —— 原来的 switch 是按老的 8 波下标写死的，
    ///   波表一旦改长度，术士就会上错层。术士从 tank 桶里拆，**不加只数、不加血量**。</summary>
    int CasterCountForWave(int waveIndex)
    {
        int lv = LevelOfWave(waveIndex);
        int k = WaveNoInLevel(waveIndex);          // 0 = 本层第一波
        // 【三轮】★ L4/L5 的 tank 只数已经降下来了（5~7），术士/召唤者必须同步降，
        //   否则 tank 桶被拆空 → 波里一只 Bulwark 都没有 → **一只盾精英都标不上**（实测 L4/L5 精英 0 只）。
        if (lv <= 1) return 0;
        if (lv == 2) return k == 0 ? 1 : 2;
        if (lv == 3) return 3;
        if (lv == 4) return 2;
        return k == 0 ? 2 : 3;                      // L5
    }

    int LevelOfWave(int i)
    {
        if (waves == null || i < 0 || i >= waves.Length || waves[i] == null) return 1;
        return Mathf.Max(1, waves[i].level);
    }

    /// <summary>本波是本层的第几波（0 基）</summary>
    int WaveNoInLevel(int i)
    {
        int lv = LevelOfWave(i), n = 0;
        for (int j = 0; j < i && waves != null && j < waves.Length; j++)
            if (waves[j] != null && waves[j].level == lv) n++;
        return n;
    }

    static EnemyRole[] DefaultFastRoles()
    {
        return new EnemyRole[] { EnemyRole.Grunt, EnemyRole.Runner };
    }

    static EnemyRole[] DefaultTankRoles(int level)
    {
        // B2/B3 起：Caster / Summoner 不再走"随机池"，改由 WaveDef.caster / summoner 精确指定只数
        return new EnemyRole[] { EnemyRole.Bulwark };
    }

    static EnemyRole[] DefaultBigRoles()
    {
        return new EnemyRole[] { EnemyRole.Behemoth };
    }

    /// <summary>把一个 kind 桶的只数摊到若干行为原型上（轮转分配 + 全局 Shuffle 后自然均匀）。</summary>
    void AddBucket(List<SpawnReq> list, EnemyKind kind, int count, EnemyRole[] roster)
    {
        for (int i = 0; i < count; i++)
        {
            if (roster == null || roster.Length == 0) { list.Add(Req(kind, false)); continue; }
            list.Add(ReqRole(kind, roster[i % roster.Length], false));
        }
    }

    /// <summary>【P4-2 · B6】把每波 1 只对应原型“升级”为精英：1 换 1，不改只数。
    /// 【2026-10-27 · P1】L3 之前每波同时上 3 只精英（盾+术+巨像），鼎文实测「卡第三波」。
    ///   现在巨像精英只留在「本关最后一波」（守卫长同波），普通波回到 2 只。</summary>
    void ApplyElites(List<SpawnReq> list, int level)
    {
        if (level < 2) return;
        bool end = IsLastMobWave(waveIndex);
        // 【三轮】★ 10 波之后「每波都上 2~3 只精英」等于把精英数从 15 抬到 20，
        //   叠加总量上涨 → 鼎文实机「L4/L5 比之前难，不太好过」。
        //   改回：**非末波只上 1 只盾精英，末波维持原样** → 精英总数回到改前的 15 只。
        MarkElite(list, EnemyRole.Bulwark, 2.2f, 1.20f, 3);
        if (end) MarkElite(list, EnemyRole.Caster, 2.0f, 1.15f, 3);
        if (level >= 3 && end)
            MarkElite(list, EnemyRole.Behemoth, 2.5f, 1.35f, 4);
        int ne = 0;
        for (int k = 0; k < list.Count; k++) if (list[k].elite) ne++;
        Trace("  精英 " + ne + " 只（盾 ×2.2" + (end ? " / 术 ×2.0" : "") + (level >= 3 && end ? " / 巨像 ×2.5" : "") + "）");
    }

    void MarkElite(List<SpawnReq> list, EnemyRole role, float hp, float scale, int loot)
    {
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i].hasRole && list[i].role == role && !list[i].boss && !list[i].elite)
            {
                list[i].elite = true;
                list[i].eliteHpMul = hp;
                list[i].eliteScaleMul = scale;
                list[i].eliteLoot = loot;
                return;
            }
        }
    }

    /// <summary>【P4-12 · 丙】巨像长血量上限。原表值 420 实测打不完（64s 只掉 211）→ 300。</summary>
    // 【2026-11-15 · B】300 -> 280。表里写 420、这里封顶；28s 限时下 300 血 GL 打不完
    //   （L3/L4 在 35s 时已是整点逃脱），降 20 血补一点击杀窗口。
    public const float ElephantCaptainHpCap = 280f;

    /// <summary>【B6】关末压轴：守卫长跟着最后一波一起出（不切 Boss 相位）。</summary>
    void AddCaptain(List<SpawnReq> list, int level)
    {
        LevelDef d = DefOf(level);
        if (d != null && !d.hasCaptain) return;
        int v = d != null ? d.captainVariant : (level >= 3 ? 2 : level == 2 ? 1 : 0);
        EnemyRole role = v == 0 ? EnemyRole.Bulwark : v == 1 ? EnemyRole.Caster : EnemyRole.Behemoth;
        EnemyKind kind = v == 2 ? EnemyKind.Elephant : EnemyKind.Bear;
        SpawnReq r = ReqRole(kind, role, false);
        r.captain = true;
        r.captainVariant = v;
        r.captainHp = (d != null && d.captainHp > 0) ? d.captainHp : (v == 0 ? 220 : v == 1 ? 320 : 420);
        // 【P4-12 · 丙 · 2026-11-13 实测修正】原来 420 是**表里写死**的巨像长血量，
        //   既不经过 ScaleCurrentHp、也不吃生命强化 —— 上一轮我按"强化叠倍率"封顶（EnemyHealth.ClampElephantHp），
        //   实机日志里一行 [丙] 都没打，因为 420 根本不是叠出来的。
        //   实测：第 3/5 关波 2 都是被这只 420 血拖到超时（64s 只掉 211 血，骨甲减伤 3/次）。
        //   封顶到 280（比术士长 320 还低一点）：它身上还有 骨甲每次减伤 3 + 冲锋 + 召唤 2 只，
        //   强度靠机制而不是血量堆，420 那部分纯粹是让玩家等。
        if (v == 2 && r.captainHp > ElephantCaptainHpCap)
        {
            Trace("[丙] 巨像长血量封顶 " + r.captainHp + " → " + ElephantCaptainHpCap + "（骨甲 3 减伤 + 冲锋 + 召唤已够强）");
            r.captainHp = Mathf.RoundToInt(ElephantCaptainHpCap);
        }
        Trace("[B6] 守卫长：第 " + level + " 层 · 变体 " + v + " · " + r.captainHp + " 血");
        list.Add(r);
    }

    /// <summary>【B6】巨像长阶段技：在脚边补 2 只 Minion（走 Bunny 桶，不额外加血预算）。</summary>
    public void SpawnExtraMinions(Vector3 pos, int n)
    {
        Trace("守卫长召唤 " + n + " 只 Minion（不额外加血预算）");
        for (int i = 0; i < n; i++)
        {
            SpawnReq r = Req(EnemyKind.Bunny, false);
            r.entrance = EntranceStyle.None;
            Vector3 off = (Vector3)(UnityEngine.Random.insideUnitCircle * 1.2f);
            SpawnOne(r, pos + off);
        }
    }
    /// <summary>按原型取 prefab：只在该 kind 的刷怪口范围里找 —— 保证角色的出场点不变
    ///   （术士仍然从"熊"那个口出来，不会跑到象的口上）。</summary>
    GameObject PrefabForRole(EnemyKind kind, EnemyRole role)
    {
        EnemySpawner s = SpawnerFor(kind);
        if (s == null) return null;
        if (s.enemy != null && RoleOf(s.enemy) == role) return s.enemy;
        if (s.variants != null)
            for (int i = 0; i < s.variants.Length; i++)
                if (s.variants[i] != null && RoleOf(s.variants[i]) == role) return s.variants[i];
        return null;
    }

    EnemyRole RoleOf(GameObject prefab)
    {
        if (prefab == null) return EnemyRole.Grunt;
        EnemyRole r;
        if (roleCache.TryGetValue(prefab, out r)) return r;
        EnemyRoleTag tag = prefab.GetComponent<EnemyRoleTag>();
        r = tag != null ? tag.role : EnemyRole.Grunt;
        roleCache[prefab] = r;
        return r;
    }

    SpawnReq ReqRole(EnemyKind kind, EnemyRole role, bool boss)
    {
        GameObject prefab = PrefabForRole(kind, role);
        if (prefab == null) return Req(kind, boss);   // 该桶没配这个原型 -> 退回默认皮肤
        SpawnReq r = Req(kind, boss);                 // 先拿到点 / 入场方式
        r.prefab = prefab;
        r.variants = null;                            // 指定原型后不再随机换皮
        r.role = role;
        r.hasRole = true;
        if (r.point == null) r.point = transform;
        return r;
    }

    /// <summary>【P4-2 · B1】每波打一行 role 构成 + 一行 HP 预算（验收靠这两行）。</summary>
    void TraceRoleComposition(List<SpawnReq> list)
    {
        if (list == null || list.Count == 0) return;
        EnemyRole[] order = new EnemyRole[]
        {
            EnemyRole.Grunt, EnemyRole.Runner, EnemyRole.Bulwark,
            EnemyRole.Caster, EnemyRole.Summoner, EnemyRole.Behemoth
        };
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < order.Length; i++)
        {
            int n = 0;
            for (int k = 0; k < list.Count; k++)
                if (list[k].hasRole && list[k].role == order[i]) n++;
            if (n > 0)
            {
                if (sb.Length > 0) sb.Append(" / ");
                sb.Append(order[i].ToString()).Append(" ").Append(n);
            }
        }
        int untagged = 0;
        for (int k = 0; k < list.Count; k++) if (!list[k].hasRole) untagged++;
        if (untagged > 0)
        {
            if (sb.Length > 0) sb.Append(" / ");
            sb.Append("默认皮肤 ").Append(untagged);
        }
        Trace("  role 构成：" + (sb.Length > 0 ? sb.ToString() : "(空)") + "（合计 " + list.Count + "）");
        Trace("  HP 预算：" + SumHp(list) + "（B1 不改 starth，应与改动前逐波一致）");
    }

    int SumHp(List<SpawnReq> list)
    {
        int sum = 0;
        for (int i = 0; i < list.Count; i++)
        {
            GameObject p = list[i].prefab;
            if (p == null) continue;
            EnemyHealth eh = p.GetComponent<EnemyHealth>();
            sum += eh != null ? eh.starth : 0;
        }
        return sum;
    }

    int TotalWaveHp()
    {
        if (waves == null) return 0;
        int hf = BucketHp(EnemyKind.Bunny);
        int ht = BucketHp(EnemyKind.Bear);
        int hb = BucketHp(EnemyKind.Elephant);
        int sum = 0;
        for (int i = 0; i < waves.Length; i++)
        {
            WaveDef w = waves[i];
            if (w == null) continue;
            sum += w.fast * hf + w.tank * ht + w.big * hb;
        }
        return sum;
    }

    int BucketHp(EnemyKind kind)
    {
        EnemySpawner s = SpawnerFor(kind);
        if (s == null || s.enemy == null) return 0;
        EnemyHealth eh = s.enemy.GetComponent<EnemyHealth>();
        return eh != null ? eh.starth : 0;
    }

    // ==================== 【P3-11 · 小改】关间休整 ====================
    [Header("关间休整（P3-11）")]
    public int intermissionSupply = 20;
    public int intermissionHeal = 25;
    public int repairToMaterial = 15;   // 【P3-12】满血时修补折算成的料（消灭死选项）

    /// <summary>关间休整面板的选择入口：0=强化 1=补给 2=修补。</summary>
    public void ChooseIntermission(int which)
    {
        if (phase != Phase.Upgrade)
            return;
        Debug.Log("[RUN] intermission which=" + which + " level=" + (waves != null && waves.Length > 0 ? waves[Mathf.Clamp(waveIndex, 0, waves.Length - 1)].level : 1));

        switch (which)
        {
            case 0:
                Trace("关间休整 -> 强化（两次三选一；敌人也会跟着变强）");
                BuffRuntime.GrantOffer();
                BuffRuntime.GrantOffer();   // 【v0.2cy】强化给两次，与「修补也送一次」拉开差距
                return;                 // 交给 BuffChoiceUI；它关掉后本组件 Update 会 AfterUpgrade()
            case 1:
            {
                // 【v0.2db】补给改成「补齐到本层需求」：旧版固定 +20，后期材料 459/2041 时等于废选项。
                //   未到目标 → 直接补到目标；已超目标 → 给现有库存的 10%（不少于 15），仍然有用。
                int lvNow = Mathf.Max(1, WaveLevel);
                int target = 80 + 40 * (lvNow - 1);          // L1 80 / L3 160 / L5 240
                int cur = (int)MaterialWallet.mat;
                int add = cur >= target ? Mathf.Max(15, Mathf.RoundToInt(cur * 0.10f)) : (target - cur);
                add = Mathf.Min(add, 240);
                GrantSupply(add, "关间休整·补给（第 " + lvNow + " 层目标 " + target + "）");
                break;
            }
            default:
                // 【P3-12】消灭「死选项」：满血时不再白选 —— 折算成料，永远有用。
                PlayerHealth ph = Object.FindObjectOfType<PlayerHealth>();
                if (ph != null)
                {
                    int hpBefore = ph.starthealth;
                    int missing = Mathf.Max(0, ph.OverhealHpMax - ph.starthealth);   // 【P3-13】超血上限
                    if (missing <= 0)
                    {
                        GrantSupply(repairToMaterial, "修补（已满血，折算）");
                        Trace("关间休整 -> 修补：已到超血上限 " + ph.starthealth + "/" + ph.OverhealHpMax
                            + "，折算 +" + repairToMaterial + " 料");
                    }
                    else
                    {
                        ph.Heal(intermissionHeal);
                        int gained = ph.starthealth - hpBefore;
                        int leftover = intermissionHeal - gained;
                        if (leftover > 0) GrantSupply(Mathf.RoundToInt(leftover * 0.6f), "修补溢出折算");
                        Trace("关间休整 -> 修补 +" + intermissionHeal + " 血（实际 +" + gained
                            + "，现有 " + ph.starthealth + "/" + ph.OverhealHpMax + "）");
                    }
                }
                break;
        }

        // 【v0.2cy · 2026-11-02】修补不占强化位：回血之后仍给一次三选一。
        //   旧版修补直接 AfterUpgrade() → 玩家血不够就一直修补、永远不变强，形成死亡螺旋。
        if (which >= 2)
        {
            Trace("关间休整 -> 修补：额外补一次强化（不占强化位）");
            BuffRuntime.GrantOfferDelayed(20f);   // 【v0.2ez · 方案 2】附赠卡延时 20s，不再与采集卡撞车
            return;
        }

        AfterUpgrade();
    }

    /// <summary>【P3-7】给玩家补「料」（= 子弹）。返回实际补到的量。</summary>
    void GrantSupply(int amount, string why)
    {
        if (amount <= 0) return;
        MaterialWallet.mat += amount;
        AmmoProbe.Supply(amount, Time.time);
        Trace("补给 +" + amount + " 料（" + why + "）-> 现有 " + (long)MaterialWallet.mat);
    }

    void SpawnOne(SpawnReq r)
    {
        SpawnOne(r, null);
    }

    /// <summary>【P4-2 · B3】带位置覆盖的生成（召唤要在召唤者脚边出人，不是从传送口）。</summary>
    void SpawnOne(SpawnReq r, Vector3? posOverride)
    {
        if (r == null || r.prefab == null) return;

        GameObject pick = r.prefab;
        if (r.variants != null && r.variants.Length > 0)
        {
            int idx = Random.Range(0, r.variants.Length + 1);
            if (idx > 0) pick = r.variants[idx - 1];
        }

        Vector3 pos = posOverride.HasValue
            ? posOverride.Value
            : (r.point != null ? r.point.position : transform.position);
        // 【v0.2gc · 2026-11-20】出生点先吸附到 NavMesh。
        //   实机：每局 23/233 只（≈10%）打 "Failed to create agent because it is not
        //   close enough to the NavMesh" —— 出生点来自场景里的 EnemySpawner.point，
        //   有的落在烘焙网格外沿。这些怪的 NavMeshAgent 起不来 ⇒ 不追人、
        //   术士被贴到 5.8m 也不后退（hardMin 7m 的脱身逻辑靠 nav.SetDestination 实现）。
        UnityEngine.AI.NavMeshHit navSnap;
        if (UnityEngine.AI.NavMesh.SamplePosition(pos, out navSnap, 2.5f, UnityEngine.AI.NavMesh.AllAreas))
        {
            float dSnap = Vector3.Distance(pos, navSnap.position);
            if (dSnap > 0.05f)
                Trace("[SPAWN] 出生点偏离 NavMesh " + dSnap.ToString("F2") + "m -> 已吸附到网格");
            pos.x = navSnap.position.x;
            pos.z = navSnap.position.z;
        }
        Quaternion rot = r.point != null ? r.point.rotation : Quaternion.identity;
        GameObject go = Instantiate(pick, pos, rot);
        if (go == null) return;

        // 【P4-2 · B6】精英：倍率必须在 Start 前写进 EnemyHealth（ScaleCurrentHp 在 Start 里叠）
        if (r.elite)
        {
            EnemyHealth ehE = go.GetComponent<EnemyHealth>();
            if (ehE != null)
            {
                ehE.eliteHpMul = r.eliteHpMul;
                ehE.eliteScaleMul = r.eliteScaleMul;
                ehE.lootMul = r.eliteLoot;
            }
            if (go.GetComponent<EnemyElite>() == null) go.AddComponent<EnemyElite>();
        }

        // 【P4-2 · B6】守卫长：isClone=true 跳过 ApplyKindStats，血量按绝对数字走
        if (r.captain)
        {
            EnemyHealth ehC = go.GetComponent<EnemyHealth>();
            if (ehC != null)
            {
                ehC.isClone = true;
                ehC.starth = Mathf.Max(1, r.captainHp);
                ehC.maxHp = ehC.starth;
                ehC.ScaleSize(1.25f);
                ehC.lootMul = 5;
                // 【自测·丙】GB_CAPTEST=1：队长立刻吃一次 1.4 倍生命强化。
                //   验收 isClone 守卫：300 应变成 420，而不是被 prefab 基础值(40×2)压成 80。
                if (System.Environment.GetEnvironmentVariable("GB_CAPTEST") == "1")
                {
                    int before = ehC.maxHp;
                    ehC.ScaleCurrentHp(1.4f);
                    Trace("[自测·丙] 队长吃 1.4 倍强化：" + before + " → " + ehC.maxHp
                        + "（isClone=" + ehC.isClone + " · 期望 420，不是 80）");
                }
            }
            EnemyCaptain cap = go.GetComponent<EnemyCaptain>();
            if (cap == null) cap = go.AddComponent<EnemyCaptain>();
            cap.variant = r.captainVariant;
            Trace("守卫长登场：" + (r.captainVariant == 0 ? "盾兵队长" : r.captainVariant == 1 ? "术士长" : "巨像长")
                + " hp=" + r.captainHp + "（随 " + waves[waveIndex].name + " 一起出）");
            // 【2026-11-15 · 丙】巨像长一出来就告诉玩家"你这把枪行不行"。
            //   依据：枪对巨像的 TTK 差 3 倍（SR 23s / GL 44s / SG 65s），
            //   而教学提示每局只弹一次且没说准 —— 玩家需要的是"现在该怎么办"。
            if (r.captainVariant == 2)
                TipToast.ShowNow(ElephantCaptainTip(r.captainHp), new Color(0.92f, 0.42f, 0.32f));
        }
        // 【P4-2 · B1】自证：每种原型第一次出场打一行（role -> prefab -> kind -> 实例上的 tag）
        if (r.hasRole && !roleSeen.Contains(r.role))
        {
            roleSeen.Add(r.role);
            EnemyRoleTag roleTag = go.GetComponent<EnemyRoleTag>();
            Debug.Log("[ROLE] 首次出场 " + r.role + " <- " + pick.name
                + "  kind=" + BuffRuntime.DetectKind(go)
                + "  tag=" + (roleTag != null ? roleTag.role.ToString() : "null"));
        }

        if (r.boss)
        {
            EnemyHealth eh = go.GetComponent<EnemyHealth>();
            if (eh != null)
            {
                // isClone = true：EnemyHealth.Start() 就不再跑 ApplyKindStats，
                // 我们设的血量 / 体型不会被覆盖，也顺带不会分裂
                eh.isClone = true;
                // 【P4-3】不再用 bossHpMul 乘 40，直接写绝对血（720），避免"守卫长 420 > Boss 160"倒挂
                eh.starth = Mathf.Max(1, bossHp);
                eh.maxHp = eh.starth;
                // 【v0.2ei】GB_BOSSHP=0.45 → 首领以 45% 血登场，专供血条三阶段验收
                string bhpEnv = System.Environment.GetEnvironmentVariable("GB_BOSSHP");
                float bhpVal;
                if (!string.IsNullOrEmpty(bhpEnv)
                    && float.TryParse(bhpEnv, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out bhpVal)
                    && bhpVal > 0f && bhpVal < 1f)
                {
                    eh.starth = Mathf.Max(1, Mathf.RoundToInt(bossHp * bhpVal));
                    Trace("首领血量调试：GB_BOSSHP=" + bhpVal.ToString("F2")
                        + " → " + eh.starth + "/" + eh.maxHp);
                }
                eh.ScaleSize(bossScale);
                bossRef = eh;

                BossPhase bp = go.GetComponent<BossPhase>();
                if (bp == null) bp = go.AddComponent<BossPhase>();
                bossPhase = bp;
                Trace("首领血量：" + eh.starth + "（三阶段：50% / 25%）");

                // 【P3-14】首领提速：必须在这里改 nav.speed —— EnemyMovement 的 clone 分支
                //   会在第一帧把 nav.speed 抓成"自己的基准速度"，之后任何改动都会被覆盖。
                UnityEngine.AI.NavMeshAgent bag = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (bag != null && bossSpeedMul > 0.01f)
                    bag.speed *= bossSpeedMul;
                Trace("首领提速：nav.speed x" + bossSpeedMul.ToString("F2")
                    + " -> " + (bag != null ? bag.speed.ToString("F1") : "n/a") + " m/s");
            }
        }

        if (r.entrance != EntranceStyle.None)
        {
            EnemyEntrance en = go.GetComponent<EnemyEntrance>();
            if (en == null) en = go.AddComponent<EnemyEntrance>();
            en.Begin(r.entrance);
        }
    }

    /// <summary>【P4-2 · B3】还没出场的只数（召唤者日志用）。</summary>
    public int QueuedEnemies { get { return queue.Count; } }

    /// <summary>【P4-2 · B3 修】预备池里还剩几只（召唤者日志用）。</summary>
    public int SummonReserve { get { return summonReserve.Count; } }

    /// <summary>【P4-2 · B3 修】开波后把召唤者的"口粮"从队列里扣出来。
    ///   上限 = 每只召唤者 6 只（maxSummons 3 次 x 2 只）与本波兔数的 30%，多只召唤者共用一个池。
    ///   只扣 Bunny 桶：它与 Minion 同为 10 血，换桶就改总血量预算（P4-6 的供给曲线会飘）。</summary>
    void ExtractSummonReserve(int nSummon)
    {
        summonReserve.Clear();
        if (nSummon <= 0 || queue.Count == 0) return;

        int bunnies = 0;
        foreach (SpawnReq r in queue)
            if (r != null && r.kind == EnemyKind.Bunny) bunnies++;
        int want = Mathf.Min(nSummon * 6, Mathf.FloorToInt(bunnies * 0.30f));
        if (want <= 0) return;

        var keep = new List<SpawnReq>(queue.Count);
        int kept = 0;
        while (queue.Count > 0)
        {
            SpawnReq r = queue.Dequeue();
            if (kept < want && r != null && r.kind == EnemyKind.Bunny)
            {
                summonReserve.Add(r);
                kept++;
            }
            else keep.Add(r);
        }
        for (int i = 0; i < keep.Count; i++) queue.Enqueue(keep[i]);

        Trace("召唤预备：从本波队列扣住 " + kept + " 只兔（召唤者 " + nSummon
            + " 只，上限 " + (nSummon * 6) + "；总只数/总血量不变，只是换时机出场）");
    }

    /// <summary>【P4-2 · B3 修】队列里还没出场的召唤者数。开波瞬间 ActiveCount 是 0（召唤者还在队列里），
    ///   只看 ActiveCount 会把刚扣好的预备立刻退回 —— 实测 3-1 开波同一帧就释放了。</summary>
    int SummonersInQueue()
    {
        int n = 0;
        foreach (SpawnReq r in queue)
            if (r != null && r.role == EnemyRole.Summoner) n++;
        return n;
    }

    /// <summary>【P4-2 · B3 修】召唤者全没了（死了 / 都召满了 / 本波不再有）：没吃完的预备退回队列，
    ///   否则这波会少几只、清波判定还可能卡住。</summary>
    void ReleaseSummonReserveIfIdle()
    {
        if (summonReserve.Count == 0) return;
        if (EnemySummonerAI.ActiveCount > 0) return;
        if (SummonersInQueue() > 0) return;

        int n = summonReserve.Count;
        for (int i = 0; i < summonReserve.Count; i++) queue.Enqueue(summonReserve[i]);
        summonReserve.Clear();
        Trace("召唤预备释放：" + n + " 只兔退回队列（场上已无可用召唤者）");
    }

    /// <summary>【P4-2 · B3】召唤：从**本波还没出场的队列**里"提前拉"几只小兵到指定位置。
    ///
    /// ★ 这是 B3 的核心约束：**召唤不新增血量**。
    ///   只从队列里取 **Bunny 桶**（10 血，正好等于 Minion），
    ///   取走就等于"这几只提前出场、而且出现在召唤者脚下"——
    ///   总只数不变、总血量不变（3340 的供给曲线不受影响），
    ///   但**出场时序与位置被改写**：放着召唤者不管，它就把后面的怪提前倒在你脸上。
    ///
    /// 为什么只能拉 Bunny 桶：别的桶血量不同（20/40），换桶会改变总血量预算。
    /// </summary>
    public int SummonMinions(int want, Vector3 pos)
    {
        if (want <= 0) return 0;
        int taken = 0;

        // ① 先吃预备池（开波时扣住的兔，10 血，正好等于 Minion）
        while (taken < want && summonReserve.Count > 0)
        {
            SpawnReq r0 = summonReserve[0];
            summonReserve.RemoveAt(0);
            if (r0 == null) continue;
            r0.entrance = EntranceStyle.Mist;
            SpawnOne(r0, pos);
            taken++;
        }

        // ② 预备不够时退回老行为：从还没出场的队列里拉（早到场的召唤者仍能生效）
        if (taken < want && queue.Count > 0)
        {
            List<SpawnReq> keep = new List<SpawnReq>();
            while (queue.Count > 0)
            {
                SpawnReq r = queue.Dequeue();
                if (taken < want && r != null && r.kind == EnemyKind.Bunny)
                {
                    r.entrance = EntranceStyle.Mist;   // 雾现：和传送口的 Burst/Drop 区分开
                    SpawnOne(r, pos);
                    taken++;
                }
                else
                {
                    keep.Add(r);
                }
            }
            for (int i = 0; i < keep.Count; i++) queue.Enqueue(keep[i]);
        }
        return taken;
    }

    /// <summary>【P3-7 A】场上活着的敌人数（给 FamineGuard 判断「有没有东西可杀」）。</summary>
    public int AliveEnemies() { return AliveCount(); }

    /// <summary>【P3-7 A】枯竭期兜底：立刻放几只杂兵，保证「自救条件可达」。</summary>
    public void SpawnFodder(int count)
    {
        if (count <= 0) return;
        for (int i = 0; i < count; i++)
        {
            SpawnOne(Req(EnemyKind.Bunny, false));
            lastSpawnAt = Time.time;
        }
        Trace("枯竭兜底：立刻补 " + count + " 只杂兵");
    }

    /// <summary>【P3-14】象卡（C 方案）：选了「大象变强」的卡 → 代价立刻兑现（多放 N 只象）。</summary>
    public void RequestExtraKind(EnemyKind kind, int count)
    {
        if (count <= 0) return;

        if (phase == Phase.Fighting || phase == Phase.Boss)
        {
            for (int i = 0; i < count; i++) queue.Enqueue(Req(kind, false));
            waveTotal += count;
            Trace("象卡兑现：立刻 +" + count + " 只" + BuffRuntime.KindName(kind) + "（并入当前波）");
        }
        else
        {
            int cur;
            pendingExtra.TryGetValue(kind, out cur);
            pendingExtra[kind] = cur + count;
            Trace("象卡兑现：+" + count + " 只" + BuffRuntime.KindName(kind) + " 已排入下一波");
        }
    }

    /// <summary>【P3-14】预排还没放出去的额外敌人总数（给 harness 断言用）。</summary>
    public int PendingExtraTotal
    {
        get
        {
            int s = 0;
            foreach (var kv in pendingExtra) s += kv.Value;
            return s;
        }
    }

    /// <summary>【P3-14】某类敌人的出生点名（西/东/北），给「来源」日志用。</summary>
    string PointOf(EnemyKind kind)
    {
        EnemySpawner s = SpawnerFor(kind);
        if (s == null || s.point == null) return "(无点)";
        return s.point.name;
    }

    int AliveCount()
    {
        var all = EnemyHealth.All;
        int n = 0;
        for (int i = 0; i < all.Count; i++)
        {
            EnemyHealth e = all[i];
            if (e != null && !e.isdead) n++;
        }
        return n;
    }

    int Remaining() { return queue.Count + AliveCount(); }

    // ==================== 【P3-12】关卡分组辅助 ====================
    /// <summary>这一波是不是它所在关的最后一波。</summary>
    bool IsLevelEnd(int i)
    {
        if (waves == null || waves.Length == 0) return true;
        if (i < 0 || i >= waves.Length) return true;
        return i >= waves.Length - 1 || waves[i + 1].level != waves[i].level;
    }

    /// <summary>【4a②甲】本层**最后一个有小怪的波**（守卫长波不参与精英升级）。
    ///   保证精英只数仍为改动前的 15 只（守卫长波没有普通怪可升）。</summary>
    bool IsLastMobWave(int i)
    {
        if (waves == null || waves.Length == 0) return true;
        if (i < 0 || i >= waves.Length) return true;
        int lv = waves[i].level;
        for (int j = i + 1; j < waves.Length; j++)
        {
            if (waves[j].level != lv) break;
            if (!waves[j].captainWave && (waves[j].fast + waves[j].tank + waves[j].big) > 0) return false;
        }
        return true;
    }

    /// <summary>一共几关（= waves[].level 的最大值）。</summary>
    /// <summary>【P4-4】只读：当前波索引（探针用）。</summary>
    public int WaveIndexNow { get { return waveIndex; } }

    public int LevelCount()
    {
        int m = 1;
        if (waves != null)
            for (int i = 0; i < waves.Length; i++) if (waves[i].level > m) m = waves[i].level;
        return m;
    }

    /// <summary>第 i 波是它所在关的第几波（1 基）。</summary>
    int WaveIndexInLevel(int i)
    {
        int n = 0;
        for (int j = 0; j <= i && j < waves.Length; j++) if (waves[j].level == waves[i].level) n++;
        return n;
    }

    /// <summary>第 i 波所在关一共有几波。</summary>
    int WaveCountInLevel(int i)
    {
        int n = 0;
        for (int j = 0; j < waves.Length; j++) if (waves[j].level == waves[i].level) n++;
        return n;
    }

    /// <summary>计划里的总怪量（不含首领护卫）。</summary>
    public int TotalEnemies()
    {
        int n = 0;
        if (waves != null)
            for (int i = 0; i < waves.Length; i++) n += waves[i].fast + waves[i].tank + waves[i].big;
        return n;
    }

    static void Shuffle(List<SpawnReq> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            SpawnReq t = list[i]; list[i] = list[j]; list[j] = t;
        }
    }

    // ==================== 结算 ====================
    void ShowResult(bool win) { ShowResultWithSubtitle(win, null); }

    /// <summary>【2026-11-13 · C】中途放弃入账。由暂停菜单的「重开一局 / 返回初始界面」调用。
    ///   已出过结算就不再重复入账（resultShown 守卫生效）。</summary>
    public void AbandonRun(string why)
    {
        if (resultShown) return;
        resultShown = true;

        int lv = 1;
        if (waves != null && waves.Length > 0)
            lv = Mathf.Min(waves[Mathf.Clamp(waveIndex, 0, waves.Length - 1)].level, LevelCount());
        int kills = Mathf.Max(0, BuffRuntime.killsThisRun);
        float sec = Mathf.Max(0f, Time.time - runStartAt);
        Debug.Log("[RUN] 放弃本局：" + why + " · 第 " + lv + " 层 · " + kills + " 杀 · " + sec.ToString("F0") + "s");
        MetaProgress.OnRunAbandon(lv, kills, sec, difficultyTier, why);

        // 【M13 · 2026-11-23】放弃路径也要跑一遍成就判定。
        //   原来 CheckRunEnd 只在结算路径调，放弃不算负，
        //   连败 10 局永远不解 ACH_LOSE_10，累计类也要等下次真结算才补。
        //   放弃 = 未通关，win 传 false。
        Achievements.CheckRunEnd(false, sec, fusionCountRun, Mathf.RoundToInt(peakMat));
    }

    /// <summary>【P3-7 A】外部强制判负（枯竭窗口耗尽等）。先收拾可能挡着的面板。</summary>
    public void ForceDefeat(string subtitle)
    {
        if (resultShown) return;
        if (IntermissionUI.instance != null) IntermissionUI.instance.Close();   // 【P3-11】
        if (BuffChoiceUI.instance != null) BuffChoiceUI.instance.HideImmediate();
        GunSelectUI gsu = Object.FindObjectOfType<GunSelectUI>();
        if (gsu != null && GunSelectUI.IsShowing) { try { gsu.Hide(); } catch { } }
        if (PauseMenu.instance != null && PauseMenu.isOpen) PauseMenu.instance.Resume();
        PauseHub.ForceResume("进入结算");   // 【v0.2dc】清掉所有暂停持有者
        ShowResultWithSubtitle(false, subtitle);
    }

    void ShowResultWithSubtitle(bool win, string subtitleOverride, bool bossTimeout = false)
    {
        if (resultShown) return;
        resultShown = true;

        int deadLevel = 1;
        if (waves != null && waves.Length > 0)
            deadLevel = Mathf.Min(waves[Mathf.Clamp(waveIndex, 0, waves.Length - 1)].level, LevelCount());
        // 【S3·i18n-2】这里是**已经本地化好的成品句**：ResultScreenUI 直接显示，不再二次查表
        //   （二次查表会拿英文去查中文表，命不中就回落 + 刷一堆假缺译日志）。
        string sub = !string.IsNullOrEmpty(subtitleOverride) ? L.T(subtitleOverride)
                   : (win ? L.T("全部波次清除")
                   : (phase == Phase.Boss ? L.T("倒在首领战")
                   : L.T("倒在第 {0} 关", deadLevel)));
        phase = Phase.Result;

        if (IntermissionUI.instance != null) IntermissionUI.instance.Close();   // 【P3-11】
        if (BuffChoiceUI.instance != null) BuffChoiceUI.instance.HideImmediate();

        var st = new ResultScreenUI.RunStats();
        st.win = win;
        st.bossTimeout = bossTimeout;
        st.subtitle = sub;
        // 【2026-11-13 · F】击杀数直接读计数器，不再用「分数 ÷ 10」反推。
        //   现在 scroes 是每杀 +10 没问题，但哪天加了连杀/精英加分，击杀会虚高 → 残响跟着虚高。
        st.kills = Mathf.Max(0, BuffRuntime.killsThisRun);
        st.seconds = Mathf.Max(0f, Time.time - runStartAt);
        st.upgrades = Mathf.Max(0, BuffRuntime.offersGiven - offersAtStart);
        st.newFusions = Mathf.Max(0, FusionCodex.Count - fusionAtStart);
        st.fusionsThisRun = fusionCountRun;
        Debug.Log("[FUSION] 结算读取：实际融合=" + st.fusionsThisRun + " · 图鉴新发现=" + st.newFusions
            + " · 实例 id=" + GetInstanceID());
        st.codexFound = FusionCodex.Count;
        st.codexTotal = FusionCodex.Total(Resources.Load<WeaponDatabase>("Data/WeaponDatabase"));
        st.peakMaterial = Mathf.RoundToInt(peakMat);

        Debug.Log("[RUN] result win=" + (win ? 1 : 0) + " level=" + deadLevel + " waveIdx=" + waveIndex + " time=" + st.seconds.ToString("F1") + " kills=" + st.kills + " upgrades=" + st.upgrades + " fusions=" + st.fusionsThisRun + " newCodex=" + st.newFusions + " peak=" + st.peakMaterial);
        // 【M4 · 成就】结算前跑一遍 20 条判定（日志 [ACH] 达成 …）
        int achNewly = Achievements.CheckRunEnd(win, st.seconds, st.fusionsThisRun, st.peakMaterial);
        st.achNew = Achievements.NewlyIndices(achNewly, 3);   // 【M12】结算页最多显示 3 条
        st.achTotal = Achievements.UnlockedCount;

        GameManager.ReportScore(st.kills * 10);

        // 【P4-5a】局外进度入账（残响 + 总统计 + 最近对局）
        st.tier = difficultyTier;
        st.echo = MetaProgress.OnRunEnd(win, deadLevel, st.kills, st.seconds, difficultyTier);

        ResultScreenUI.EnsureExists();
        if (ResultScreenUI.instance != null) ResultScreenUI.instance.Show(st);
        Trace(win ? "== 通关 -> 结算 ==" : "== 阵亡 -> 结算 ==");
    }

    // ==================== HUD ====================
    void RefreshHud()
    {
        if (hudRoot == null) return;

        bool menu = BuffRuntime.uiOpen || PauseMenu.isOpen || CoverUI.IsShowing
                    || GunSelectUI.IsShowing || ResultScreenUI.isOpen;
        bool show = useDirector && !menu
            && (phase == Phase.Prepare || phase == Phase.Fighting || phase == Phase.Boss);
        // 录制模式：主 HUD 一律不出（面板不受影响，游戏照常可玩）
        if (show && System.Environment.GetEnvironmentVariable("GUNBOND_SHOT_HIDEHUD") == "1") show = false;

        if (hudRoot.activeSelf != show) hudRoot.SetActive(show);
        if (!show) return;

        // 【S3·i18n-2 · 2026-11-26】这一行是 SpacedText 逐字排的，LTexts 扫不到，
        //   而且是**中文语序的片段拼接**（"剩余敌人 " + N）—— 英文语序不同，只能整句重写。
        //   所以按语言分两套整句，不再拼接后指望查表。
        bool en = L.IsEN;
        string mainTxt, subTxt;
        if (phase == Phase.Prepare)
        {
            int secs = Mathf.Max(0, Mathf.CeilToInt(phaseEnd - Time.time));
            // 波次名是中文数据（"第 1 关 · 波 1"），英文侧不复用：直接按关卡/波序拼，省 15 条表项
            mainTxt = en ? (WaveTagEN(waveIndex) + " incoming")
                         : (waves[waveIndex].name + " 来袭");
            subTxt = en ? ("Ready in " + secs + "s") : ("准备 " + secs + " 秒");
        }
        else if (phase == Phase.Boss)
        {
            int hp = bossRef != null ? Mathf.Max(0, bossRef.starth) : 0;
            int mx = bossRef != null ? Mathf.Max(1, bossRef.maxHp) : 1;
            int bossLeft = Mathf.CeilToInt(Mathf.Max(0f, deadline - Time.time));
            mainTxt = en ? "Boss Fight" : "首领战";
            subTxt = en ? (Remaining() + " left · resolves in " + bossLeft + "s")
                        : ("剩余敌人 " + Remaining() + "（还有 " + bossLeft + "s 结算）");
            // 【v0.2ep · 验收】首次亮条时打一次真实几何（无头截不到 Overlay，只能打数字）
            if (!bossBar.activeSelf)
            {
                bossBar.SetActive(true);
                Debug.Log("[首领条] " + BossBarDump());
            }
            ApplyBossTitle(bossName, hp, mx);
            ApplyBossSegments((float)hp / mx);
        }
        else
        {
            int lvNo = waves[waveIndex].level;
            int waveNo = WaveIndexInLevel(waveIndex);
            int waveTot = WaveCountInLevel(waveIndex);
            mainTxt = en ? WaveTagEN(waveIndex)
                         : (waves[waveIndex].name + "（第 " + lvNo + "/" + LevelCount()
                          + " 关 · 波 " + waveNo + "/" + waveTot + "）");
            subTxt = en ? (Remaining() + " enemies left") : ("剩余敌人 " + Remaining());
        }

        // 【P3-7】材料 = 子弹：见底时在 HUD 上直说（具体自救提示由 FamineGuard 的横幅负责）
        if ((float)MaterialWallet.mat <= (float)MaterialWallet.LowMatWarning)
            subTxt += en ? "  ·  OUT OF MATERIAL — kills refund" : "　【材料耗尽 · 打怪会回料】";

        SetWaveLine(mainTxt, subTxt);

        if (phase != Phase.Boss && bossBar.activeSelf) bossBar.SetActive(false);
    }

    /// <summary>【v0.2ei】三段：当前段亮、已过段暗、打掉的段归零；右缘高光跟着填充走。</summary>
    void ApplyBossSegments(float ratio)
    {
        ratio = Mathf.Clamp01(ratio);
        float innerW = bossSegInnerW;
        for (int i = 0; i < 3; i++)
        {
            if (bossSegFills[i] == null) continue;
            float lo = i / 3f;
            float hi = (i + 1) / 3f;
            float f = Mathf.Clamp01((ratio - lo) * 3f);
            bossSegFills[i].fillAmount = f;

            bool cur = ratio > lo + 0.0001f && ratio <= hi + 0.0001f;
            bossSegFills[i].color = cur
                ? new Color(0.95f, 0.26f, 0.18f, 1f)     // 当前段亮
                : new Color(0.72f, 0.14f, 0.10f, 1f);    // 已过段暗

            var e = bossSegEdges[i];
            if (e == null) continue;
            bool on = f > 0.005f;
            e.gameObject.SetActive(on);
            if (on)
                e.rectTransform.anchoredPosition =
                    new Vector2(Mathf.Max(0f, innerW * f - 0.5f), 0f);
        }
    }

    /// <summary>【v0.2ei】A 方案：名字左缘 · 数字右缘 · 中间一条两端渐隐的发丝线。
    /// 名字宽度由 SpacedText 按字距算，数字宽度取 preferredWidth（首帧兜底 92）。</summary>
    void ApplyBossTitle(string nm, int hp, int mx)
    {
        if (bossNameLabel != null)
        {
            bossNameLabel.Set(nm);
            // 【v0.2ej】子字是懒创建的：每次刷新再同步一遍渐变，避免早于子字创建的那次配置丢失
            bossNameLabel.SetGradient(new Color(1f, 0.957f, 0.863f),
                new Color(0.851f, 0.682f, 0.384f));

        }

        if (bossNum != null)
        {
            // 渐变色由 GradientText 乘算，这里只写 alpha：当前 100% / 斜杠 52% / 上限 74%
            bossNum.text = "<color=#FFFFFFFF>" + hp.ToString("N0") + "</color>"
                         + "<color=#85FFFFFF> / </color>"
                         + "<color=#BDFFFFFF>" + mx.ToString("N0") + "</color>";
        }

        float nameW = bossNameLabel != null ? bossNameLabel.Width : 0f;
        float numW = bossNum != null ? bossNum.preferredWidth : 0f;
        if (numW < 1f) numW = 92f;
        // 【v0.2eq 修】这里原来写死 800f / -26f —— 血条缩到 640x40 后，每帧刷新又把发丝线
        //   拉回旧坐标：右端按 800 算 ⇒ 顶到数字背后、视觉上「没居中」，垂直也低 5 单位。
        //   一律改用 BossBarW 与新的内部偏移（左右各 7，间距 14，y = -21 与数字同一中线）。
        float x0 = 7f + nameW + 14f;               // 名字右缘 + 14
        float x1 = BossBarW - 7f - numW - 14f;     // 数字左缘 - 14
        if (bossHair != null)
        {
            bool on = x1 - x0 >= 20f;
            bossHair.gameObject.SetActive(on);
            if (on)
            {
                bossHair.rectTransform.anchoredPosition = new Vector2(x0, -21f);
                bossHair.rectTransform.sizeDelta = new Vector2(x1 - x0, 2f);
                // 【v0.2eq · 验收】只在拿到真实字宽后打一次：左右留白相等 = 居中
                if (!hairLogged && nameW > 1f)
                {
                    hairLogged = true;
                    Debug.Log("[首领条·发丝线] nameW=" + nameW.ToString("F0")
                        + " numW=" + numW.ToString("F0")
                        + " x0=" + x0.ToString("F0") + " x1=" + x1.ToString("F0")
                        + " 宽=" + (x1 - x0).ToString("F0")
                        + " 左留白=" + (x0 - 7f).ToString("F0")
                        + " 右留白=" + (BossBarW - 7f - x1).ToString("F0")
                        + " 中线=" + ((x0 + x1) * 0.5f).ToString("F0"));
                }
            }
        }
    }

    /// <summary>【v0.2ei】运行时圆角贴图（不新增美术资源）。
    /// gradMin=1 → 纯白（靠 Image.color 上色）；&lt;1 → 纵向渐变（顶 100% → 底 gradMin）。
    /// roundLeft / roundRight 只圆整条最外两端；内侧切口保持直角。</summary>
    static Sprite RoundedSprite(int w, int h, float radius, bool roundLeft, bool roundRight,
        float gradMin = 1f)
    {
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float t = h > 1 ? y / (float)(h - 1) : 1f;
            byte v = (byte)Mathf.RoundToInt(255f * Mathf.Lerp(gradMin, 1f, t));
            bool topRow = y >= h - 2;              // 顶两行提亮 = 金属上沿高光
            for (int x = 0; x < w; x++)
            {
                float a = 255f;
                float cx = x + 0.5f, cy = y + 0.5f;
                bool inLeft = roundLeft && cx < radius;
                bool inRight = roundRight && cx > w - radius;
                if ((inLeft || inRight) && (cy < radius || cy > h - radius))
                {
                    float ox = inLeft ? radius : w - radius;
                    float oy = cy < radius ? radius : h - radius;
                    float d = Mathf.Sqrt((cx - ox) * (cx - ox) + (cy - oy) * (cy - oy));
                    a = Mathf.Clamp01(radius - d + 0.5f) * 255f;
                }
                byte vv = topRow ? (byte)255 : v;
                px[y * w + x] = new Color32(vv, vv, vv, (byte)Mathf.RoundToInt(a));
            }
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "T_Round" + w + "x" + h;
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>血条几何自检：无头批处理截不到 Screen Space Overlay，只能把关键值打出来。</summary>
    public string BossBarDump()
    {
        if (bossBar == null) return "no bar";
        string seg = "";
        for (int i = 0; i < bossSegFills.Length; i++)
            seg += "Seg" + i + "=" + (bossSegFills[i] != null
                ? (bossSegFills[i].fillAmount * 100f).ToString("F0") + "%" : "-") + "  ";
        return "label=\"" + (bossNameLabel != null ? bossNameLabel.Text : "") + "\""
            + " num=\"" + (bossNum != null ? bossNum.text : "") + "\"  " + seg
            + " hair=" + (bossHair != null && bossHair.gameObject.activeSelf
                ? bossHair.rectTransform.sizeDelta.x.ToString("F0") : "off")
            + " barActive=" + bossBar.activeSelf
            + " size=" + bossBar.GetComponent<RectTransform>().sizeDelta.x.ToString("F0") + "x"
            + bossBar.GetComponent<RectTransform>().sizeDelta.y.ToString("F0")
            + " y=" + bossBar.GetComponent<RectTransform>().anchoredPosition.y.ToString("F0")
            + " nameFont=" + (bossNameLabel != null ? bossNameLabel.fontSize.ToString() : "-")
            + " nameW=" + (bossNameLabel != null ? bossNameLabel.Width.ToString("F0") : "-")
            + " hairX=" + (bossHair != null ? bossHair.rectTransform.anchoredPosition.x.ToString("F0") : "-")
            + " hairW=" + (bossHair != null ? bossHair.rectTransform.sizeDelta.x.ToString("F0") : "-")
            + " hairRight=" + (bossHair != null
                ? (bossHair.rectTransform.anchoredPosition.x + bossHair.rectTransform.sizeDelta.x).ToString("F0")
                : "-");
    }

    void BuildHud()
    {
        if (hudRoot != null) return;

        // 【P3-9 跨画布排序】关卡 HUD 必须**留在主画布内部**（嵌套），而不是自己开
        //   一个独立根画布 —— 独立根画布的 sortingOrder 一律画在整棵主画布之上，
        //   于是「材料够 -> 按 E 合成」这类**主画布内的弹窗**会被 HUD 压住。
        //   嵌套 order 20：压在主 HUD(0) 之上，在进化板(100)/选卡(200)/图鉴(6000) 之下。
        Canvas mainCanvas = UiScaler.Main();
        var hudGo = new GameObject("LevelHud", typeof(RectTransform));
        hudGo.layer = 5;
        if (mainCanvas != null)
        {
            hudGo.transform.SetParent(mainCanvas.transform, false);
            var hrt = hudGo.GetComponent<RectTransform>();
            hrt.anchorMin = Vector2.zero;
            hrt.anchorMax = Vector2.one;
            hrt.offsetMin = Vector2.zero;
            hrt.offsetMax = Vector2.zero;
        }
        else
        {
            hudGo.transform.SetParent(transform, false);   // 兜底：找不到主画布才退回独立根画布
        }
        Canvas canvas = hudGo.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = hudSortingOrder;
        if (mainCanvas == null)
        {
            // 只有作为独立根画布时才自带缩放；嵌套时缩放继承主画布（自带会二次缩放）
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = hudGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = UiScaler.Reference;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        uiFont = CjkFont.Get();
        white = MakeWhiteSprite();

        hudRoot = new GameObject("Hud", typeof(RectTransform));
        hudRoot.layer = 5;
        hudRoot.transform.SetParent(hudGo.transform, false);
        Stretch(hudRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

        // 【v0.2dx】发丝线横幅 + ④ 排版：整组居中，左缘 <470 时砍括号
        hairTop = MakeHairline(hudRoot.transform, "HairTop", -30f);
        hairBot = MakeHairline(hudRoot.transform, "HairBot", -86f);

        waveTitle = MakeSpaced(hudRoot.transform, "Wave", 32, 2f,
            new Color(0.961f, 0.937f, 0.882f), FontStyle.Bold, true, true);
        waveSub = MakeSpaced(hudRoot.transform, "Remain", 15, 1f,
            new Color(0.769f, 0.714f, 0.596f), FontStyle.Normal, false);

        dotText = MakeLabel(hudRoot.transform, "WaveDot", "·", 32, FontStyle.Bold,
            new Color(0.910f, 0.769f, 0.451f), TextAnchor.MiddleCenter);
        SetRect(dotText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -58f), new Vector2(26f, 42f));

        // ---- 首领血条（【v0.2eg】回滚原尺寸 + 三段，缝 4px）----
        bossBar = new GameObject("BossBar", typeof(RectTransform));
        bossBar.layer = 5;
        bossBar.transform.SetParent(hudRoot.transform, false);
        var brt = bossBar.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.5f, 1f);
        brt.anchorMax = new Vector2(0.5f, 1f);
        brt.pivot = new Vector2(0.5f, 1f);
        // 【v0.2ep · B 方案】整块缩到 640x40 并上移 16（-104 -> -88）：
        //   鼎文反馈「骷髅巨像 + 血条 + 首领战」三样占屏太大。
        //   进度：整块 129 -> 96 单位（-26%），与「首领战」行净间距 15 单位。
        brt.anchoredPosition = new Vector2(0f, -88f);
        brt.sizeDelta = new Vector2(BossBarW, 40f);

        // 【v0.2ei】A 方案：名字靠左 · 数字靠右 · 中间渐隐发丝线
        bossNameLabel = MakeSpaced(bossBar.transform, "BossName", 17, 1.6f,
            Color.white, FontStyle.Bold, false, true);
        var nrt = bossNameLabel.rect;
        nrt.anchorMin = nrt.anchorMax = new Vector2(0f, 1f);
        nrt.pivot = new Vector2(0f, 1f);
        nrt.anchoredPosition = new Vector2(7f, -8f);
        // 【v0.2ej】渐变金色：顶 #FFF4DC → 底 #D9AE62
        bossNameLabel.SetGradient(new Color(1f, 0.957f, 0.863f),
            new Color(0.851f, 0.682f, 0.384f));

        bossNum = MakeLabel(bossBar.transform, "BossNum", "", 15, FontStyle.Normal,
            Color.white, TextAnchor.MiddleRight);
        bossNum.supportRichText = true;
        // 【v0.2ej】与名字同一条金色渐变（略暗一档，保证「名字 > 数字」的层级）
        var bng = bossNum as GradText;
        if (bng != null) bng.Apply(new Color(1f, 0.949f, 0.831f), new Color(0.788f, 0.616f, 0.322f));
        var nrt2 = bossNum.rectTransform;
        nrt2.anchorMin = nrt2.anchorMax = new Vector2(1f, 1f);
        nrt2.pivot = new Vector2(1f, 0.5f);
        nrt2.anchoredPosition = new Vector2(-7f, -21f);
        nrt2.sizeDelta = new Vector2(260f, 22f);
        var bno = bossNum.gameObject.AddComponent<Outline>();
        bno.effectColor = new Color(0f, 0f, 0f, 0.43f);
        bno.effectDistance = new Vector2(1f, -1f);

        var hGo = new GameObject("BossHair", typeof(RectTransform));
        hGo.layer = 5;
        hGo.transform.SetParent(bossBar.transform, false);
        var hairt = hGo.GetComponent<RectTransform>();
        hairt.anchorMin = hairt.anchorMax = new Vector2(0f, 1f);
        hairt.pivot = new Vector2(0f, 0.5f);
        hairt.anchoredPosition = new Vector2(7f, -21f);
        hairt.sizeDelta = new Vector2(80f, 2f);
        bossHair = hGo.AddComponent<Image>();
        bossHair.sprite = HairFadeSprite();
        bossHair.color = new Color(0.937f, 0.816f, 0.573f, 0.82f);
        bossHair.raycastTarget = false;

        // 【v0.2eh】B 金属刻痕：外框 2px 深色底座 + 1px 钛金描边
        var baseGo = new GameObject("BarBase", typeof(RectTransform));
        baseGo.layer = 5;
        baseGo.transform.SetParent(bossBar.transform, false);
        var basert = baseGo.GetComponent<RectTransform>();
        basert.anchorMin = new Vector2(0.5f, 1f);
        basert.anchorMax = new Vector2(0.5f, 1f);
        basert.pivot = new Vector2(0.5f, 1f);
        basert.anchoredPosition = new Vector2(0f, -33f);
        basert.sizeDelta = new Vector2(BossBarW + 4f, 19f);
        var baseImg = baseGo.AddComponent<Image>();
        baseImg.sprite = RoundedSprite((int)BossBarW + 4, 19, 6f, true, true);
        baseImg.color = new Color(0.071f, 0.055f, 0.051f, 1f);
        baseImg.raycastTarget = false;

        var barBg = new GameObject("BarBg", typeof(RectTransform));
        barBg.layer = 5;
        barBg.transform.SetParent(bossBar.transform, false);
        var bgrt = barBg.GetComponent<RectTransform>();
        bgrt.anchorMin = new Vector2(0.5f, 1f);
        bgrt.anchorMax = new Vector2(0.5f, 1f);
        bgrt.pivot = new Vector2(0.5f, 1f);
        bgrt.anchoredPosition = new Vector2(0f, -32f);
        bgrt.sizeDelta = new Vector2(BossBarW, 15f);
        var bgImg = barBg.AddComponent<Image>();
        bgImg.sprite = RoundedSprite((int)BossBarW, 15, 5f, true, true);
        bgImg.color = new Color(0.094f, 0.059f, 0.055f, 1f);
        bgImg.raycastTarget = false;

        var frame = barBg.AddComponent<Outline>();
        frame.effectColor = new Color(0.588f, 0.470f, 0.329f, 0.35f);
        frame.effectDistance = new Vector2(1f, -1f);

        // 段缝 4px：外侧各留 2px 给圆角，中间两条缝，剩下的三等分
        const float SegGap = 3f;
        const float EdgeInset = 2f;
        bossSegW = (BossBarW - EdgeInset * 2f - SegGap * 2f) / 3f;
        bossSegInnerW = bossSegW;
        int innerW = Mathf.RoundToInt(bossSegW);
        for (int i = 0; i < 3; i++)
        {
            var fGo = new GameObject("SegFill" + i, typeof(RectTransform));
            fGo.layer = 5;
            fGo.transform.SetParent(barBg.transform, false);
            var frt = fGo.GetComponent<RectTransform>();
            frt.anchorMin = frt.anchorMax = new Vector2(0f, 0.5f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.anchoredPosition = new Vector2(EdgeInset + i * (bossSegW + SegGap), 0f);
            frt.sizeDelta = new Vector2(innerW, 13f);

            var fimg = fGo.AddComponent<Image>();
            // 【v0.2ei】只圆整条最外两端：第 1 段左角、第 3 段右角
            fimg.sprite = RoundedSprite(innerW, 13, 5f, i == 0, i == 2, 0.55f);
            fimg.type = Image.Type.Filled;
            fimg.fillMethod = Image.FillMethod.Horizontal;
            fimg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fimg.fillAmount = 1f;
            fimg.color = new Color(0.72f, 0.14f, 0.10f, 1f);
            fimg.raycastTarget = false;
            bossSegFills[i] = fimg;

            // 右端 1px 高光：跟着填充右缘走
            var eGo = new GameObject("Edge", typeof(RectTransform));
            eGo.layer = 5;
            eGo.transform.SetParent(fGo.transform, false);
            var ert = eGo.GetComponent<RectTransform>();
            ert.anchorMin = ert.anchorMax = new Vector2(0f, 0.5f);
            ert.pivot = new Vector2(1f, 0.5f);
            ert.anchoredPosition = new Vector2(innerW, 0f);
            ert.sizeDelta = new Vector2(1f, 13f);
            var eimg = eGo.AddComponent<Image>();
            eimg.sprite = white;
            eimg.color = new Color(1f, 0.769f, 0.667f, 0.75f);
            eimg.raycastTarget = false;
            bossSegEdges[i] = eimg;
        }

        // 段缝亮线：两条 1px，把断口刻出来
        for (int i = 1; i <= 2; i++)
        {
            var gGo = new GameObject("SegLine" + i, typeof(RectTransform));
            gGo.layer = 5;
            gGo.transform.SetParent(barBg.transform, false);
            var grt = gGo.GetComponent<RectTransform>();
            grt.anchorMin = grt.anchorMax = new Vector2(0f, 0.5f);
            grt.pivot = new Vector2(0f, 0.5f);
            grt.anchoredPosition = new Vector2(i * bossSegW + (i - 1) * SegGap + SegGap * 0.5f, 0f);
            grt.sizeDelta = new Vector2(1f, 13f);
            var gimg = gGo.AddComponent<Image>();
            gimg.sprite = white;
            gimg.color = new Color(0.769f, 0.588f, 0.431f, 0.43f);
            gimg.raycastTarget = false;
        }

        bossBar.SetActive(false);
        hudRoot.SetActive(false);
    }

    void Trace(string s)
    {
        string line = Time.time.ToString("F1") + "s  " + s;
        trace.Add(line);
        if (trace.Count > 400) trace.RemoveAt(0);
        Debug.Log("[LEVEL] " + line);
    }

    // ==================== UI 小工具 ====================
    Font LoadChineseFont() { return CjkFont.Get(); }

    static Sprite MakeWhiteSprite()
    {
        Texture2D tex = Texture2D.whiteTexture;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
    }

    Text MakeLabel(Transform parent, string name, string content, int size, FontStyle style, Color color, TextAnchor align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<GradText>();
        t.text = content;
        t.font = uiFont;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>【S3·i18n-2】英文侧的波次标签："Level 2 · Wave 1/3" / "Level 2 · Captain"。
    ///   波次名在数据里是中文（"第 2 关 · 波 1"），英文不复用它，避免 15 条无意义的表项。</summary>
    string WaveTagEN(int idx)
    {
        if (waves == null || idx < 0 || idx >= waves.Length) return "";
        WaveDef wd = waves[idx];
        string head = "Level " + wd.level;
        if (wd.captainWave) return head + " · Captain";
        return head + " · Wave " + WaveIndexInLevel(idx) + "/" + WaveCountInLevel(idx);
    }

    /// <summary>【v0.2dx】④ 排版：主标题 · 剩余敌人 同一行居中；左缘 &lt; 470 时砍掉括号。</summary>
    void SetWaveLine(string main, string sub)
    {
        bool boss = main == "首领战" || main == "Boss Fight";   // 【i18n】英文主标题
        if (boss != waveBossStyle)
        {
            ApplyWaveStyle(boss);
            lastWaveMain = "";   // 强制重排（字号/字距都变了）
            lastWaveSub = "";
        }
        if (main == lastWaveMain && sub == lastWaveSub) return;
        lastWaveMain = main;
        lastWaveSub = sub;

        waveTitle.Set(main);
        waveSub.Set(sub);
        if (dotText != null) dotText.gameObject.SetActive(!string.IsNullOrEmpty(sub));

        ReflowWaveLine();
    }

    /// <summary>按真实字宽把三段（标题 / 中点 / 剩余）排成居中一行，细线跟着宽度走。</summary>
    void ReflowWaveLine()
    {
        const float Gap = 14f;
        float tw = waveTitle.Width;
        float dw = dotText != null ? dotText.preferredWidth : 0f;
        float sw = string.IsNullOrEmpty(waveSub.Text) ? 0f : waveSub.Width;
        float total = tw + (sw > 0f ? Gap + dw + Gap + sw : 0f);

        // 兜底：Tab 板展开到 x=446，整组左缘不得进入 470
        bool trimmed = false;
        if (800f - total * 0.5f < 470f)
        {
            string m = waveTitle.Text;
            int cut = m.IndexOf('（');
            if (cut > 0)
            {
                waveTitle.Set(m.Substring(0, cut));
                tw = waveTitle.Width;
                total = tw + (sw > 0f ? Gap + dw + Gap + sw : 0f);
                trimmed = true;
            }
        }
        // 【S3·i18n-2】英文侧没有「（…）」，中文那招砍不到 → 再砍副标题尾巴的追加段
        //   （"  ·  OUT OF MATERIAL — kills refund" / "　【材料耗尽 · 打怪会回料】"），最多两段
        for (int guard = 0; guard < 2 && sw > 0f && 800f - total * 0.5f < 470f; guard++)
        {
            string sb = waveSub.Text;
            int c2 = sb.IndexOf("  ·  ");
            if (c2 <= 0) c2 = sb.IndexOf("　【");
            if (c2 <= 0) break;
            waveSub.Set(sb.Substring(0, c2));
            sw = waveSub.Width;
            total = tw + (Gap + dw + Gap + sw);
            trimmed = true;
        }
        if (trimmed)
            Debug.Log("[开波条·裁] 为避开 Tab 板砍掉后缀 → 宽 " + Mathf.Ceil(total)
                + " · 左缘 " + Mathf.Ceil(800f - total * 0.5f) + " · " + waveTitle.Text + " | " + waveSub.Text);

        float left = -total * 0.5f;
        waveTitle.rect.anchoredPosition = new Vector2(left + tw * 0.5f, -58f);

        if (sw > 0f)
        {
            dotText.rectTransform.sizeDelta = new Vector2(Mathf.Ceil(dw) + 4f, 42f);
            dotText.rectTransform.anchoredPosition = new Vector2(left + tw + Gap + dw * 0.5f, -58f);
            waveSub.rect.anchoredPosition =
                new Vector2(left + tw + Gap + dw + Gap + sw * 0.5f, -58f);
        }

        float hw = total + (waveBossStyle ? 100f : 120f);
        if (hairTop != null) hairTop.rectTransform.sizeDelta = new Vector2(hw, 2f);
        if (hairBot != null) hairBot.rectTransform.sizeDelta = new Vector2(hw, 2f);

        Debug.Log("[开波条] 宽 " + Mathf.Ceil(total) + " · 左缘 " + Mathf.Ceil(800f - total * 0.5f)
            + " · 文本 " + waveTitle.Text + " | " + waveSub.Text + " · 字距 " + waveTitle.spacing
            + " · 字号 " + waveTitle.fontSize);
    }

    /// <summary>【v0.2dz】逐字文本容器。</summary>
    SpacedText MakeSpaced(Transform parent, string name, int size, float sp, Color c, FontStyle st,
        bool shadow, bool outline = false)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, -58f);
        var comp = go.AddComponent<SpacedText>();
        comp.font = CjkFont.Get();
        comp.Configure(size, sp, c, st, shadow, outline);
        return comp;
    }

    /// <summary>【v0.2eb】首领战一套独立样式：34px / 字距 6 / 红线红点；打完切回 32/2 金。</summary>
    void ApplyWaveStyle(bool boss)
    {
        waveBossStyle = boss;
        // 【v0.2ep · B】首领战 34px/字距6 -> 29px/字距5：鼎文授权「必要时首领战也按比例缩」
        waveTitle.Configure(boss ? 29 : 32, boss ? 5f : 2f,
            new Color(0.961f, 0.937f, 0.882f), FontStyle.Bold, true, true);

        if (dotText != null)
            dotText.color = boss ? new Color(0.839f, 0.376f, 0.314f) : new Color(0.910f, 0.769f, 0.451f);

        Color line = boss ? new Color(0.839f, 0.275f, 0.227f, 0.85f)
                          : new Color(0.910f, 0.769f, 0.451f, 0.85f);
        if (hairTop != null) hairTop.color = line;
        if (hairBot != null) hairBot.color = line;

        Debug.Log("[开波条] 样式 → " + (boss ? "首领战 29/字距5/红线" : "普通 32/字距2/金线"));
    }

    /// <summary>金细线：两端渐隐，收住视觉重量。</summary>
    Image MakeHairline(Transform parent, string name, float y)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(480f, 2f);
        var img = go.AddComponent<Image>();
        img.sprite = HairFadeSprite();
        img.color = new Color(0.910f, 0.769f, 0.451f, 0.85f);
        img.raycastTarget = false;
        return img;
    }

    static Sprite s_hairFade;
    static Sprite HairFadeSprite()
    {
        if (s_hairFade != null) return s_hairFade;
        const int W = 256, H = 2;
        var px = new Color32[W * H];
        for (int x = 0; x < W; x++)
        {
            float t = x / (float)(W - 1);
            float k = 1f - Mathf.Abs(t * 2f - 1f);
            byte a = (byte)Mathf.RoundToInt(255f * Mathf.Pow(k, 1.2f));
            for (int y = 0; y < H; y++) px[y * W + x] = new Color32(255, 255, 255, a);
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.name = "T_WaveHair";
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        s_hairFade = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        return s_hairFade;
    }

    static void SetRect(RectTransform rt, Vector2 amin, Vector2 amax, Vector2 anchored, Vector2 size)
    {
        rt.anchorMin = amin;
        rt.anchorMax = amax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchored;
        rt.sizeDelta = size;
    }

    static void Stretch(RectTransform rt, float left, float right, float top, float bottom)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }
}
