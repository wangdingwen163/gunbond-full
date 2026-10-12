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
        public string name = "第 1 关";
        public int fast = 5;        // 小骷髅（EnemyKind.Bunny）
        public int tank = 0;        // 中骷髅（EnemyKind.Bear）
        public int big = 0;         // 大骷髅（EnemyKind.Elephant）
        public float window = 8f;   // 这一波摊在多长时间里放出来
        public bool upgradeAfter = true;
    }

    public static LevelDirector instance;

    [Header("总开关（关掉 = 退回原来的无限刷怪）")]
    public bool useDirector = true;

    [Header("节奏（秒）")]
    public float prepareTime = 3f;
    public float betweenSpawn = 0.55f;
    public float waveClearDelay = 1.2f;
    public float waveTimeout = 55f;     // 【P3-7】原来 150s -> 0 输出时空转 2.5 分钟；收窄到 55s
    public float bossTimeout = 120f;    // 【P3-7】首领阶段上限（原来写死 240s）

    [Header("弹药节奏（P3-7 / ISS-23）")]
    public int waveSupply = 20;         // 每波开始补的「料」（材料 = 子弹）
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

    public static string TierName(int t) { return t == 0 ? "保守" : (t == 1 ? "中" : "激进"); }

    /// <summary>【P3-10】把难度档写进实处：敌人移速乘区 + 波间准备时间。可在局中热切换（DebugPanel F5 / harness）。</summary>
    public void ApplyDifficultyTier(int tier)
    {
        difficultyTier = Mathf.Clamp(tier, 0, 2);
        EnemyMovement.difficultySpeedMul = TierEnemySpeed[difficultyTier];
        prepareTime = TierPrepareTime[difficultyTier];
        Trace("难度档 = " + TierName(difficultyTier)
            + "（敌人移速 x" + TierEnemySpeed[difficultyTier].ToString("F2")
            + " -> Fast " + (4.4f * TierEnemySpeed[difficultyTier]).ToString("F1")
            + " / 玩家 6.0 ｜ 波间准备 " + prepareTime.ToString("F1") + "s）");
    }

    [Header("波次")]
    public WaveDef[] waves = new WaveDef[]
    {
        new WaveDef { name = "第 1 关", fast = 5, tank = 0, big = 0, window = 8f,  upgradeAfter = true },
        new WaveDef { name = "第 2 关", fast = 5, tank = 2, big = 0, window = 10f, upgradeAfter = true },
        new WaveDef { name = "第 3 关", fast = 6, tank = 3, big = 0, window = 12f, upgradeAfter = false }
    };

    [Header("小 Boss")]
    public string bossName = "骷髅巨像";
    public float bossHpMul = 4f;
    public float bossScale = 1.45f;
    public int bossEscortFast = 3;
    public int bossEscortTank = 1;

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
    }

    Phase phase = Phase.Idle;
    int waveIndex;
    int waveTotal;
    float phaseEnd;
    float deadline;
    float lastSpawnAt;
    float runStartAt;
    int killsAtStart;
    int offersAtStart;
    int fusionAtStart;
    float peakMat;
    bool resultShown;
    EnemyHealth bossRef;

    readonly Queue<SpawnReq> queue = new Queue<SpawnReq>();
    readonly List<EnemySpawner> spawners = new List<EnemySpawner>();

    Font uiFont;
    Sprite white;
    GameObject hudRoot;
    Text waveText;
    Text remainText;
    GameObject bossBar;
    Text bossLabel;
    RectTransform bossFill;

    /// <summary>导演的全过程记录（无头试玩时由 harness 取出来看）。</summary>
    [System.NonSerialized] public List<string> trace = new List<string>();

    public bool IsRunning { get { return phase != Phase.Idle && phase != Phase.Result; } }
    public Phase CurrentPhase { get { return phase; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { instance = null; }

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
        HarvestSpawners();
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
                if (IntermissionUI.IsOpen) break;   // 【P3-11 · 小改】休整面板开着时不推进
                if (BuffRuntime.pendingOffers <= 0 && !BuffRuntime.uiOpen) AfterUpgrade();
                break;
            case Phase.Boss:
                TickBoss();
                break;
        }

        RefreshHud();
    }

    bool CanStartRun()
    {
        if (GameManager.State != GameState.Playing) return false;
        if (CoverUI.IsShowing || GunSelectUI.IsShowing) return false;
        if (PauseMenu.isOpen || BuffRuntime.uiOpen) return false;
        if (ResultScreenUI.isOpen) return false;
        return FindObjectOfType<PlayerHealth>() != null;
    }

    void StartRun()
    {
        runStartAt = Time.time;
        peakMat = (float)MaterialWallet.mat;
        killsAtStart = ScoreBoard.scroes / 10;
        offersAtStart = BuffRuntime.offersGiven;
        fusionAtStart = FusionCodex.Count;
        waveIndex = 0;
        Trace("=== 开局：共 " + waves.Length + " 关 + 首领 ===");
        StartPrepare();
    }

    void StartPrepare()
    {
        phase = Phase.Prepare;
        phaseEnd = Time.time + prepareTime;
        Trace("准备 " + (waveIndex + 1) + "/" + waves.Length + "：" + waves[waveIndex].name
            + "（" + prepareTime.ToString("F1") + "s 后开始）");
    }

    void BeginWave()
    {
        WaveDef w = waves[waveIndex];
        queue.Clear();

        var list = new List<SpawnReq>();
        for (int i = 0; i < w.fast; i++) list.Add(Req(EnemyKind.Bunny, false));
        for (int i = 0; i < w.tank; i++) list.Add(Req(EnemyKind.Bear, false));
        for (int i = 0; i < w.big; i++) list.Add(Req(EnemyKind.Elephant, false));
        Shuffle(list);
        for (int i = 0; i < list.Count; i++) queue.Enqueue(list[i]);

        waveTotal = list.Count;
        phase = Phase.Fighting;
        deadline = Time.time + waveTimeout;
        lastSpawnAt = Time.time - 999f;
        Trace("开波 " + w.name + "：共 " + waveTotal + " 只，摊在 " + w.window.ToString("F1") + "s 里出场");
        GrantSupply(waveSupply, w.name + " 开场");
    }

    void TickWave()
    {
        WaveDef w = waves[waveIndex];
        float step = Mathf.Max(betweenSpawn, w.window / Mathf.Max(1, waveTotal))
                     / Mathf.Max(1f, spawnRateMul);   // 【P3-7 A】枯竭期加压刷怪

        if (queue.Count > 0 && Time.time - lastSpawnAt >= step)
        {
            SpawnOne(queue.Dequeue());
            lastSpawnAt = Time.time;
        }

        if (queue.Count == 0 && AliveCount() == 0 && Time.time - lastSpawnAt > waveClearDelay)
            EndWave(false);
        else if (!FamineGuard.isFamine && Time.time > deadline)   // 【P3-7 A】枯竭期间波不推进，保证窗口完整
            EndWave(true);
    }

    void EndWave(bool timeout)
    {
        WaveDef w = waves[waveIndex];
        Trace((timeout ? "【超时】" : "清波 ") + w.name + "（场上还剩 " + AliveCount() + " 只）");

        // 【P3-10】② 超时**不再白送**强化：只有真正清波才给。
        if (w.upgradeAfter && !timeout)
        {
            phase = Phase.Upgrade;
            IntermissionUI.EnsureExists();                      // 【P3-11 · 小改】关间休整
            if (IntermissionUI.instance != null) IntermissionUI.instance.Open(waveIndex, waves.Length);
            else BuffRuntime.GrantOffer();                      // 兜底：面板没建起来就按老规矩白送
            Trace("-> 关间休整（第 " + (waveIndex + 1) + " 关）");
        }
        else
        {
            if (timeout && w.upgradeAfter) Trace("-> 【超时】不送强化（P3-10）");
            NextWaveOrBoss();
        }
    }

    void AfterUpgrade()
    {
        Trace("强化结束");
        NextWaveOrBoss();
    }

    void NextWaveOrBoss()
    {
        waveIndex++;
        if (waveIndex < waves.Length) StartPrepare();
        else StartBoss();
    }

    void StartBoss()
    {
        phase = Phase.Boss;
        queue.Clear();
        var list = new List<SpawnReq>();
        for (int i = 0; i < bossEscortFast; i++) list.Add(Req(EnemyKind.Bunny, false));
        for (int i = 0; i < bossEscortTank; i++) list.Add(Req(EnemyKind.Bear, false));
        Shuffle(list);
        for (int i = 0; i < list.Count; i++) queue.Enqueue(list[i]);

        SpawnOne(Req(EnemyKind.Elephant, true));
        lastSpawnAt = Time.time;
        deadline = Time.time + bossTimeout;
        GrantSupply(waveSupply, "首领战");
        Trace("首领登场：" + bossName + "（hp x" + bossHpMul.ToString("F1")
            + " / 体型 x" + bossScale.ToString("F2") + "，护卫 " + list.Count + " 只）");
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
            ShowResultWithSubtitle(false, "首领未被击败");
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
        if (r.point == null) r.point = transform;
        return r;
    }

    // ==================== 【P3-11 · 小改】关间休整 ====================
    [Header("关间休整（P3-11）")]
    public int intermissionSupply = 20;
    public int intermissionHeal = 25;

    /// <summary>关间休整面板的选择入口：0=强化 1=补给 2=修补。</summary>
    public void ChooseIntermission(int which)
    {
        if (phase != Phase.Upgrade)
            return;

        switch (which)
        {
            case 0:
                Trace("关间休整 -> 强化（三选一；敌人也会跟着变强）");
                BuffRuntime.GrantOffer();
                return;                 // 交给 BuffChoiceUI；它关掉后本组件 Update 会 AfterUpgrade()
            case 1:
                GrantSupply(intermissionSupply, "关间休整");
                break;
            default:
                PlayerHealth ph = Object.FindObjectOfType<PlayerHealth>();
                if (ph != null) ph.Heal(intermissionHeal);
                Trace("关间休整 -> 修补 +" + intermissionHeal + " 血（现有 "
                    + (ph != null ? ph.starthealth : -1) + " / " + (ph != null ? ph.maxHealth : -1) + "）");
                break;
        }
        AfterUpgrade();
    }

    /// <summary>【P3-7】给玩家补「料」（= 子弹）。返回实际补到的量。</summary>
    void GrantSupply(int amount, string why)
    {
        if (amount <= 0) return;
        MaterialWallet.mat += amount;
        Trace("补给 +" + amount + " 料（" + why + "）-> 现有 " + (long)MaterialWallet.mat);
    }

    void SpawnOne(SpawnReq r)
    {
        if (r == null || r.prefab == null) return;

        GameObject pick = r.prefab;
        if (r.variants != null && r.variants.Length > 0)
        {
            int idx = Random.Range(0, r.variants.Length + 1);
            if (idx > 0) pick = r.variants[idx - 1];
        }

        Vector3 pos = r.point != null ? r.point.position : transform.position;
        Quaternion rot = r.point != null ? r.point.rotation : Quaternion.identity;
        GameObject go = Instantiate(pick, pos, rot);
        if (go == null) return;

        if (r.boss)
        {
            EnemyHealth eh = go.GetComponent<EnemyHealth>();
            if (eh != null)
            {
                // isClone = true：EnemyHealth.Start() 就不再跑 ApplyKindStats，
                // 我们设的血量 / 体型不会被覆盖，也顺带不会分裂
                eh.isClone = true;
                eh.ScaleCurrentHp(bossHpMul);
                eh.ScaleSize(bossScale);
                bossRef = eh;
            }
        }

        if (r.entrance != EntranceStyle.None)
        {
            EnemyEntrance en = go.GetComponent<EnemyEntrance>();
            if (en == null) en = go.AddComponent<EnemyEntrance>();
            en.Begin(r.entrance);
        }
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

    /// <summary>【P3-7 A】外部强制判负（枯竭窗口耗尽等）。先收拾可能挡着的面板。</summary>
    public void ForceDefeat(string subtitle)
    {
        if (resultShown) return;
        if (IntermissionUI.instance != null) IntermissionUI.instance.Close();   // 【P3-11】
        if (BuffChoiceUI.instance != null) BuffChoiceUI.instance.HideImmediate();
        GunSelectUI gsu = Object.FindObjectOfType<GunSelectUI>();
        if (gsu != null && GunSelectUI.IsShowing) { try { gsu.Hide(); } catch { } }
        if (PauseMenu.instance != null && PauseMenu.isOpen) PauseMenu.instance.Resume();
        Time.timeScale = 1f;
        ShowResultWithSubtitle(false, subtitle);
    }

    void ShowResultWithSubtitle(bool win, string subtitleOverride)
    {
        if (resultShown) return;
        resultShown = true;

        string sub = !string.IsNullOrEmpty(subtitleOverride) ? subtitleOverride
                   : (win ? "全部波次清除"
                   : (phase == Phase.Boss ? "倒在首领战"
                   : ("倒在第 " + Mathf.Min(waveIndex + 1, waves.Length) + " 关")));
        phase = Phase.Result;

        if (IntermissionUI.instance != null) IntermissionUI.instance.Close();   // 【P3-11】
        if (BuffChoiceUI.instance != null) BuffChoiceUI.instance.HideImmediate();

        var st = new ResultScreenUI.RunStats();
        st.win = win;
        st.subtitle = sub;
        st.kills = Mathf.Max(0, ScoreBoard.scroes / 10 - killsAtStart);
        st.seconds = Mathf.Max(0f, Time.time - runStartAt);
        st.upgrades = Mathf.Max(0, BuffRuntime.offersGiven - offersAtStart);
        st.newFusions = Mathf.Max(0, FusionCodex.Count - fusionAtStart);
        st.codexFound = FusionCodex.Count;
        st.codexTotal = FusionCodex.Total(Resources.Load<WeaponDatabase>("Data/WeaponDatabase"));
        st.peakMaterial = Mathf.RoundToInt(peakMat);

        GameManager.ReportScore(st.kills * 10);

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

        if (hudRoot.activeSelf != show) hudRoot.SetActive(show);
        if (!show) return;

        if (phase == Phase.Prepare)
        {
            waveText.text = waves[waveIndex].name + " 来袭";
            remainText.text = "准备 " + Mathf.Max(0, Mathf.CeilToInt(phaseEnd - Time.time)) + " 秒";
        }
        else if (phase == Phase.Boss)
        {
            int hp = bossRef != null ? Mathf.Max(0, bossRef.starth) : 0;
            int mx = bossRef != null ? Mathf.Max(1, bossRef.maxHp) : 1;
            waveText.text = "首领战";
            remainText.text = "剩余敌人 " + Remaining() + "     （还有 " + Mathf.CeilToInt(Mathf.Max(0f, deadline - Time.time)) + "s 结算）";
            bossBar.SetActive(true);
            bossLabel.text = bossName + "    " + hp + " / " + mx;
            bossFill.anchorMax = new Vector2(Mathf.Clamp01((float)hp / mx), 1f);
        }
        else
        {
            waveText.text = waves[waveIndex].name + " / " + waves.Length;
            remainText.text = "剩余敌人 " + Remaining();
        }

        // 【P3-7】材料 = 子弹：见底时在 HUD 上直说（具体自救提示由 FamineGuard 的横幅负责）
        if ((float)MaterialWallet.mat <= (float)MaterialWallet.LowMatWarning)
            remainText.text += "      【材料耗尽 · 打怪会回料】";

        if (phase != Phase.Boss && bossBar.activeSelf) bossBar.SetActive(false);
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

        waveText = MakeLabel(hudRoot.transform, "Wave", "", 34, FontStyle.Bold,
            new Color(1f, 0.93f, 0.82f), TextAnchor.UpperCenter);
        SetRect(waveText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -24f), new Vector2(1200f, 46f));

        remainText = MakeLabel(hudRoot.transform, "Remain", "", 22, FontStyle.Normal,
            new Color(0.9f, 0.88f, 0.84f), TextAnchor.UpperCenter);
        SetRect(remainText.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -66f), new Vector2(1400f, 30f));

        // ---- 首领血条 ----
        bossBar = new GameObject("BossBar", typeof(RectTransform));
        bossBar.layer = 5;
        bossBar.transform.SetParent(hudRoot.transform, false);
        var brt = bossBar.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.5f, 1f);
        brt.anchorMax = new Vector2(0.5f, 1f);
        brt.pivot = new Vector2(0.5f, 1f);
        brt.anchoredPosition = new Vector2(0f, -104f);
        brt.sizeDelta = new Vector2(880f, 52f);

        bossLabel = MakeLabel(bossBar.transform, "BossName", "", 22, FontStyle.Bold,
            new Color(1f, 0.55f, 0.45f), TextAnchor.UpperCenter);
        SetRect(bossLabel.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -12f), new Vector2(880f, 28f));

        var barBg = new GameObject("BarBg", typeof(RectTransform));
        barBg.layer = 5;
        barBg.transform.SetParent(bossBar.transform, false);
        var bgrt = barBg.GetComponent<RectTransform>();
        bgrt.anchorMin = new Vector2(0.5f, 1f);
        bgrt.anchorMax = new Vector2(0.5f, 1f);
        bgrt.pivot = new Vector2(0.5f, 1f);
        bgrt.anchoredPosition = new Vector2(0f, -40f);
        bgrt.sizeDelta = new Vector2(880f, 20f);
        Image bgImg = barBg.AddComponent<Image>();
        bgImg.sprite = white;
        bgImg.color = new Color(0.07f, 0.07f, 0.08f, 0.88f);
        bgImg.raycastTarget = false;

        var fillGo = new GameObject("Fill", typeof(RectTransform));
        fillGo.layer = 5;
        fillGo.transform.SetParent(barBg.transform, false);
        bossFill = fillGo.GetComponent<RectTransform>();
        bossFill.anchorMin = new Vector2(0f, 0f);
        bossFill.anchorMax = new Vector2(1f, 1f);
        bossFill.pivot = new Vector2(0f, 0.5f);
        bossFill.offsetMin = new Vector2(2f, 2f);
        bossFill.offsetMax = new Vector2(-2f, -2f);
        Image fillImg = fillGo.AddComponent<Image>();
        fillImg.sprite = white;
        fillImg.color = new Color(0.85f, 0.18f, 0.12f, 0.95f);
        fillImg.raycastTarget = false;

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
        Text t = go.AddComponent<Text>();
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
