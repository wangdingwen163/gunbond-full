using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class EnemyHealth : MonoBehaviour
{
    public AudioClip Deaclip;
    public int starth = 100;
    private int baseHp;
    private Vector3 baseScale;
    public EnemyKind kind = EnemyKind.Bunny;
    public bool isClone;

    // 【P4-2 · B6】精英标记（由 LevelDirector 在生成后、Start 前写入）
    [System.NonSerialized] public float eliteHpMul = 1f;
    [System.NonSerialized] public float eliteScaleMul = 1f;
    [System.NonSerialized] public int lootMul = 1;
    // 【P4-3】处决窗口：Boss 跪地时的受伤乘区（默认 1，窗口内 ×2）
    [System.NonSerialized] public float damageTakenMul = 1f;
    public bool frozen;

    /// <summary>【P3-14】象（大骷髅）：免疫控制（冻结/减速无效）—— 控场流对它失效，必须硬解。</summary>
    public bool controlImmune = true;
    /// <summary>【P3-14】象（大骷髅）的「骨甲」：每次受伤先扣固定值（下限 1）。逼玩家换高单发伤害的枪。</summary>
    public int boneArmorFlat = 3;

    /// <summary>【P3-14】是否免疫控制（只对大象生效）。</summary>
    public bool IsControlImmune { get { return controlImmune && kind == EnemyKind.Elephant; } }
    /// <summary>【P3-14】当前骨甲值（只对大象生效）。</summary>
    public int BoneArmor { get { return kind == EnemyKind.Elephant ? Mathf.Max(0, boneArmorFlat) : 0; } }

    // ---- 【P4-2 · B4】正面盾（Bulwark）----
    [Header("【P4-2 · B4】正面盾（Bulwark）")]
    [Tooltip("开 = 来自正面 ±frontShieldArc 的伤害按 frontShieldReduction 削减；绕后 / 爆炸（显式 explosion 标记）不受影响")]
    public bool frontShield;
    [Range(0f, 0.9f)] public float frontShieldReduction = 0.45f;
    [Tooltip("正面半角（度）。70 = 前方 140° 扇形（B4 调优：原 45 在围殴时几乎不触发）")]
    public float frontShieldArc = 60f;
    [System.NonSerialized] public int shieldBlockedCount;
    [System.NonSerialized] public int shieldAbsorbed;
    // 【B4 盾专项】全局累计：只给 harness 报告读，不影响玩法
    [System.NonSerialized] public static int TotalFrontBlocks;
    [System.NonSerialized] public static int TotalFrontAbsorbed;

    [Header("Frozen / 冰冻（P2-A3 2026-10-02）")]
    [Tooltip("冰冻持续时长上限（秒）。原实现是永久的，已修。")]
    public float frozenDuration = 3f;
    [Tooltip("冰冻易伤：被冻结的敌人额外受到的伤害比例（0.3 = +30%）")]
    public float frozenVulnerability = 0.3f;
    private float frozenUntil;

    [Tooltip("【P2-C1】被武器冻住时的减速比例（0 = 用全局 BuffRuntime.Player.freezeSlow）")]
    public float frostSlowOverride;

    [Header("Markers / 战局标记（P2-A2 2026-10-02）")]
    [Tooltip("被强化过的敌人红色标记强度（每层）")]
    public float buffMarkStrength = BuffRuntime.BuffMarkStrength;   // 【P2-C2】与进化板共用同一个常量

    // ---- 【P2-C5f】灼烧状态（纯视觉）----
    //   之前燃烧只有一个「头顶一把小火」的粒子，鼎文反馈“能看到但不明显”。
    //   现在叠加身体整体橙红呼吸染色（同样走 MaterialPropertyBlock）。
    bool burning;
    float burnUntil;

    /// <summary>由 EnemyBurn 每次跳伤时调用，维持「正在燃烧」的视觉。</summary>
    public void SetBurning(float duration)
    {
        burning = true;
        burnUntil = Time.time + Mathf.Max(0.2f, duration);
        RefreshTint();
    }

    /// <summary>熄火（燃烧结束时叫）。</summary>
    public void StopBurning()
    {
        if (!burning)
            return;
        burning = false;
        RefreshTint();
    }
    private Renderer[] markerRends;
    private MaterialPropertyBlock markerMpb;
    private Color markerColor = new Color(0f, 0f, 0f, 0f);

    // 【P4-9 第六刀】按 EnemyKind 给本体基色 —— 乘在 KayKit 骨纹贴图上，保留纹理细节。
    static readonly Color[] KindTint =
    {
        new Color(0.95f, 0.91f, 0.82f),   // Bunny    兔：暖灰
        new Color(0.90f, 0.80f, 0.68f),   // Bear     熊：深褐
        new Color(0.92f, 0.94f, 0.97f),   // Elephant 象：灰蓝
    };

    /// <summary>全局统一缩放（调档只改这个数；GUNBOND_TINTSCALE 可覆盖，取证用）。</summary>
    public static float TintScale = 1f;
    static bool tintScaleInit;

    // ---- 【P4-9 第七刀】敌人转亚光 ----
    //   "炫白"的主因不是本体反照率高，而是 Standard 材质的 _Glossiness=0.50 在白骨头上打出的镜面高光点。
    //   材质是 FBX 内嵌的（不能改资产），所以运行时把参数压掉；sharedMaterial 生效，全局只做一次。
    static readonly System.Collections.Generic.HashSet<Material> matteDone =
        new System.Collections.Generic.HashSet<Material>();

    void ApplyMatte()
    {
        var rs = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
        {
            var r = rs[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            var m = r.sharedMaterial;
            if (m == null || matteDone.Contains(m)) continue;
            string n = m.name == null ? "" : m.name.ToLowerInvariant();
            if (!n.Contains("skeleton")) continue;
            matteDone.Add(m);
            float g0 = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : -1f;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.42f);
            if (m.HasProperty("_GlossMapScale")) m.SetFloat("_GlossMapScale", 1f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 1f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            Debug.Log("[MATTE] " + m.name + " gloss " + g0.ToString("F2") + " -> 0.42, specular on");
        }
    }

    // 【P4-9 第八刀】这两个变体的基色锁死成绝对值，不跟随整体提亮：
    //   4 号 Minion（光骷髅头）—— 之前就是它把整组拉白
    //   3 号 Necromancer（右边带头发）—— 用户指定颜色不变
    static readonly Color PinMinion = new Color(0.66f, 0.63f, 0.57f);
    static readonly Color PinNecromancer = new Color(0.72f, 0.64f, 0.55f);

    /// <summary>按 kind 定基色。必须在 RefreshTint() 之前调用 —— 那是 MPB 第一次被写的地方。</summary>
    void ApplyBaseTintFromKind()
    {
        if (!tintScaleInit)
        {
            tintScaleInit = true;
            string s = System.Environment.GetEnvironmentVariable("GUNBOND_TINTSCALE");
            float v = 1f;
            if (!string.IsNullOrEmpty(s))
            {
                if (float.TryParse(s, out v) && v > 0f) TintScale = v;
            }
        }
        string nm = name == null ? "" : name;
        Color c;
        if (nm.Contains("Minion")) c = PinMinion;
        else if (nm.Contains("Necromancer")) c = PinNecromancer;
        else
        {
            int i = kind == EnemyKind.Bunny ? 0 : (kind == EnemyKind.Bear ? 1 : 2);
            c = KindTint[i];
        }
        c *= TintScale;
        // 【v0.2db】敌人与地面的分离度：饱和度 +8% / 亮度 +4%。
        //   地面是暖灰石砖，敌人骨架也是暖灰 → 远看糊在一起（可读性问题，不是纯审美）。
        float hh, ss, vv;
        Color.RGBToHSV(c, out hh, out ss, out vv);
        c = Color.HSVToRGB(hh, Mathf.Clamp01(ss * 1.08f), Mathf.Clamp01(vv * 1.04f));
        c.a = 1f;
        baseTint = c;
    }

    /// <summary>
    /// 【P4-9 第五刀】敌人本体基色。RefreshTint 的「无状态」分支原来写死 Color.white，
    /// 而它走 MaterialPropertyBlock —— MPB 会完全盖掉材质的 _Color，
    /// 所以之前把颜色调到材质上一点效果都没有（敌人永远纯白）。
    /// </summary>
    public Color baseTint = Color.white;

    /// <summary>设置基色并立刻刷新一次（基色变化要能马上看见）。</summary>
    public void SetBaseTint(Color c)
    {
        c.a = 1f;
        baseTint = c;
        markerColor = new Color(-1f, -1f, -1f, -1f);   // 强制下次 RefreshTint 不早退
        RefreshTint();
    }

    [Header("Health Bar / 头顶血条（P2-A2 2026-10-02）")]
    [Tooltip("最大生命（被人为强化后会跟着涨）。starth 是当前生命。")]
    public int maxHp;

    /// <summary>【P2-A2】活着的敌人登记表（给血条 UI 用，避免每帧 FindObjectsOfType）</summary>
    public static readonly List<EnemyHealth> All = new List<EnemyHealth>();

    /// <summary>当前血量比例（0~1）</summary>
    public float HpRatio { get { return maxHp <= 0 ? 0f : Mathf.Clamp01((float)starth / maxHp); } }

    /// <summary>最大生命 / 基准生命 —— 血条用它把「生命强化」画成更宽的条</summary>
    public float MaxHpWidthMul { get { return baseHp <= 0 ? 1f : (float)maxHp / baseHp; } }

    /// <summary>该类敌人被强化过的层数（0 = 没被强化）</summary>
    public int BuffLayers { get { return BuffRuntime.Get(kind).buffLayers; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainResetAll()
    {
        All.Clear();
    }

    void OnEnable()
    {
        if (!All.Contains(this))
            All.Add(this);
    }

    void OnDisable()
    {
        All.Remove(this);
    }

    private bool firstHitDone;
    private float splitTimer;
    private float splitDelay = -1f;
    private bool hasSplit;
    private AudioSource audioSource;
    private ParticleSystem enenrypar;
    private Animator enemyani;
    private CapsuleCollider enecollider;
    public bool isdead = false;
    private bool isth = false;

    [Tooltip("【P2.5-③】死亡后多久开始下沉消失（秒）。KayKit 的 Death_A 没有 StartSinking 动画事件，改由代码补；老素材仍由 clip 事件触发（重复调用无害）。")]
    public float deathSinkDelay = 1.2f;

    [Header("Drop Settings")]
    public GameObject dropPrefab;          // ⭐ 死亡掉落实体
    public float dropHeightOffset = 0.2f;  // ⭐ 掉落物的 Y 偏移
    public GameObject dropPrefab1;
    public float dropHeightOffset1 = 0.2f;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        // 【P2-C5】受击火花：导入包默认 startLifetime = 5s / startSpeed = 10，
        //   每次挨打都在玩家眼前撒一把 5 秒不散的火花 → 按特效总强度缩放。
        //   另外不能直接用 GetComponentInChildren：部分敌人身上 DeathParticles
        //   排在 HitParticles 前面，会误取到「死亡爆炸」当受击特效。
        enenrypar = FindHitParticles();
        LiftHitParticlesToBody();
        // 整个敌人身上的粒子都缩（受击 + 死亡）；
        // 注意这里**不用** ApplyExplosion —— 受击火花基础值本来就小，再压一半就看不见了
        FxScale.ApplyIn(gameObject, 1f);
        // 【P2.5-②】换皮后 Animator 搬到了模型根（Visual_Kenney）上。
        //   这里改成「先自己，再子级」，两种摆法都能取到；否则第 438 行 SetTrigger 会空引用。
        enemyani = GetComponent<Animator>();
        if (enemyani == null) enemyani = GetComponentInChildren<Animator>(true);
        enecollider = GetComponent<CapsuleCollider>();

        // 新增：空值判断，避免缺少组件导致空引用报错
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        if (enecollider == null) enecollider = gameObject.AddComponent<CapsuleCollider>();

        kind = BuffRuntime.DetectKind(gameObject);
        MetaProgress.NoteEnemySeen(kind);        // 【P4-5c】图鉴「敌人」页用（存档级，只记一次）
        TipToast.ShowEnemyTipOnce(kind);         // 【修】每局第一次才提示（运行时判重，不落档）
        baseHp = starth;
        maxHp = starth;                     // 【P2-A2】默认最大生命 = 当前生命
        baseScale = transform.localScale;
    }

    /// <summary>【P2-C5】优先取名字里带 Hit 的那个粒子系统；实在没有再退回第一个。</summary>
    ParticleSystem FindHitParticles()
    {
        ParticleSystem[] all = GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null)
                continue;
            if (all[i].gameObject.name.Contains("Hit"))
                return all[i];
        }
        return all.Length > 0 ? all[0] : null;
    }

    /// <summary>【2026-10-27】受击火花抬到躯干高度。
    ///
    /// 鼎文实机反馈：「打中有些怪物后地面出现闪光」。dump 实测（`GB_PARTICLEDUMP=1`）：
    ///   受击粒子 HitParticles 的局部 y 是 0.5，但小体型敌人（兔）根缩放小 → **世界 y 只有 0.16**，
    ///   一开打就在脚下喷粒子，俯视看就是“地面闪光”。大体型（熊 y=0.61）就不明显。
    /// 做法：世界高度低于 0.5m 的抬到 0.55m（约躯干中心），不改 prefab、不改粒子本身。
    void LiftHitParticlesToBody()
    {
        // 受击 + 死亡两套粒子都要抬：鼎文 2026-10-27 21:55 反馈
        //   「再战一局打死第一个怪，脚下有黄色光」——那就是 DeathParticles 在脚底喷锥形火花。
        LiftOne(enenrypar);
        if (enenrypar == null) return;
        ParticleSystem[] all = GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null || all[i] == enenrypar) continue;
            if (all[i].gameObject.name.Contains("Death")) LiftOne(all[i]);
        }
    }

    void LiftOne(ParticleSystem ps)
    {
        if (ps == null) return;
        Vector3 wp = ps.transform.position;
        if (wp.y >= 0.5f) return;
        float rootScale = Mathf.Max(0.01f, transform.lossyScale.y);
        Vector3 lp = ps.transform.localPosition;
        lp.y += (0.55f - wp.y) / rootScale;
        ps.transform.localPosition = lp;
        Debug.Log("[FX] " + name + " " + ps.gameObject.name
            + " 抬升 世界y " + wp.y.ToString("F2") + " -> 0.55");
    }

    private void Start()
    {
        if (!isClone)
            ApplyKindStats();
        else
            firstHitDone = false;

        // 【P4-2 · B6】精英倍率：在 ApplyKindStats 之后叠，保证基础公式只有一份
        if (eliteHpMul > 1.001f) ScaleCurrentHp(eliteHpMul, false);   // 【丙】精英不吃封顶
        if (eliteScaleMul > 1.001f) ScaleSize(eliteScaleMul);

        ApplyMatte();              // 【P4-9 第七刀】先转亚光（去掉镜面高光点，这才是"炫白"的主因）
        ApplyBaseTintFromKind();   // 【P4-9 第六刀】基色必须在 RefreshTint 之前定好
        RefreshTint();   // 【P2-A2】新刷出来的敌人也要带上"被强化"标记（MPB 第一次被写的地方）
        Debug.Log("[TINT] " + name + " kind=" + kind + " scale=" + TintScale.ToString("F2")
            + " color=" + baseTint.ToString("F3"));

        // 【P4-2 · B2】按 EnemyRoleTag 挂行为组件（术士=保持距离+抛弹）。
        //   ★ 放在 Start() 而不是 Spawn()：Spawn 是死代码，任何刷怪路径都绕不过生命周期。
        EnemyRoleBehavior.Install(gameObject);
    }

    void ApplyKindStats()
    {
        var stats = BuffRuntime.Get(kind);
        starth = Mathf.Max(1, Mathf.RoundToInt(baseHp * stats.hpMul));
        maxHp = starth;                     // 【P2-A2】把强化后的生命记为最大值（血条宽度用它）
        ClampElephantHp();                  // 【丙】出生时就封顶，避免首帧血条虚高
        transform.localScale = baseScale * stats.sizeMul;

        NavMeshAgent navAgent = GetComponent<NavMeshAgent>();
        if (navAgent != null)
        {
            navAgent.radius *= stats.sizeMul;
            navAgent.height *= stats.sizeMul;
        }
    }

    /// <summary>【P4-12 · 丙】巨像（象）的生命强化上限倍率 —— 420 血 ×3.1 倍已实测打不动，
    ///   封顶 2.0（135 → 270）。精英倍率不走这条上限（那是刻意的设计强度）。</summary>
    public const float ElephantHpCapMul = 2.0f;

    /// <summary>【2026-11-14 · 4a ①】骨甲减伤比例（旧版是固定 -3，对 1 伤武器免疫、对 AR 砍 60%）。</summary>
    public const float BoneArmorReduction = 0.35f;

    void ClampElephantHp()
    {
        if (kind != EnemyKind.Elephant) return;
        // 【2026-11-13 修 bug】巨像长（isClone，队长）血量是表里直写的 300，
        //   但它的 baseHp 仍来自 prefab（40）⇒ 封顶算出 80，一吃「生命强化」就把 300 压成 80。
        //   实机日志：`[CAPTAIN] 阶段2 巨像长 hp=34/80` —— 队长被打回杂兵血量。
        //   队长/分裂体自带设计血量，不参与这条上限。
        if (isClone) return;
        int cap = Mathf.Max(1, Mathf.RoundToInt(baseHp * ElephantHpCapMul));
        if (maxHp > cap)
        {
            Debug.Log("[丙] 巨像生命封顶：" + maxHp + " → " + cap + "（基础 " + baseHp + " ×" + ElephantHpCapMul.ToString("F1") + "）");
            maxHp = cap;
            if (starth > cap) starth = cap;
        }
    }

    /// 【P2-A1 · 2026-10-02】场上已有的敌人也要吃到「生命强化」增量。
    /// 口径与 Start() 的 baseHp * stats.hpMul 一致：按增量乘，不重置。
    public void ScaleCurrentHp(float mul) { ScaleCurrentHp(mul, true); }

    /// <param name="fromBuff">true = 来自「生命强化」（受丙的上限约束）；false = 精英倍率（不受限）</param>
    public void ScaleCurrentHp(float mul, bool fromBuff)
    {
        if (mul <= 0f || Mathf.Approximately(mul, 1f))
            return;
        starth = Mathf.Max(1, Mathf.RoundToInt(starth * mul));
        maxHp = Mathf.Max(1, Mathf.RoundToInt(maxHp * mul));   // 【P2-A2】最大值同步，血条才会变宽
        if (fromBuff) ClampElephantHp();                       // 【丙】巨像封顶
    }

    /// 【P2-A1 · 2026-10-02】场上已有的敌人也要吃到「体积强化」增量。
    public void ScaleSize(float mul)
    {
        if (mul <= 0f || Mathf.Approximately(mul, 1f))
            return;
        transform.localScale *= mul;
        NavMeshAgent nav = GetComponent<NavMeshAgent>();
        if (nav != null)
        {
            nav.radius *= mul;
            nav.height *= mul;
        }
    }

    void Update()
    {
        if (isth)
        {
            transform.Translate(-transform.up * Time.deltaTime);
        }

        TickSplit();
        TickFrozen();
        TickBurn();
    }

    /// <summary>【P2-C5f】燃烧期间每帧刷新——颜色在呼吸变化，不刷就看不出脉动。</summary>
    void TickBurn()
    {
        if (!burning)
            return;
        if (Time.time >= burnUntil)
        {
            StopBurning();
            return;
        }
        RefreshTint();
    }

    /// <summary>
    /// 【P2-A3 · 2026-10-02】冰冻改为「有时长上限」。
    /// 原实现：`if (freezeSlow > 0.001f) frozen = true;` —— 全文没有任何置回 false，
    /// 一旦被打中就永久减速（最高 −80%）且玩家看不出来。
    /// </summary>
    void TickFrozen()
    {
        if (!frozen)
            return;
        if (Time.time >= frozenUntil)
        {
            frozen = false;
            RefreshTint();
        }
    }

    void ApplyFrozen(float duration = -1f)
    {
        if (IsControlImmune)
            return;                                  // 【P3-14】象免疫冻结/减速
        frozen = true;
        float d = duration > 0f ? duration : frozenDuration;
        frozenUntil = Time.time + Mathf.Max(0.5f, d);
        RefreshTint();
    }

    /// <summary>
    /// 【P2-C1 · FROST 材料】被武器命中时触发的冻结（区别于全局 freezeSlow 强化）。
    /// 减速值存在敌人自己身上，所以不同敌人可以被不同武器冻到不同程度。
    /// </summary>
    public void ApplyFrost(float duration, float slow, float vulnerability)
    {
        if (slow > 0f)
            frostSlowOverride = slow;
        if (vulnerability > frozenVulnerability)
            frozenVulnerability = vulnerability;
        ApplyFrozen(duration);
    }

    /// <summary>
    /// 【P2-A2 · 2026-10-02】统一染色（把「代价」变成战局里看得见的东西）：
    ///   * 冰冻中        -> 蓝（优先级最高，因为是即时状态）
    ///   * 该类被强化过  -> 越红越强（层数 × buffMarkStrength），兑现亮点三「敌人即风险标签」
    ///   * 都没有        -> 白（原色）
    /// 用 MaterialPropertyBlock，不改共享材质（因此多个同类敌人可各自不同色）。
    /// </summary>
    /// <summary>【P4-11b】分裂体专用：把从父体复制过来的 MaterialPropertyBlock 清掉。
    /// MaterialPropertyBlock 会跟着 Instantiate 复制 ⇒ 被烧过的巨像分裂出的小怪会永久橙红发光。</summary>
    public void ClearInheritedTint()
    {
        var rends = GetComponentsInChildren<Renderer>(true);
        var mpb = new MaterialPropertyBlock();
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null || rends[i] is ParticleSystemRenderer) continue;
            rends[i].SetPropertyBlock(mpb);   // 空 block = 回到材质本色
        }
        markerColor = new Color(-1f, -1f, -1f, -1f);
        markerMpb = null;
        markerRends = null;
        burning = false;
        frozen = false;
        RefreshTint();
    }

    public void RefreshTint()
    {
        int layers = BuffRuntime.Get(kind).buffLayers;

        Color c;
        if (frozen)
            c = new Color(0.12f, 0.45f, 1f, 1f);   // 【P2-A3b】加深加饱和（原 0.45/0.78/1 太淡，看不出）
        else if (burning)
        {
            // 【P2-C5f】灼烧：橙红 ↔ 亮黄 呼吸（约 1.4s 一个周期）
            //   比“头顶一把小火”显眼得多，而且远距离也能一眼分辨
            float k = 0.5f + 0.5f * Mathf.Sin(Time.time * 9f);
            c = Color.Lerp(new Color(1f, 0.28f, 0.04f), new Color(1f, 0.78f, 0.22f), k);
        }
        else if (layers > 0)
            c = Color.Lerp(baseTint, new Color(1f, 0.25f, 0.15f), Mathf.Clamp01(layers * buffMarkStrength));
        else
            c = baseTint;

        if (c == markerColor)
            return;
        markerColor = c;

        if (markerRends == null)
            markerRends = GetComponentsInChildren<Renderer>(true);
        if (markerMpb == null)
            markerMpb = new MaterialPropertyBlock();

        for (int i = 0; i < markerRends.Length; i++)
        {
            Renderer r = markerRends[i];
            if (r == null)
                continue;
            r.GetPropertyBlock(markerMpb);
            markerMpb.SetColor("_Color", c);      // Standard
            markerMpb.SetColor("_BaseColor", c);  // URP/Lit
            r.SetPropertyBlock(markerMpb);
        }
    }

    void TickSplit()
    {
        if (isdead || isClone || hasSplit)
            return;

        var stats = BuffRuntime.Get(kind);
        if (stats.splitCount <= 0)
            return;

        if (splitDelay < 0f)
            splitDelay = System.Environment.GetEnvironmentVariable("GB_SPLITTEST") == "1"
                ? 4f : UnityEngine.Random.Range(12, 16);

        splitTimer += Time.deltaTime;
        if (splitTimer >= splitDelay)
            DoSplit(stats.splitCount);
    }

    void DoSplit(int extraCopies)
    {
        if (hasSplit || isdead || extraCopies <= 0)
            return;

        hasSplit = true;
        isClone = true;

        starth = Mathf.Max(1, starth / 2);
        maxHp = Mathf.Max(1, maxHp / 2);    // 【P2-A2】最大值同步
        transform.localScale *= 0.5f;

        NavMeshAgent navAgent = GetComponent<NavMeshAgent>();
        if (navAgent != null)
        {
            navAgent.speed *= 1.25f;
            navAgent.radius *= 0.5f;
            navAgent.height *= 0.5f;
        }

        for (int i = 0; i < extraCopies; i++)
        {
            float ang = extraCopies == 1 ? 90f : (360f / extraCopies) * i;
            Vector3 pos = transform.position + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * 1.4f;
            GameObject clone = Instantiate(gameObject, pos, transform.rotation);

            // 【P4-11 · 2026-11-01】分裂体不继承「临时视觉」，也不允许再分裂。
            //   Instantiate 连子对象一起复制 ⇒ 运行时挂上去的 BurnFire / 蓄力圆盘
            //   会被复制成第二份（火苗翻倍、脚下多一个发光圆盘）。
            //   同时 isClone/hasSplit 是非序列化字段，克隆体拿的是默认值 false
            //   ⇒ 克隆体还能再分裂一次。这里显式写死。
            var ceh = clone.GetComponent<EnemyHealth>();
            if (ceh != null)
            {
                ceh.isClone = true;
                ceh.hasSplit = true;
            }
            // 【2026-11-01】分裂体不画砸地光环（剥离只能删掉"继承的那个"，SetRing 还会再建）
            var cbai = clone.GetComponent<EnemyBehemothAI>();
            if (cbai != null) { cbai.suppressRing = true; cbai.SetRingPublic(false); }
            // 【v0.2cu】守卫长的常驻红环 / 召唤者的绿色法阵：克隆体不是队长，也不该再亮法阵。
            //   之前只剥离了 BehemothSlamRing/RunnerChargeRing → 队长分裂后克隆体带着红环跑，
            //   而且它自己的 Start() 会再建一个 ⇒ 两个红盘叠在一起（鼎文：光环 + 漏光）。
            var ccap = clone.GetComponent<EnemyCaptain>();
            if (ccap != null) ccap.suppressRing = true;
            var csum = clone.GetComponent<EnemySummonerAI>();
            if (csum != null) csum.suppressSigil = true;
            var cb = clone.GetComponent<EnemyBurn>();
            if (cb != null) Destroy(cb);
            if (ceh != null) ceh.ClearInheritedTint();   // 【P4-11b】MPB 会被 Instantiate 复制

            // 【P4-11b】诊断：分裂体身上所有带 Renderer 的子对象（下次日志直接看有没有「光」）
            {
                var diag = new System.Text.StringBuilder("[分裂] 克隆体渲染件：");
                foreach (var rr in clone.GetComponentsInChildren<Renderer>(true))
                {
                    if (rr == null) continue;
                    var mm = rr.sharedMaterial;
                    diag.Append(" ").Append(rr.name).Append("(")
                        .Append(mm != null ? mm.name : "-");
                    if (mm != null && mm.HasProperty("_EmissionColor"))
                    {
                        Color e = mm.GetColor("_EmissionColor");
                        diag.Append(",em=").Append(e.r.ToString("F2")).Append("/").Append(e.g.ToString("F2"));
                    }
                    diag.Append(")");
                }
                Debug.Log(diag.ToString());
            }
            var strip = new System.Collections.Generic.List<GameObject>();
            // 【v0.2dd】优先按 TempVisual 组件清空：新特效只要挂了标记就不会漏
            var tvAll = clone.GetComponentsInChildren<TempVisual>(true);
            for (int ti = 0; ti < tvAll.Length; ti++)
            {
                if (tvAll[ti] == null) continue;
                var g = tvAll[ti].gameObject;
                Debug.Log("[分裂] 剥离 TempVisual：" + g.name);
                if (g.transform.parent != null) g.transform.SetParent(null, true);
                Destroy(g);
            }
            foreach (var t in clone.GetComponentsInChildren<Transform>(true))
            {
                if (t == null) continue;
                // 【P4-11c】BehemothSlamRing = 巨像砸地环（M_Tracer），分裂时会「继承 1 个 + Awake 再建 1 个」
                if (t.name == "BurnFire" || t.name == "RunnerChargeRing"
                    || t.name == "CaptainRing" || t.name == "SummonSigil"
                    || t.name.StartsWith("BehemothSlamRing") || t.name.StartsWith("EntryFx"))
                    strip.Add(t.gameObject);
            }
            for (int k = 0; k < strip.Count; k++)
            {
                Debug.Log("[分裂] 剥离克隆体继承的临时视觉：" + strip[k].name);
                Destroy(strip[k]);
            }

            NavMeshAgent cloneNav = clone.GetComponent<NavMeshAgent>();
            if (cloneNav != null)
            {
                cloneNav.Warp(pos);
            }
        }
    }

    private float hitFxWindow = -999f;
    private int hitFxCount;

    /// 【2026-11-15 · P2-1】每只巨像第一次受伤打一行「入射 → 实扣」，用于实证骨甲 −35% / 狙击无视
    bool armorLogged;

    /// <summary>【P4-11b】第 5 个参数 silentFx：只扣血不放命中火花/音效。
    /// 灼烧每秒跳伤一次，若每次都放命中火花，头部会一直闪一坨橙白 —— 那才是「火苗太大」的真身。</summary>
    public void takedamage(int amount, Vector3 hitpoint, float mergeWindow = 0f, bool explosion = false, bool silentFx = false,
        bool ignoreBoneArmor = false)
    {
        if (isdead == true)
            return;

        if (Time.time - hitFxWindow >= 1f)
        {
            hitFxWindow = Time.time;
            hitFxCount = 0;
        }
        if (hitFxCount < 2 && !silentFx)
        {
            hitFxCount++;
            // 【P2.5·S5-5】库优先；库里没有（如「敌人受伤」有机音待补）则回退旧 clip
            if (!SoundLibrary.PlayAt(HurtEventId(), transform.position, 0.9f))
                audioSource.Play();
            if (enenrypar != null)
            {
                enenrypar.transform.position = hitpoint;
                enenrypar.Play();
            }
        }

        if (!firstHitDone)
        {
            firstHitDone = true;
            float reduce = BuffRuntime.Get(kind).firstHitReduce;
            if (reduce > 0f)
                amount = Mathf.Max(1, Mathf.RoundToInt(amount * (1f - reduce)));
        }

        // 【P2-A3b · 2026-10-02】冰冻易伤：已被冻结的敌人多吃 frozenVulnerability（默认 +30%）。
        // 原冰冻只有减速，而小怪 2~3 枪就死 -> 减速窗口根本用不上，等于废卡。
        // 加易伤后，冰冻立刻对**所有**敌人有价值（可控的增伤 debuff）。
        // 注：本帧刚刚触发冻结的那一下**不**吃加成（frozen 在下面才置位）。
        bool vulnerableHit = false;
        if (frozen && frozenVulnerability > 0f)
        {
            amount = Mathf.Max(1, Mathf.RoundToInt(amount * (1f + frozenVulnerability)));
            vulnerableHit = true;
        }

        // 【P4-3】处决窗口：受伤 ×2（在盾/骨甲之前，窗口内所有来源都吃）
        if (damageTakenMul > 1.001f)
            amount = Mathf.Max(1, Mathf.RoundToInt(amount * damageTakenMul));

        // 【P4-2 · B4】正面盾：按「命中点相对朝向」判定，±45° 内减 60%。
        //   点积 >= cos(半角) 才算正面 —— 绕后打满；爆炸走显式 explosion 标记直接绕过。
        //   【2026-10-26 修】旧版用「命中点离轴心 < 0.2m」当爆炸代理，结果玩家瞄准中心射出的
        //   普通弹也被当成中心命中吃掉盾（70s/317 发实战 0 次格挡）。现在爆炸只在调用处显式标记。
        if (frontShield && !explosion)
        {
            Vector3 dir = hitpoint - transform.position;
            dir.y = 0f;
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (dir.sqrMagnitude > 1e-4f && fwd.sqrMagnitude > 0.0001f
                && Vector3.Dot(fwd.normalized, dir.normalized) >= Mathf.Cos(frontShieldArc * Mathf.Deg2Rad))
            {
                int blocked = Mathf.Max(1, Mathf.RoundToInt(amount * frontShieldReduction));
                amount = Mathf.Max(1, amount - blocked);
                shieldBlockedCount++;
                shieldAbsorbed += blocked;
                TotalFrontBlocks++;
                TotalFrontAbsorbed += blocked;
            }
        }

        // 【P3-14 → 2026-11-14 · 4a ①】骨甲从「固定 -3」改「-35% 比例」。
        //   旧式 max(1, amount-3) 的数学后果：对 1 伤武器（喷火）完全无效，
        //   却把 AR（5）砍成 2（-60%）—— 与「逼玩家换高单发」的意图相反。
        //   比例减伤对高单发更友好，配合狙击「无视骨甲」形成明确的破甲定位。
        // 【2026-11-15 · P2-1 实证】记下"进骨甲之前"的值，才能证明减的是 35%
        int beforeBone = amount;
        int boneArmor = BoneArmor;
        if (boneArmor > 0 && !ignoreBoneArmor)
            amount = Mathf.Max(1, Mathf.RoundToInt(amount * (1f - BoneArmorReduction)));
        if (kind == EnemyKind.Elephant && !armorLogged)
        {
            armorLogged = true;
            Debug.Log("[甲壳] 巨像 入射 " + beforeBone + " → 实扣 " + amount
                + (boneArmor <= 0 ? "（无骨甲）"
                   : ignoreBoneArmor ? "（忽略骨甲 · 狙击/爆炸）"
                   : "（骨甲 −" + Mathf.RoundToInt(BoneArmorReduction * 100f) + "%）")
                + " ｜ 来源 " + (silentFx ? "灼烧 tick" : explosion ? "爆炸" : "直击"));
        }

        if (BuffRuntime.Player.freezeSlow > 0.001f)
            ApplyFrozen();

        // 【P2-A2-③ · 2026-10-02】受击伤害数字：
        // 让「伤害强化 / 首击减伤 / 冰冻易伤」都能被看见（之前只存在于面板文字里）
        DamageNumberUI.instance?.Show(hitpoint, amount, vulnerableHit, transform, mergeWindow);

        starth -= amount;
        if (starth <= 0)
            death();
    }

    private void death()
    {
        // 新增：防止重复触发死亡逻辑（避免多次范围伤害）
        if (isdead) return;
        isdead = true;

        // 【M4 · 成就】守卫长击杀计数（分裂克隆体不算队长）
        var capTag = GetComponent<EnemyCaptain>();
        if (capTag != null && !capTag.suppressRing) LevelDirector.NotifyCaptainKilled();

        // 【P4-13 修·负数血】超杀会让 starth 变成负数（-1/54），日志和自查面板都会被带偏；
        //   这里归零 —— "血量为负"从来不是一个有意义的状态。
        if (starth < 0) starth = 0;

        // 【P4-13 修·负数血】死的那一刻就从 EnemyHealth.All 摘除。
        //   原来只在 OnDisable（真正 Destroy）时摘 ⇒ 尸体下沉的 1.2~1.7s 里仍留在"活体表"里，
        //   血条 UI / 波次自查每帧都会摸到它（日志里 `hp=0` `hp=-1` 还在场就是这么来的）。
        All.Remove(this);

        var attack = GetComponent<EnemyAttack>();
        if (attack != null)
            attack.enabled = false;

        // 原有：掉落物逻辑（保留不变，仅优化dropPrefab1的注释）
        if (dropPrefab != null)
        {
            Vector3 dropPos = transform.position + Vector3.up * dropHeightOffset;
            Instantiate(dropPrefab, dropPos, Quaternion.identity);
        }
        if (dropPrefab1 != null)
        {
            Vector3 dropPos = transform.position + Vector3.up * dropHeightOffset1;
            GameObject drop = Instantiate(dropPrefab1, dropPos, Quaternion.identity);
            Destroy(drop, 1f); // 1秒后消失
            for (int di = 1; di < Mathf.Clamp(lootMul, 1, 6); di++)
            {
                GameObject extra = Instantiate(dropPrefab1, dropPos + (Vector3)(UnityEngine.Random.insideUnitCircle * 0.35f), Quaternion.identity);
                Destroy(extra, 1f);
            } // ⭐ 1秒后消失
        }

        // 原有：计分与死亡状态逻辑（保留不变）
        ScoreBoard.scroes += 10 * Mathf.Clamp(lootMul, 1, 6);
        BuffRuntime.killsThisRun += 1;   // 【2026-11-13 · F】残响用的击杀计数（与分数解耦）
        BuffRuntime.NotifyEnemyKilled();
        GameManager.NotifyKill();

        // 【v0.2fi · 出卡门槛】击杀**直接 +1 材料**（掉落物保留，捡了再 +1）。
        //   为什么：纯靠跑过去捡球，前 90 秒常常凑不齐首卡；实测一局 81.3s / 0 张卡。
        //   现在 = 保底 1 + 掉落 1，首卡约 30~40 秒到，且不用回头捡。
        // 【2026-11-14 · 4a B甲】击杀回料 1 → 0.5。
        //   实测（564s 一局）：收入 = 开局 50 + 补给 341 + 击杀 257 ≈ 650，只花了 ~256 → 峰值 392。
        //   补给的杠杆已经到边际（砍了 30% 也没压力），真正的池子是击杀回料。砍半后约 -128 料/局。
        //   出卡节奏**不动**：AddCollected 仍按 1 计（卡的门槛与弹药经济解耦）。
        // 【2026-11-15 · C甲】0.5 -> 0.35（约 -30% 收入）。依据：第三轮峰值 225、0 枯竭、
        //   四局没一局见底；鼎文原话「经济要再紧一刀」。击杀仍是最大的一块池子。
        MaterialWallet.mat += EconomyTuning.KillMaterial;   // 【M15】原 0.35 硬编码 → 统一真源
        BuffRuntime.AddCollected(1);
        if (UnityEngine.Random.Range(0, 10) < Mathf.Clamp(lootMul, 1, 9))
            HeartPickup.Spawn(transform.position + Vector3.up * dropHeightOffset);

        if (enemyani != null) enemyani.SetTrigger("DEA");

        // 【S4-1】击杀碎片：自制骨屑（骷髅）优先；没有则静默跳过，不影响死亡流程
        FxLibrary.PlayKillDebris(transform.position + Vector3.up * 0.6f);

        // 【P2.5-③】老素材靠 Death clip 上的 StartSinking 动画事件消失；
        //   换成 KayKit 骷髅后新 clip 无该事件 -> 尸体永久躺在原地。代码补上。
        if (deathSinkDelay > 0f) Invoke("StartSinking", deathSinkDelay);
        else StartSinking();

        // 【P4-13 修·负数血】保险：Invoke 只在「组件启用 + 物体激活」时才会跑，
        //   任何一处把 EnemyHealth 关掉，尸体就永久躺在场上（而且每次都进残留 dump）。
        //   Destroy(obj, t) 由引擎自己计时，不吃这套状态机。
        Destroy(gameObject, Mathf.Max(0.4f, deathSinkDelay + 0.7f));
        var colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = false;

        // 新增：空值判断，避免缺少NavMeshAgent/Rigidbody报错
        NavMeshAgent navAgent = GetComponent<NavMeshAgent>();
        if (navAgent != null) navAgent.enabled = false;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        // 【P4-2 · B4】盾兵死亡小结：证明"正面真的挡过"，也给平衡留一手数据
        if (frontShield && shieldBlockedCount > 0)
            Debug.Log("[BULWARK] " + name + " 正面挡下 " + shieldBlockedCount + " 次 · 减伤 " + shieldAbsorbed);

        // 【P2.5·S5-5】死亡音：库优先（SFX_Death_Small/Big），找不到回退 Deaclip
        if (!SoundLibrary.PlayAt(DeathEventId(), transform.position, 1f))
        {
            audioSource.clip = Deaclip;
            audioSource.Play();
        }
    }

    /// <summary>【P2.5·S5-5】受伤音事件名（按敌人档位）</summary>
    string HurtEventId()
    {
        switch (kind)
        {
            case EnemyKind.Bunny: return "SFX_Enemy_Hurt_Fast";
            case EnemyKind.Bear: return "SFX_Enemy_Hurt_Tank";
            default: return "SFX_Enemy_Hurt_Big";
        }
    }

    /// <summary>【P2.5·S5-5】死亡音事件名（小碎 / 大塌）</summary>
    string DeathEventId()
    {
        return kind == EnemyKind.Elephant ? "SFX_Death_Big" : "SFX_Death_Small";
    }

    public void StartSinking()
    {
        isth = true;
        Destroy(gameObject, 0.5f);
    }
}