// P2.5 自动试玩 harness（最小版）· 无头 Play · 只读不存盘
// 用法（PowerShell；不传 -nographics / 不传 -quit）：
//   Unity.exe -batchmode -projectPath <proj> -logFile <log> -executeMethod P2_5_PlayHarness.Run
// 参数走环境变量（进 Play 会 domain reload，所以全部落 SessionState）：
//   GB_H_DUR 游戏秒数(45) · GB_H_BOT 1/0(1) · GB_H_SEED(12345) · GB_H_SHOT 开枪间隔(0.22)
//   GB_H_WP 巡游换点间隔(3.5) · GB_H_SPD 机器人速度(4.5) · GB_H_MAXF 帧上限(200000) · GB_H_TAG 后缀(run)
using System.Collections.Generic; using System.IO; using System.Reflection; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

[InitializeOnLoad]
public static class P2_5_PlayHarness
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\harness";

    const string K_ARM="h_armed", K_FR="h_fr", K_T0="h_t0", K_ESC0="h_esc0";
    const string K_MAXALIVE="h_ma", K_MIN="h_min", K_OFFNAV="h_off", K_STUCK="h_stk", K_MAXC="h_mc";
    const string K_MINHP="h_mhp", K_SPAWNS="h_sp", K_KILLS="h_k", K_SHT="h_sht", K_WPS="h_wps";
    const string K_NAH="h_nah", K_DEATHS="h_dth", K_LASTHP="h_lhp", K_WPX="h_wx", K_WPZ="h_wz";
    const string K_TWP="h_twp", K_TSH="h_tsh", K_DUR="h_dur", K_BOT="h_bot", K_SHOT="h_shot";
    const string K_WPI="h_wpi", K_MAXF="h_mf", K_SEED="h_sd", K_TAG="h_tag", K_NOTES="h_notes";
    const string K_HOLD="h_hold", K_WPSPD="h_wspd";
    // 【P3-14c】GB_H_TOP=1 顶部 HUD 重叠探针 · GB_H_SHELL=1 榴弹伪炮弹端到端
    const string K_TOP="h_top", K_SHELL="h_shell";
    // 【v0.2e 诊断】GB_H_AIM=1 转身漂移 A/B 探针（默认 COM vs 居中 COM，各转 90° 量位移）
    const string K_AIM="h_aim";
    const string K_AIM2="h_aim2";   // 【v0.2f】准星/相机射线/枪口射线/转身误差 四合一探针
    const string K_WALL="h_wall";   // 【v0.2f】贴墙：枪口射线 vs 相机射线 的落点差（像素）
    const string K_PERF="h_perf";   // 【R3】GB_H_PERF=1 帧时间 / GC / 内存采样

    // 【R3 2026-10-23】性能采样（只在一次 Play 会话内累计，domain reload 会清空）
    static readonly List<float> perfDt = new List<float>();
    static long perfGc0, perfPeak;
    static int perfFrame = -1;   // 去重：EditorApplication.update 可能一帧跑多次
    const string K_FIRE="h_fire", K_TGF="h_tgf";
    const string K_PLAY="h_play";   // GB_H_PLAY=1 -> 强行进入 Playing（验 BGM 切战斗曲）
    const string K_SPL="h_spl", K_SPLS="h_spls", K_SPLID="h_splid", K_SPLHP0="h_splhp0", K_SPLMAX="h_splmx", K_SPLHP="h_splhp";   // GB_H_SPLIT=1 分裂命中验证
    const string K_RF="h_rf";
    const string K_PAUSE="h_pz1";   // GB_H_PAUSE=1 打开暂停菜单并 dump 各 RectTransform（验按钮出界）   // 真实开火(WeaponRuntime.Shoot)次数
    const string K_CODEX="h_cx";    // 【P3-8】GB_H_CODEX=1 在暂停里开图鉴，验暂停面板被收起/恢复
    const string K_DRAIN="h_dr";    // 【P3-7】GB_H_DRAIN=1 把料强行压到 0，实测「弹药救援」兜底
    const string K_FAMINE="h_fm";   // 【P3-7 治根】GB_H_FAMINE=1/2/3/4 枯竭验收（1=只判负 2=保底射击 3=以血换弹 4=免扣融合）
    const string K_FMW="h_fmw";     // 保底射击次数

    static readonly Dictionary<int, float> stuckAcc = new Dictionary<int, float>();
    static readonly Dictionary<int, float> firstSeen = new Dictionary<int, float>();
    static readonly HashSet<int> seen = new HashSet<int>();
    static readonly HashSet<int> deadSeen = new HashSet<int>();
    static readonly List<string> emsg = new List<string>();
    static int errCount;
    static EnemyHealth splEnemy;
    static EnemyHealth ecoTarget;   // 【弱射经济】聚焦目标（真人会打到死才换）   // 持引用（敌人死亡会从 EnemyHealth.All 摘掉，靠 All 会读成没掉血）

    // ===== 【P3-6f A/B】枪械对比：GB_H_AB=1 + GB_H_GUNID=<id> =====
    //   机器人真开火（走 WeaponRuntime.Shoot，射速/弹药由武器自己管）+ 自动瞄准最近敌人
    //   跑到死 / 通关 / dur 为止；结果写一行 [AB] ...
    const string K_AB = "h_ab", K_GUNID = "h_gunid", K_ABC = "h_abc", K_ABF = "h_abf";
    static string abResult = "";

    static P2_5_PlayHarness() { Application.logMessageReceived += OnLog; EditorApplication.update += Tick; }
    static void OnLog(string msg, string stack, LogType type)
    {
        if (msg != null && msg.StartsWith("[RUN] result")) abResult = msg;
        if (type != LogType.Exception && type != LogType.Error) return;
        errCount++;
        if (emsg.Count < 12)
        {
            string m = (type + ": " + (msg == null ? "" : msg)).Replace("\n", " ").Replace("\r", " ");
            if (m.Length > 190) m = m.Substring(0, 190);
            emsg.Add(m);
        }
    }

    static int LevelChunk(LevelDirector ld, int level)
    {
        int n = 0;
        if (ld != null && ld.waves != null)
            for (int i = 0; i < ld.waves.Length; i++)
                if (ld.waves[i].level == level) n += ld.waves[i].fast + ld.waves[i].tank + ld.waves[i].big;
        return n;
    }

    [MenuItem("Tools/GUNBOND/试玩-harness(无头Play)", false, 70)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        errCount = 0; emsg.Clear();
        EnemyHealth.TotalFrontBlocks = 0; EnemyHealth.TotalFrontAbsorbed = 0;
        EnemyBehemothAI.Charges = 0; EnemyBehemothAI.Slams = 0; EnemyBehemothAI.SlamHits = 0;
        EnemyBehemothAI.SlamKnockbacks = 0; EnemyBehemothAI.ChargeKnockbacks = 0;
        EnemyElite.Spawned = 0; EnemyCaptain.Spawned = 0; EnemyCaptain.Phased = 0;
        BossPhase.Spawned = 0; BossPhase.Reached2 = 0; BossPhase.Reached3 = 0;
        BossPhase.Executions = 0; BossPhase.ExecuteKills = 0;

        var notes = new List<string>();
        var pl = GameObject.FindGameObjectWithTag("Player");
        notes.Add("Player 找到=" + (pl != null));
        if (pl != null)
        {
            var gm = pl.GetComponentInChildren<GunManager>(true);
            notes.Add("GunManager=" + (gm != null));
            if (gm != null)
                for (int i = 0; i < 8; i++)
                {
                    string id = "";
                    try { id = gm.StarterId(i); } catch { }
                    if (string.IsNullOrEmpty(id)) break;
                    notes.Add("  Starter[" + i + "]=" + id);
                }
            var ph = pl.GetComponent<PlayerHealth>();
            notes.Add("PlayerHealth HP=" + (ph != null ? ph.starthealth + "/" + ph.maxHealth : "n/a"));
        }
        var sps = Object.FindObjectsOfType<EnemySpawner>(true);
        notes.Add("EnemySpawner 数=" + sps.Length);
        foreach (var s in sps) if (s != null)
            notes.Add("  " + s.name + " interval=" + s.spawnInterval.ToString("F2") + " entrance=" + s.entrance);

        SessionState.SetFloat(K_DUR, EnvF("GB_H_DUR", 45f));
        SessionState.SetInt(K_BOT, EnvI("GB_H_BOT", 1));
        SessionState.SetInt(K_MAXF, EnvI("GB_H_MAXF", 200000));
        SessionState.SetFloat(K_SHOT, EnvF("GB_H_SHOT", 0.22f));
        SessionState.SetFloat(K_WPI, EnvF("GB_H_WP", 3.5f));
        SessionState.SetFloat(K_WPSPD, EnvF("GB_H_SPD", 4.5f));
        SessionState.SetInt(K_SEED, EnvI("GB_H_SEED", 12345));
        SessionState.SetString(K_TAG, Env("GB_H_TAG", "run"));
        SessionState.SetInt(K_FIRE, EnvI("GB_H_FIRE", 0));
        SessionState.SetInt(K_AB, EnvI("GB_H_AB", 0));
        SessionState.SetString(K_GUNID, Env("GB_H_GUNID", ""));
        SessionState.SetInt(K_ABC, 0);
        SessionState.SetInt("h_hr", EnvI("GB_H_HR", 0));
        SessionState.SetInt("h_hr2", EnvI("GB_H_HR2", 0));
        SessionState.SetFloat("h_hrv", EnvF("GB_H_HRV", 4.5f));
        SessionState.SetFloat("h_hrt0", 0f);
        SessionState.SetInt("h_hrp", 0);
        SessionState.SetInt("h_hrdi", 0);
        SessionState.SetString("h_hrs", "");
        hrE = null;
        SessionState.SetFloat(K_ABF, -999f);
        abResult = "";   // 【P2.5-69c】GB_H_FIRE=1 -> 真的走 WeaponRuntime.Shoot（验弹道/枪口/火花）
        SessionState.SetFloat(K_TGF, -999f);
        SessionState.SetInt(K_PLAY, EnvI("GB_H_PLAY", 0));
        SessionState.SetInt(K_AIM2, EnvI("GB_H_AIM2", 0));
        SessionState.SetInt(K_WALL, EnvI("GB_H_WALL", 0));
        SessionState.SetInt(K_PERF, EnvI("GB_H_PERF", 0));
        aim2Samples = 0; maxRetErr = maxCamErr = maxMuzzleErr = maxYawErr = maxGunErr = 0f;
        aim2MinYaw = 9999f; aim2MaxYaw = -9999f;
        SessionState.SetInt("h_ohm", EnvI("GB_H_OVERHEAL", 0));   // 【P3-13】超血验证
        SessionState.SetInt("h_ohc", 0);
        SessionState.SetString("h_ohdump", "");
        SessionState.SetFloat("h_oh_t0", 0f);
        SessionState.SetFloat("h_oh_next", 99f);
        SessionState.SetInt("h_oh_n", 0);
        SessionState.SetInt("h_elem", EnvI("GB_H_ELEPHANT", 0));   // 【P3-14】象：免疫控制 + 骨甲
        SessionState.SetInt("h_elemc", 0);
        SessionState.SetString("h_elemdump", "");
        SessionState.SetInt("h_ecard", EnvI("GB_H_ELEPHANTCARD", 0));   // 【P3-14】象卡代价兑现
        SessionState.SetInt("h_ecardc", 0);
        SessionState.SetString("h_ecarddump", "");
        SessionState.SetFloat("h_bossmx", 0f);                     // 【P3-14】首领 nav.speed 峰值
        SessionState.SetInt(K_SPL, EnvI("GB_H_SPLIT", 0));
        SessionState.SetInt(K_SPLS, 0);
        SessionState.SetInt(K_SPLID, 0);
        SessionState.SetInt(K_SPLHP0, -1);
        SessionState.SetInt(K_SPLMAX, -1);
        SessionState.SetInt(K_SPLHP, -1);
        SessionState.SetInt(K_RF, 0);
        SessionState.SetInt(K_PAUSE, EnvI("GB_H_PAUSE", 0));
        SessionState.SetInt(K_CODEX, EnvI("GB_H_CODEX", 0));
        SessionState.SetInt(K_DRAIN, EnvI("GB_H_DRAIN", 0));
        SessionState.SetInt("h_tdps", EnvI("GB_H_TDPS", 1));   // GB_H_TDPS=0 关掉机器人直接扣血（隔离“真开火”验证）
        SessionState.SetInt(K_FAMINE, EnvI("GB_H_FAMINE", 0));
    SessionState.SetInt("h_god", EnvI("GB_H_GOD", 0));
    SessionState.SetInt("h_cx4", EnvI("GB_H_CODEX4", 0));   // GB_H_CODEX4=1 图鉴 4 tab 自动验证   // GB_H_GOD=1 枯竭期玩家不死（隔离“打不打得死”与“活不活得下”）
        SessionState.SetInt("h_tier", EnvI("GB_H_TIER", -1));          // 【P3-10】-1 = 不动
        SessionState.SetInt("h_fto", EnvI("GB_H_FASTTIMEOUT", 0));     // 【P3-10】1 = waveTimeout 压到 6s（验超时不送强化）
        SessionState.SetInt("h_tierm", (EnvI("GB_H_TIER", -1) >= 0 || EnvI("GB_H_FASTTIMEOUT", 0) == 1) ? 1 : 0);
        SessionState.SetInt("h_tierc", 0);
        SessionState.SetInt(K_FMW, 0);
        SessionState.SetInt("h_fmc", 0);
        SessionState.SetInt("h_fmopen", 0);
        SessionState.SetInt("h_pz", 0);
        SessionState.SetInt("h_uim", EnvI("GB_H_UI", 0));
        SessionState.SetInt("h_uic", 0);
        SessionState.SetString("h_coverdump", "");
        SessionState.SetInt("h_dmgm", EnvI("GB_H_DMG", 0));
        SessionState.SetInt("h_bufm", EnvI("GB_H_BUFF", 0));
        SessionState.SetInt("h_dmgc", 0);
        SessionState.SetInt("h_aum", EnvI("GB_H_AUDIO", 0));
        SessionState.SetInt("h_curm", EnvI("GB_H_CUR", 0));
        SessionState.SetInt("h_curc", 0);
        SessionState.SetInt("h_pzw", 0);
        SessionState.SetInt("h_lvm", EnvI("GB_H_LEVEL", 0));   // 【P2.5-82】关卡导演冒烟
        SessionState.SetInt("h_lvc", 0);
        SessionState.SetInt("h_autom", EnvI("GB_H_AUTO", 0));   // 自动选强化卡
        SessionState.SetInt("h_godm", EnvI("GB_H_GOD", 0));     // 玩家无敌（验通关）
        SessionState.SetInt("h_b4probe", EnvI("GB_H_B4PROBE", 0));   // 【P4-2·B4】正面盾前后对打
        SessionState.SetInt("h_b5probe", EnvI("GB_H_B5PROBE", 0));   // 【P4-2·B5】巨像单挑探针
        SessionState.SetInt("h_b6probe", EnvI("GB_H_B6PROBE", 0));   // 【P4-2·B6】守卫长阶段探针
        SessionState.SetInt("h_bossprobe", EnvI("GB_H_BOSSPROBE", 0));   // 【P4-3】Boss 三阶段探针
        SessionState.SetInt("h_b4done", 0);
        SessionState.SetInt("h_killm", EnvI("GB_H_KILL", 0));   // 到点把玩家打死（验阵亡分支）
        SessionState.SetInt("h_killc", 0);
        SessionState.SetInt("h_auc", 0);
        SessionState.SetString("h_auddump", "");
        SessionState.SetInt("h_bufc", 0);
        SessionState.SetString("h_pzdump", "");
        splEnemy = null;
        SessionState.SetInt("h_pg", 0);
        SessionState.SetString(K_NOTES, string.Join("\n", notes.ToArray()));

        SessionState.SetInt(K_ARM, 1); SessionState.SetInt(K_FR, 0);
        SessionState.SetFloat(K_T0, (float)EditorApplication.timeSinceStartup);
        SessionState.SetInt(K_ESC0, EscLines());
        SessionState.SetInt(K_MAXALIVE, 0); SessionState.SetFloat(K_MIN, 999f);
        SessionState.SetInt(K_OFFNAV, 0); SessionState.SetInt(K_STUCK, 0); SessionState.SetFloat(K_MAXC, 0f);
        SessionState.SetInt(K_MINHP, 999999); SessionState.SetInt(K_SPAWNS, 0); SessionState.SetInt(K_KILLS, 0);
        SessionState.SetInt(K_SHT, 0); SessionState.SetInt(K_WPS, 0); SessionState.SetInt(K_NAH, 0);
        SessionState.SetInt(K_DEATHS, 0); SessionState.SetInt(K_LASTHP, -1);
        SessionState.SetFloat(K_TWP, -999f); SessionState.SetFloat(K_TSH, -999f);
        SessionState.SetInt(K_HOLD, 0); SessionState.SetFloat(K_WPX, 0f); SessionState.SetFloat(K_WPZ, 0f);
        Progress("armed dur=" + SessionState.GetFloat(K_DUR, 45f) + " bot=" + SessionState.GetInt(K_BOT, 1) + " seed=" + SessionState.GetInt(K_SEED, 0));
        EditorApplication.isPlaying = true;
    }

    // ===== 【R11 2026-10-23】验收两件：
    //   ① 白圈透屏：面板挡住时地面落点圈必须关掉（以前 return 在关圈之前 → 冻结亮着）
    //   ② 时停抖动：timeScale=0 时相机必须完全静止（EntranceShake 曾按 unscaledTime 采样噪点）
    static Vector3 r11P0 = Vector3.zero;
    static float r11Max = 0f;
    static int r11N = 0;

    static void R11Tick()
    {
        int st = SessionState.GetInt("h_r11", 0);
        float now = Time.realtimeSinceStartup;
        float el = now - SessionState.GetFloat("h_r11_t", now);

        // 探针期间把准星钉在画面下方 —— 射线一定打到地面，落点圈才有的可测
        if (st <= 3) AimSolver.ScreenOverride = new Vector2(Screen.width * 0.5f, Screen.height * 0.10f);

        if (st == 0)
        {
            if (Time.time < 2.5f) return;
            var covi = CoverUI.instance;
            if (covi != null) { try { covi.EnterTutorial(); } catch { } }
            ScreenCapture.CaptureScreenshot(OutDir + "/r11_tutorial.png");
            // 收掉封面/选枪，把状态推到真 Playing（否则 IsActuallyPlaying 恒 false，测不到准星）
            var cov = GameObject.Find("GunbondCover");
            if (cov != null) cov.SetActive(false);
            CoverUI.isOpen = false;
            var gsu = Object.FindObjectOfType<GunSelectUI>();
            if (gsu != null) { try { gsu.Hide(); } catch { } }
            var um = UpgradeManager.instance;
            if (um != null) { try { um.selectedGun = 0; } catch { } }
            SessionState.SetInt("h_r11", 1);
            SessionState.SetFloat("h_r11_t", now);
            return;
        }

        if (st == 1 && el > 0.35f)
        {
            bool a = CrosshairUI.RingVisible;
            Progress("[R11] 在玩 十字=" + CrosshairUI.IsVisible + " 落点圈=" + a + " (期望 True)");
            SessionState.SetBool("h_r11_ringA", a);
            ScreenCapture.CaptureScreenshot(OutDir + "/r11_play.png");
            ResultScreenUI.isOpen = true;          // 模拟「关卡完成」面板
            SessionState.SetInt("h_r11", 2);
            SessionState.SetFloat("h_r11_t", now);
            return;
        }

        if (st == 2 && el > 0.25f)
        {
            bool b = CrosshairUI.RingVisible;
            Progress("[R11] 关卡完成面板上 十字=" + CrosshairUI.IsVisible + " 落点圈=" + b + " (期望 False)");
            SessionState.SetBool("h_r11_ringB", b);
            ResultScreenUI.isOpen = false;
            SessionState.SetInt("h_r11", 3);
            SessionState.SetFloat("h_r11_t", now);
            return;
        }

        if (st == 3 && el > 0.25f)
        {
            bool c = CrosshairUI.RingVisible;
            Progress("[R11] 面板关掉后 落点圈=" + c + " (期望 True)");
            SessionState.SetBool("h_r11_ringC", c);
            EntranceShake.Shake(1f, 2.0f, 0.09f, 0.45f);
            SessionState.SetInt("h_r11", 4);
            SessionState.SetFloat("h_r11_t", now);
            return;
        }

        if (st == 4 && el > 0.25f)
        {
            SessionState.SetInt("h_r11_hold", 1);     // 别让 Tick 把时间拨回去
            Time.timeScale = 0f;                      // 模拟「选增益面板打开」
            SessionState.SetInt("h_r11", 5);
            return;
        }

        if (st == 5)
        {
            // 头两帧是「撤掉上一帧震动偏移」的一次性归位，不算抖动，先让它落定
            r11N++;
            if (r11N < 3) return;
            r11P0 = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            r11Max = 0f; r11N = 0;
            SessionState.SetInt("h_r11", 6);
            return;
        }

        if (st == 6)
        {
            if (Camera.main != null)
            {
                float d = (Camera.main.transform.position - r11P0).magnitude;
                if (d > r11Max) r11Max = d;
            }
            r11N++;
            if (r11N < 25) return;
            SessionState.SetInt("h_r11_hold", 0);
            Time.timeScale = 1f;
            SessionState.SetInt("h_r11", 7);
            SessionState.SetFloat("h_r11_t", now);
            return;
        }

        if (st == 7)
        {
            var heroGun = Resources.Load<Mesh>("GUNBOND/GUNBOND_Hero_Gun");
            var variant  = Resources.Load<Mesh>("GUNBOND/GUNBOND_Gun_AR");
            var icon     = Resources.Load<Sprite>("GUNBOND/GunIcons/AR");

            bool ringA = SessionState.GetBool("h_r11_ringA", false);
            bool ringB = SessionState.GetBool("h_r11_ringB", true);
            bool ringC = SessionState.GetBool("h_r11_ringC", false);

            bool okRing = ringA && !ringB && ringC;
            bool okShake = r11Max < 0.002f;
            bool okRevert = heroGun != null && variant == null && icon == null;

            Progress("[R11] 结果：白圈 玩时=" + ringA + " 面板上=" + ringB + " 关面板=" + ringC
                     + " -> " + (okRing ? "PASS" : "FAIL"));
            Progress("[R11] 结果：时停 " + r11N + " 帧相机最大位移=" + r11Max.ToString("0.0000")
                     + " m -> " + (okShake ? "PASS" : "FAIL"));
            Progress("[R11] 结果：R5 回退 Hero_Gun=" + (heroGun != null)
                     + " Gun_AR=" + (variant != null) + " 图标=" + (icon != null)
                     + " -> " + (okRevert ? "PASS" : "FAIL"));

            SessionState.SetInt("h_r11", 8);
            SessionState.SetFloat("h_r11_t", now);
            return;
        }

        if (st == 8)
        {
            Finish(false);
        }
    }

    // ===== 【R14 2026-10-23】首发就绪延迟（「点半天空枪」的量化证据）
    //   旧：Configure 里 time = 0 → 换枪后必须干等满一个间隔才允许开第一枪（SR 1.0s / SG 0.6s）。
    //   新：time = 999 → 第一枪立即就绪；且加 0.25s 输入缓冲，点按落在冷却里也会补发。
    static float trigT0 = 0f;
    static float trigIv = 0f;

    static System.Reflection.FieldInfo FTime()
    {
        return typeof(WeaponRuntime).GetField("time", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
    }

    static WeaponRuntime TrigRuntime()
    {
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null)
        {
            var w = pl.GetComponentInChildren<WeaponRuntime>(true);
            if (w != null) return w;
        }
        var any = Object.FindObjectOfType<WeaponRuntime>(true);
        if (any != null) return any;
        var gm = GunManager.instance != null ? GunManager.instance : Object.FindObjectOfType<GunManager>();
        if (gm != null)
        {
            var f = typeof(GunManager).GetField("runtime", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (f != null) return f.GetValue(gm) as WeaponRuntime;
        }
        return null;
    }

    static void TrigTick()
    {
        try { TrigInner(); }
        catch (System.Exception e) { Progress("[TRIG] 异常 " + e.GetType().Name + " " + e.Message); Finish(false); }
    }

    static void TrigInner()
    {
        if (Time.time < 2.5f) return;

        var cov = GameObject.Find("GunbondCover");
        if (cov != null) cov.SetActive(false);
        CoverUI.isOpen = false;
        var um = UpgradeManager.instance;
        if (um != null) { try { um.selectedGun = 0; } catch { } }

        var rt = TrigRuntime();
        var fi = FTime();
        if (rt == null || rt.def == null || fi == null)
        {
            // 枪还没装上：先逼一次装备，再等几帧（同帧 def 一定还是 null）
            if (SessionState.GetInt("h_trig_eq", 0) == 0)
            {
                SessionState.SetInt("h_trig_eq", 1);
                var gm0 = GunManager.instance != null ? GunManager.instance : Object.FindObjectOfType<GunManager>();
                if (gm0 != null) { try { gm0.EquipId("SR"); } catch (System.Exception e) { Progress("[TRIG] EquipId 失败 " + e.Message); } }
                SessionState.SetFloat("h_trig_w", Time.time);
                return;
            }
            if (Time.time - SessionState.GetFloat("h_trig_w", Time.time) < 3f) return;
            Progress("[TRIG] 3s 内没装上枪 rt=" + (rt == null) + " def=" + (rt == null || rt.def == null));
            Finish(false);
            return;
        }

        trigIv = CombatUtil.FireInterval(rt.def.fireInterval, CombatUtil.IsFusion(rt.def));
        if (SessionState.GetInt("h_trig", 0) == 0)
        {
            SessionState.SetInt("h_trig", 1);
            Progress("[TRIG] 枪=" + rt.def.id + " 间隔=" + trigIv.ToString("0.00") + "s（下面用同一把枪做 A/B）");

            fi.SetValue(rt, 0f);              // 复刻「旧 Configure」
            trigT0 = Time.time;
            return;
        }

        if (SessionState.GetInt("h_trig", 0) == 1)
        {
            if ((float)fi.GetValue(rt) >= trigIv)
            {
                Progress("[TRIG] 旧行为(time=0) 首发等待 = " + (Time.time - trigT0).ToString("0.000") + "s  ← 空枪感来源");
                fi.SetValue(rt, 999f);        // 复刻「新 Configure」
                trigT0 = Time.time;
                SessionState.SetInt("h_trig", 2);
            }
            else if (Time.time - trigT0 > 3f)
            {
                Progress("[TRIG] 旧行为 3s 未就绪（异常）");
                SessionState.SetInt("h_trig", 2);
                trigT0 = Time.time;
            }
            return;
        }

        if (SessionState.GetInt("h_trig", 0) == 2)
        {
            Progress("[TRIG] 新行为(time=999) 首发等待 = " + (Time.time - trigT0).ToString("0.000") + "s  -> "
                     + ((Time.time - trigT0) < 0.05f ? "PASS" : "FAIL"));
            Finish(false);
        }
    }

    // ===== 【R17 2026-10-23】操作说明面板排版实测：把 TutorialCard 每个子块的坐标/尺寸打出来
    //   判定：块之间不重叠、不压按钮、不出卡片边界
    static void TutDump()
    {
        int st = SessionState.GetInt("h_td", 0);
        float now = Time.realtimeSinceStartup;

        if (st == 0)
        {
            if (Time.time < 2.0f) return;
            var c = CoverUI.instance;
            if (c != null) { try { c.EnterTutorial(); } catch (System.Exception e) { Progress("[TD] EnterTutorial 失败 " + e.Message); } }
            SessionState.SetInt("h_td", 1);
            SessionState.SetFloat("h_td_t", now);
            return;
        }
        if (st == 1 && now - SessionState.GetFloat("h_td_t", now) > 0.4f)
        {
            SessionState.SetInt("h_td", 2);
            var card = GameObject.Find("TutorialCard");
            if (card == null) { Progress("[TD] 找不到 TutorialCard"); Finish(false); return; }

            var cr = card.GetComponent<RectTransform>();
            Progress("[TD] 卡片 " + cr.rect.width.ToString("0") + "x" + cr.rect.height.ToString("0"));

            var lines = new System.Text.StringBuilder();
            var rs = card.GetComponentsInChildren<RectTransform>(false);
            for (int i = 0; i < rs.Length; i++)
            {
                var r = rs[i];
                if (r == cr) continue;
                Vector2 p = r.anchoredPosition;
                lines.AppendLine("[TD] " + r.name.PadRight(12)
                    + " pos=(" + p.x.ToString("0") + "," + p.y.ToString("0") + ")"
                    + " size=(" + r.rect.width.ToString("0") + "x" + r.rect.height.ToString("0") + ")"
                    + " 范围 x[" + (p.x - r.rect.width * 0.5f).ToString("0") + "," + (p.x + r.rect.width * 0.5f).ToString("0") + "]"
                    + " y[" + (p.y - r.rect.height * 0.5f).ToString("0") + "," + (p.y + r.rect.height * 0.5f).ToString("0") + "]");
            }
            Progress(lines.ToString());
            Finish(false);
        }
    }

    static void Tick()
    {
        if (SessionState.GetInt(K_ARM, 0) != 1) return;
        float t0 = SessionState.GetFloat(K_T0, 0f);
        if (EditorApplication.timeSinceStartup - t0 > 1800f) { Progress("TIMEOUT"); Finish(true); return; }
        if (!EditorApplication.isPlaying) return;
        if (Time.timeScale <= 0f && SessionState.GetInt("h_r11_hold", 0) == 0) Time.timeScale = 1f;     // 探针专用：开局 UI 会把时间冻住

        float dur = SessionState.GetFloat(K_DUR, 45f), shotIv = SessionState.GetFloat(K_SHOT, 0.22f);
        float wpIv = SessionState.GetFloat(K_WPI, 3.5f);
        int botOn = SessionState.GetInt(K_BOT, 1), maxFrames = SessionState.GetInt(K_MAXF, 200000);

        int frames = SessionState.GetInt(K_FR, 0) + 1; SessionState.SetInt(K_FR, frames);
        var pl = GameObject.FindGameObjectWithTag("Player");

        // 【R3】帧时间 / GC / 内存采样（只读，不影响游戏）
        if (SessionState.GetInt(K_PERF, 0) == 1 && Time.timeScale > 0f && Time.frameCount != perfFrame)
        {
            perfFrame = Time.frameCount;
            if (perfDt.Count == 0) perfGc0 = System.GC.GetTotalMemory(false);
            perfDt.Add(Time.unscaledDeltaTime);
            long gm = System.GC.GetTotalMemory(false);
            if (gm > perfPeak) perfPeak = gm;
        }

        try
        {
            if (SessionState.GetInt(K_AB, 0) == 1 && pl != null) AbTick(pl);
            if (SessionState.GetInt(K_AB, 0) == 1 && abResult != "")
            {
                Progress("[AB] 结束 " + abResult);
                Finish(false);
                return;
            }
            if (botOn == 1 && pl != null && SessionState.GetInt(K_AB, 0) == 0) Bot(pl, shotIv, wpIv);
            if (EnvI("GB_H_R11", 0) == 1) R11Tick();   // 【R11】白圈透屏 + 时停抖动 验收
            if (EnvI("GB_H_TRIG", 0) == 1) TrigTick();   // 【R14】首发就绪延迟
            if (EnvI("GB_H_TUTDUMP", 0) == 1) TutDump();   // 【R17】操作说明排版 dump
            if (SessionState.GetInt(K_FIRE, 0) == 1 && pl != null) FireReal(pl, shotIv);
            if (EnvI("GB_H_GATE", 0) != 0 && pl != null) GateTick(pl);   // 【v0.2gh8】0 料只能弱射
            if (SessionState.GetInt(K_AIM2, 0) == 1 && pl != null && Time.time > 1.2f) MeasureAim2(pl);
            if (SessionState.GetInt(K_WALL, 0) == 1 && pl != null && Time.time > 2.6f && SessionState.GetInt("h_wallc", 0) == 0)
            {
                SessionState.SetInt("h_wallc", 1);
                WallTest(pl);
            }

            // 【P3-14c】顶部 HUD 重叠检查（GB_H_TOP=1）：只查顶部 220px，用文字实际宽高而不是 Rect
            if (SessionState.GetInt(K_TOP, 0) == 0 && EnvI("GB_H_TOP", 0) == 1 && Time.time > 3.5f)
            {
                SessionState.SetInt(K_TOP, 1);
                Progress(DumpTopHud());
            }

            // 【v0.2e 诊断】转身漂移探针：验证「旋转把角色甩出去」到底是不是 COM 偏心导致
            //   A 组 = prefab 原样（胶囊 center.x = 0.2 -> 自动 COM 偏心）
            //   B 组 = 把 COM 强行改到 root 正下方，重复同样 90°
            if (SessionState.GetInt(K_AIM, 0) == 0 && EnvI("GB_H_AIM", 0) == 1 && Time.time > 3.0f && pl != null)
            {
                var rbA = pl.GetComponent<Rigidbody>();
                var ccA = pl.GetComponent<CapsuleCollider>();
                if (rbA != null)
                {
                    SessionState.SetInt(K_AIM, 1);
                    var pmA = pl.GetComponent<PlayerMovement>();
                    if (pmA != null) pmA.enabled = false;   // 关掉真实转向，避免和探针抢同一个旋转
                    Progress("[AIM] 基线 COM(local)=" + rbA.centerOfMass.ToString("F3")
                        + "（" + (rbA.automaticCenterOfMass ? "自动" : "手动") + "）"
                        + " 世界COM=" + rbA.worldCenterOfMass.ToString("F3")
                        + " 插值=" + rbA.interpolation
                        + " 胶囊center=" + (ccA != null ? ccA.center.ToString("F3") : "null")
                        + " maxAngularVelocity=" + rbA.maxAngularVelocity.ToString("F2") + " rad/s ("
                        + (rbA.maxAngularVelocity * Mathf.Rad2Deg).ToString("F0") + " °/s)"
                        + " 物理步=" + Time.fixedDeltaTime.ToString("F3") + "s"
                        + " Cursor.visible=" + Cursor.visible);
                    SessionState.SetFloat("h_ax", pl.transform.position.x);
                    SessionState.SetFloat("h_az", pl.transform.position.z);
                    SessionState.SetFloat("h_ay", pl.transform.eulerAngles.y);
                    Progress("[AIM] 起点 pos=" + pl.transform.position.ToString("F2") + " yaw=" + pl.transform.eulerAngles.y.ToString("F1"));
                }
            }
            else if (SessionState.GetInt(K_AIM, 0) == 1 && Time.time > 3.3f && pl != null)
            {
                var rbA = pl.GetComponent<Rigidbody>();
                if (rbA != null)
                {
                    rbA.rotation = Quaternion.Euler(0f, 0f, 0f);   // 直接写，作为零点
                    float y0 = pl.transform.eulerAngles.y;
                    SessionState.SetFloat("h_ay", y0);
                    SessionState.SetFloat("h_atgt", 180f);
                    SessionState.SetFloat("h_ax", pl.transform.position.x);
                    SessionState.SetFloat("h_az", pl.transform.position.z);
                    SessionState.SetFloat("h_at0", Time.time);
                    SessionState.SetInt(K_AIM, 2);
                    rbA.MoveRotation(Quaternion.Euler(0f, 180f, 0f));   // 要求瞬间转 180°
                    Progress("[AIM] 零点 yaw=" + y0.ToString("F1") + " -> MoveRotation(+180°)，开始计步");
                }
            }
            else if (SessionState.GetInt(K_AIM, 0) == 2 && Time.time > 3.34f && pl != null)
            {
                float tgt = SessionState.GetFloat("h_atgt", 180f);
                float cur = pl.transform.eulerAngles.y;
                float left = Mathf.Abs(Mathf.DeltaAngle(cur, tgt));
                int n = SessionState.GetInt("h_an", 0) + 1;
                SessionState.SetInt("h_an", n);
                float ta0 = SessionState.GetFloat("h_at0", 0f);
                Progress("[AIM] 步 " + n + "  t=+" + (Time.time - ta0).ToString("F3") + "s  yaw=" + cur.ToString("F1")
                    + "  还剩 " + left.ToString("F1") + "°");
                if (left < 1f || Time.time - ta0 > 3f)
                {
                    float dt = Time.time - ta0;
                    float dx = pl.transform.position.x - SessionState.GetFloat("h_ax", 0f);
                    float dz = pl.transform.position.z - SessionState.GetFloat("h_az", 0f);
                    Progress("[AIM] 结论：180° 摆正用时 = " + dt.ToString("F3") + "s  步数=" + n
                        + "  位置漂移=" + Mathf.Sqrt(dx * dx + dz * dz).ToString("F3") + "m"
                        + "  实际角速度=" + (180f / Mathf.Max(0.001f, dt)).ToString("F0") + " °/s");
                    SessionState.SetInt(K_AIM, 3);
                    Finish(false);
                }
            }

            // 【v0.2e】GB_H_TUT=1：教学切片 4 步 + 准星端到端
            //   步 1 靠 bot 走路（真实位移）；步 2 由本探针强制转 120°（批甩鼠标）；
            //   步 3 靠 GB_H_FIRE=1 的真开火（WeaponRuntime.Shoot）；步 4 靠 bot 杀人。
            if (EnvI("GB_H_TUT", 0) == 1)
            {
                if (SessionState.GetInt("h_tut1", 0) == 0 && Time.time > 3.5f)
                {
                    SessionState.SetInt("h_tut1", 1);
                    Progress("[TUT] 初始 gate=" + TutorialSlice.GateOpen + " step=" + TutorialSlice.CurrentStep
                        + " ui=" + TutorialSlice.UiBuilt + " stepsDone=" + TutorialSlice.StepsDone);
                    Progress("[XAIR] 准星 built=" + CrosshairUI.IsBuilt + " 可见=" + CrosshairUI.IsVisible
                        + " 子元素=" + CrosshairUI.ChildCount + " 位置=" + CrosshairUI.ReticlePos.ToString("F0")
                        + " 鼠标=" + ((Vector2)Input.mousePosition).ToString("F0"));
                    var cardUI = GameObject.Find("TutCard");
                    if (cardUI != null)
                    {
                        var prtU = cardUI.GetComponent<RectTransform>();
                        var wU = new Vector3[4]; prtU.GetWorldCorners(wU);
                        bool inScreen = wU[0].x >= -1f && wU[2].x <= Screen.width + 1f && wU[0].y >= -1f && wU[2].y <= Screen.height + 1f;
                        Progress("[TUTUI] 卡片 左=" + wU[0].x.ToString("F0") + " 右=" + wU[2].x.ToString("F0")
                            + " 底=" + wU[0].y.ToString("F0") + " 顶=" + wU[2].y.ToString("F0")
                            + " 屏=" + Screen.width + "x" + Screen.height
                            + " 子文本=" + prtU.childCount + " 判定=" + (inScreen ? "OK（在屏内）" : "!! 出界"));
                    }
                    else Progress("[TUTUI] 找不到 TutCard");
                }
                if (SessionState.GetInt("h_tut2", 0) == 0 && pl != null)
                {
                    // 步 1 未过之前，直接小步位移（PlayMovement.move() 无输入时会把 rb 钉住，
                    //   所以不改走 rb.MovePosition，直接抬 transform）
                    if (TutorialSlice.StepsDone < 1)
                    {
                        Vector3 d = new Vector3(Mathf.Cos(Time.time * 3f), 0f, Mathf.Sin(Time.time * 3f))
                                  * 5f * Time.deltaTime;
                        pl.transform.position = pl.transform.position + d;
                    }
                    // 步 1 一过，立刻甩一个 +120°（拟甩鼠标）
                    else
                    {
                        SessionState.SetInt("h_tut2", 1);
                        pl.transform.rotation = Quaternion.Euler(0f, pl.transform.eulerAngles.y + 120f, 0f);
                        Progress("[TUT] 步1 已过 -> 强制转向 +120°（拟甩鼠标）");
                    }
                }
                if (SessionState.GetInt("h_tut3", 0) == 0 && Time.time > 6.0f)
                {
                    SessionState.SetInt("h_tut3", 1);
                    var ld0 = LevelDirector.instance;
                    Progress("[TUT] 中途 gate=" + TutorialSlice.GateOpen + " step=" + TutorialSlice.CurrentStep
                        + " stepsDone=" + TutorialSlice.StepsDone + " shots=" + WeaponRuntime.ShotsFired
                        + " kills=" + (ScoreBoard.scroes / 10)
                        + " 相位=" + (ld0 != null ? ld0.CurrentPhase.ToString() : "null"));
                }
                if (TutorialSlice.IsDone && SessionState.GetInt("h_tut4", 0) == 0)
                {
                    SessionState.SetInt("h_tut4", 1);
                    var ld1 = LevelDirector.instance;
                    Progress("[TUT] 结束 stepsDone=" + TutorialSlice.StepsDone + " t=" + Time.time.ToString("F1")
                        + "s 相位=" + (ld1 != null ? ld1.CurrentPhase.ToString() : "null")
                        + " shots=" + WeaponRuntime.ShotsFired + " kills=" + (ScoreBoard.scroes / 10)
                        + "  → 判定=" + (TutorialSlice.StepsDone >= 4 && TutorialSlice.GateOpen ? "OK（4 步全过且已放行第一关）" : "!! 不对"));
                    Finish(false);
                }
                if (Time.time > 45f && SessionState.GetInt("h_tut4", 0) == 0)
                {
                    SessionState.SetInt("h_tut4", 1);
                    Progress("[TUT] !! 45s 未完成 step=" + TutorialSlice.CurrentStep + " stepsDone=" + TutorialSlice.StepsDone
                        + " shots=" + WeaponRuntime.ShotsFired + " kills=" + (ScoreBoard.scroes / 10));
                    Finish(false);
                }
            }

            // 【P3-14c】榴弹伪炮弹端到端（GB_H_SHELL=1）：装 GL -> 反射 Shoot -> 等落地
            if (SessionState.GetInt(K_SHELL, 0) == 0 && EnvI("GB_H_SHELL", 0) == 1 && Time.time > 3.0f && pl != null)
            {
                SessionState.SetInt(K_SHELL, 1);
                var gmS = GunManager.instance;
                if (gmS != null) { try { gmS.EquipId("GL"); } catch { } }
                var wrS = pl.GetComponentInChildren<WeaponRuntime>(true);
                int l0 = ShellProjectile.Launched;
                var ms = typeof(WeaponRuntime).GetMethod("Shoot", BindingFlags.NonPublic | BindingFlags.Instance);
                if (wrS != null && ms != null && wrS.def != null)
                {
                    try { ms.Invoke(wrS, null); }
                    catch (System.Exception e) { Progress("[SHELL] Shoot 异常: " + e.Message); }
                }
                SessionState.SetInt("h_shl", l0);
                SessionState.SetFloat("h_sht2", Time.time);
                Progress("[SHELL] 装 GL 并开火 def=" + (wrS != null && wrS.def != null ? wrS.def.id : "null")
                    + " launched=" + ShellProjectile.Launched);
            }
            if (SessionState.GetInt(K_SHELL, 0) == 1 && SessionState.GetInt("h_shdone", 0) == 0
                && Time.time - SessionState.GetFloat("h_sht2", 0f) > 1.2f)
            {
                SessionState.SetInt("h_shdone", 1);
                int l0 = SessionState.GetInt("h_shl", 0);
                int dl = ShellProjectile.Launched - l0;
                Progress("[SHELL] 结果 launched +" + dl + " arrived总=" + ShellProjectile.Arrived
                    + " 判定=" + (dl == 1 && ShellProjectile.Arrived >= 1 ? "OK（炮弹已发射并引爆）" : "!! 不对"));
            }
            // 【P3-7】弹药救援兜底实测：在一定时间窗内把料强压到 0
            if (SessionState.GetInt(K_DRAIN, 0) == 1 && Time.time > 6f && Time.time < 20f)
                MaterialWallet.mat = 0m;

            // 【P3-7 治根 A/B/H1/H2】枯竭危机验收
            int fmMode = SessionState.GetInt(K_FAMINE, 0);
            if (fmMode > 0 && pl != null && Time.time > 6f && !ResultScreenUI.isOpen)
            {
                bool fmEsc = SessionState.GetInt("h_fmesc", 0) == 1;
                if (!fmEsc) MaterialWallet.mat = 0m;   // 脱险前才强行见底（脱险后放开）
                if (FamineGuard.instance != null && !FamineGuard.instance.IsActive
                    && SessionState.GetInt("h_fmopen", 0) == 1 && !fmEsc)
                {
                    SessionState.SetInt("h_fmesc", 1);
                    Progress("[FAMINE] 枯竭结束 t=" + Time.time.ToString("F1")
                        + " mat=" + (long)MaterialWallet.mat + " 结算屏=" + ResultScreenUI.isOpen);
                }
                if (!fmEsc && FamineGuard.instance != null && FamineGuard.instance.IsActive)
                {
                    if (SessionState.GetInt("h_fmopen", 0) == 0)
                    {
                        SessionState.SetInt("h_fmopen", 1);
                        Progress("[FAMINE] 进入枯竭 t=" + Time.time.ToString("F1"));
                        SessionState.SetFloat("h_fmw0", Time.time);
                    }
                    if (fmMode == 2)   // 保底射击（走真代码路径 ShootWeak）
                    {
                        if (SessionState.GetInt("h_eq", 0) == 0)   // 先装枪，否则 wr.def == null
                        {
                            SessionState.SetInt("h_eq", 1);
                            var gm3 = GunManager.instance;
                            if (gm3 != null) { try { gm3.EquipId(Env("GB_H_GUN", "AR")); } catch { } }
                        }
                        var wr3 = pl.GetComponentInChildren<WeaponRuntime>(true);
                        if (wr3 != null && wr3.def != null)
                        {
                            var mw = typeof(WeaponRuntime).GetMethod("ShootWeak", BindingFlags.NonPublic | BindingFlags.Instance);
                            if (mw != null && Time.time - SessionState.GetFloat("h_fmt", -999f) > 0.3f)
                            {
                                SessionState.SetFloat("h_fmt", Time.time);
                                SessionState.SetInt(K_FMW, SessionState.GetInt(K_FMW, 0) + 1);
                                try { mw.Invoke(wr3, null); } catch (System.Exception) { errCount++; }
                            }
                        }
                    }
                    else if (fmMode == 3)   // 以血换弹（一次）
                    {
                        if (SessionState.GetInt("h_fmb", 0) == 0)
                        {
                            SessionState.SetInt("h_fmb", 1);
                            try { FamineGuard.instance.TryBloodSwap(); } catch (System.Exception e) { errCount++; if (emsg.Count < 12) emsg.Add("blood: " + e.Message); }
                        }
                    }
                    else if (fmMode == 5)   // 【P1 · 2026-11-23】弱射经济（确定性）：跳过无头 aim，走真实伤害管线
                    {
                        // 无头 -nographics 下 AimSolver 无解 -> ShootWeak 的 hitscan 常年打空（模式 2 实测
                        // dumy=2 和 10 都是 0 杀）。这里只绕过“瞄准”，
                        // 伤害公式、戴弹、骨甲、减伤、成本全走真实代码。
                        if (SessionState.GetInt("h_eq", 0) == 0)
                        {
                            SessionState.SetInt("h_eq", 1);
                            var gm5 = GunManager.instance;
                            if (gm5 != null) { try { gm5.EquipId(Env("GB_H_GUN", "AR")); } catch { } }
                        }
                        var wr5 = pl.GetComponentInChildren<WeaponRuntime>(true);
                        if (wr5 != null && wr5.def != null && Time.time - SessionState.GetFloat("h_fmt", -999f) > 0.32f)
                        {
                            SessionState.SetFloat("h_fmt", Time.time);
                            SessionState.SetInt(K_FMW, SessionState.GetInt(K_FMW, 0) + 1);
                            // 【v0.2gh10】与生产同口径：榴弹系 damage=0 要走 explosionDamage
                            int rawDmg = wr5.ComputeWeakDamage(wr5.def, FamineGuard.isFamine);
                            // 聚焦：同一个目标打到死才换。否则 23 发×2=46 点伤害摄到
                            // 12 只身上 = 0 杀（已实测）。真人不会这么打。
                            if (ecoTarget == null || ecoTarget.isdead
                                || Vector3.Distance(ecoTarget.transform.position, pl.transform.position) > 25f)
                            {
                                ecoTarget = null; float bd = 25f;
                                foreach (var e in EnemyHealth.All)
                                {
                                    if (e == null || e.isdead) continue;
                                    float d = Vector3.Distance(e.transform.position, pl.transform.position);
                                    if (d < bd) { bd = d; ecoTarget = e; }
                                }
                            }
                            EnemyHealth best = ecoTarget;
                            if (best != null)
                            {
                                int before = best.starth;
                                best.takedamage(rawDmg, best.transform.position + Vector3.up * 0.5f, 0f);   // 与 ShootWeak 新语义一致：不过 PlayerDamage
                                if (SessionState.GetInt("h_fmv", 0) == 0)
                                {
                                    SessionState.SetInt("h_fmv", 1);
                                    Progress("[FAMINE] 弱射经济探针：AR dmg=" + wr5.def.damage + " 弱射系数=" + wr5.weakDamageMul
                                        + " 枯竭信号=" + FamineGuard.isFamine + " -> raw=" + rawDmg
                                        + " (不过 PlayerDamage)"
                                        + " 目标 " + best.name + " 血 " + before + "->" + best.starth);
                                }
                                if (best.isdead)
                                {
                                    FamineGuard.NoteWeakKill();   // 【P5】与 ShootWeak 同口径
                                    int n = SessionState.GetInt("h_fmk", 0) + 1;
                                    SessionState.SetInt("h_fmk", n);
                                    float fmT0 = SessionState.GetFloat("h_fmw0", Time.time);
                                    Progress("[FAMINE] 弱射击杀 #" + n + "  t=" + Time.time.ToString("F1")
                                        + "  窗口内用时=" + (Time.time - fmT0).ToString("F1") + "s  跳得=" + SessionState.GetInt(K_FMW, 0) + " 发");
                                    ecoTarget = null;
                                }
                            }
                            if (SessionState.GetInt("h_god", 0) == 1)
                            {
                                var ph5 = pl.GetComponent<PlayerHealth>();
                                if (ph5 != null && ph5.starthealth < ph5.maxHealth) ph5.starthealth = ph5.maxHealth;
                            }
                        }
                    }
                    else if (fmMode == 4)   // 免扣融合（一次）
                    {
                        if (SessionState.GetInt("h_fmf", 0) == 0)
                        {
                            SessionState.SetInt("h_fmf", 1);
                            var um2 = UpgradeManager.instance;
                            if (um2 != null)
                            {
                                Progress("[FAMINE] 免扣融合可用=" + FamineGuard.instance.FreeFusionAvailable
                                    + " FusionUnlocked=" + um2.FusionUnlocked + " mat=" + (long)MaterialWallet.mat);
                                try { FamineGuard.instance.ConsumeFreeFusion(); } catch (System.Exception e) { errCount++; if (emsg.Count < 12) emsg.Add("freeFusion: " + (e.InnerException != null ? e.InnerException.Message : e.Message)); }
                                Progress("[FAMINE] 免扣融合后 mat=" + (long)MaterialWallet.mat
                                    + " IsActive=" + FamineGuard.instance.IsActive);
                            }
                        }
                    }
                }
            }
            // 【P0 · 2026-11-23】图鉴 4 tab 自动验证：直接 ShowTab(0..3)，读私有 curTab / navBtns / navCols
            if (SessionState.GetInt("h_cx4", 0) == 1 && SessionState.GetInt("h_cx4done", 0) == 0 && Time.time > 8f)
            {
                SessionState.SetInt("h_cx4done", 1);
                try
                {
                    CodexUI.EnsureExists();
                    var cx = CodexUI.instance;
                    if (cx != null)
                    {
                        cx.Show();
                        Progress("[CODEX4] 打开后 IsShowing=" + CodexUI.IsShowing);
                        var ty = typeof(CodexUI);
                        var fTab = ty.GetField("curTab", BindingFlags.NonPublic | BindingFlags.Instance);
                        var fNav = ty.GetField("navBtns", BindingFlags.NonPublic | BindingFlags.Instance);
                        var fCols = ty.GetField("navCols", BindingFlags.NonPublic | BindingFlags.Instance);
                        bool allOk = true;
                        for (int n = 0; n < 4; n++)
                        {
                            cx.ShowTab(n);
                            int cur = (int)fTab.GetValue(cx);
                            var nav = fNav.GetValue(cx) as System.Array;
                            int navN = nav != null ? nav.Length : 0;
                            int cols = (int)fCols.GetValue(cx);
                            // tab0 融合 30 格；tab2 材料 6 格；tab1 敌人 / tab3 战绩 纯文字 = 0
                            bool okTab = cur == n;
                            bool okNav = (n == 0 || n == 2) ? navN > 0 : navN == 0;
                            allOk &= okTab && okNav;
                            Progress("[CODEX4] ShowTab(" + n + ") -> curTab=" + cur + (okTab ? " OK" : " FAIL")
                                + " 可导航=" + navN + ((n == 0 || n == 2) ? "(期望>0)" : "(期望0)") + (okNav ? " OK" : " FAIL")
                                + " 列=" + cols + " IsShowing=" + CodexUI.IsShowing);
                        }
                        cx.Hide();
                        Progress("[CODEX4] 关闭后 IsShowing=" + CodexUI.IsShowing + " 结果=" + (allOk ? "全部通过" : "有 FAIL"));
                    }
                    else Progress("[CODEX4] CodexUI.instance 为空");
                }
                catch (System.Exception e) { Progress("[CODEX4] 异常 " + e.Message); }
            }
            // 【S5-4】验 BGM 切换：把 GameState 推到 Playing（Derive() 条件是 selectedGun>=0）
            if (SessionState.GetInt(K_PLAY, 0) == 1 && Time.time > 2f && SessionState.GetInt("h_pg", 0) == 0)
            {
                SessionState.SetInt("h_pg", 1);
                var um = UpgradeManager.instance;
                if (um != null) { try { um.selectedGun = 2; } catch { } }
            }

            // 【P3-13/P3-14b】超血：能否超过 100、封顶多少、衰减 1/s、挨打不重置、HUD 可视化
            if (SessionState.GetInt("h_ohm", 0) == 1)
            {
                int ohc = SessionState.GetInt("h_ohc", 0);
                if (ohc == 0 && Time.time > 2.5f && pl != null)
                {
                    SessionState.SetInt("h_ohc", 1);
                    var pho = pl.GetComponent<PlayerHealth>();
                    if (pho != null)
                    {
                        int cap = pho.OverhealHpMax;
                        pho.AddArmor(9999);                        // 吸掉真实敌人的伤害，但 takedamage 仍完整走一遍
                        pho.starthealth = pho.maxHealth;           // 钉到「满血 100」
                        int h0 = pho.starthealth;
                        int heart = pho.HealPickup(5);             // 满血一颗红心应 +10
                        // 【P3-14c】L1 飘字 / L4 一次性提示：拾取当帧就应存在
                        bool popup = GameObject.Find("HealPopup") != null;
                        bool hint = GameObject.Find("OverhealHint") != null;
                        pho.HealPickup(5); pho.HealPickup(5);
                        int h3 = pho.starthealth;
                        pho.Heal(200);                             // 猛灌，验上限
                        int hMax = pho.starthealth;
                        string msg = "[P3-13] 超血 cap=" + cap + " 满血=" + h0 + " 满血红心每颗+" + heart
                            + " 连吃3红心->" + h3 + " 再灌200->" + hMax
                            + " 飘字=" + (popup ? "有" : "无") + " 一次性提示=" + (hint ? "有" : "无")
                            + " 判定=" + ((heart == 10 && h3 == h0 + heart * 3 && hMax == cap && popup && hint)
                                ? "OK（满血+10、能超血、封顶、飘字+提示都在）" : "!! 不对");
                        Progress(msg);

                        pho.starthealth = pho.OverhealHpMax;
                        SessionState.SetFloat("h_oh_t0", Time.time);
                        SessionState.SetFloat("h_oh_next", 1f);
                        SessionState.SetInt("h_oh_n", 0);
                        SessionState.SetInt("h_oh_reset", 0);
                        SessionState.SetString("h_ohdump", msg + " || 衰减: 钉" + pho.OverhealHpMax + "(t0，每帧挨打0伤)");
                    }
                }
                else if (ohc == 1 && pl != null)
                {
                    var pho2 = pl.GetComponent<PlayerHealth>();
                    if (pho2 != null)
                    {
                        try { pho2.takedamage(0); } catch { }     // 每帧模拟挨打：只验它不再重置衰减计时

                        float ohT0 = SessionState.GetFloat("h_oh_t0", 0f);
                        float ohNext = SessionState.GetFloat("h_oh_next", 1f);
                        int nSample = SessionState.GetInt("h_oh_n", 0);
                        if (nSample < 12 && Time.time - ohT0 >= ohNext)
                        {
                            string hud = pho2.playerhealth != null ? pho2.playerhealth.text : "(无)";
                            SessionState.SetString("h_ohdump", SessionState.GetString("h_ohdump", "")
                                + " +" + ohNext.ToString("F0") + "s=" + pho2.starthealth + "[" + hud + "]");
                            SessionState.SetInt("h_oh_n", nSample + 1);
                            SessionState.SetFloat("h_oh_next", ohNext + 1f);
                        }

                        // 采完 12 个点后：血钉到「上限+2」，验掉回 100 后 HUD 归位（纯数字）
                        if (nSample >= 12 && SessionState.GetInt("h_oh_reset", 0) == 0)
                        {
                            SessionState.SetInt("h_oh_reset", 1);
                            SessionState.SetFloat("h_oh_rt", Time.time);
                            pho2.starthealth = pho2.maxHealth + 2;
                        }
                        else if (SessionState.GetInt("h_oh_reset", 0) == 1
                            && Time.time - SessionState.GetFloat("h_oh_rt", 0f) > 4f)
                        {
                            SessionState.SetInt("h_oh_reset", 2);
                            string hudR = pho2.playerhealth != null ? pho2.playerhealth.text : "(无)";
                            bool plain = hudR == pho2.maxHealth.ToString();
                            SessionState.SetString("h_ohdump", SessionState.GetString("h_ohdump", "")
                                + " || 归位: HP=" + pho2.starthealth + " HUD=" + hudR
                                + " 判定=" + (plain ? "OK（超血清空后回到纯数字）" : "!! 文本没归位"));
                        }
                    }
                }
            }

            // 【P3-14】象卡验证：ApplyOffer(代价=象) 应额外预排 ElephantCardExtra 只象
            if (SessionState.GetInt("h_ecard", 0) == 1 && SessionState.GetInt("h_ecardc", 0) == 0 && Time.time > 3.5f)
            {
                SessionState.SetInt("h_ecardc", 1);
                var ldE = LevelDirector.instance;
                if (ldE == null) Progress("[P3-14] !! LevelDirector null");
                else
                {
                    int pre = ldE.PendingExtraTotal;
                    var off = new BuffOffer();
                    off.playerId = PlayerBuffId.Damage;
                    off.playerValue = 10f;
                    off.enemyKind = EnemyKind.Elephant;
                    off.enemyId = EnemyBuffId.Hp;
                    off.enemyValue = 35f;
                    BuffRuntime.ApplyOffer(off);
                    int post = ldE.PendingExtraTotal;
                    string line = BuffRuntime.EnemyBuffLines(EnemyKind.Elephant).Length > 0
                        ? BuffRuntime.EnemyBuffLines(EnemyKind.Elephant)[0] : "(空)";
                    string msg = "[P3-14] 象卡：ApplyOffer(象) 预排 " + pre + " -> " + post
                        + "（期望 +" + BuffRuntime.ElephantCardExtra + "） 象增益=" + line
                        + " 判定=" + ((post - pre == BuffRuntime.ElephantCardExtra) ? "OK" : "!! 不对");
                    SessionState.SetString("h_ecarddump", msg);
                    Progress(msg);
                }
            }

            // 【P3-14】首领 nav.speed 采样（取峰值）
            {
                float mx = SessionState.GetFloat("h_bossmx", 0f);
                foreach (var eb in EnemyHealth.All)
                {
                    if (eb == null || eb.isdead) continue;
                    if (eb.kind != EnemyKind.Elephant || !eb.isClone) continue;
                    var ag2 = eb.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if (ag2 != null && ag2.speed > mx) mx = ag2.speed;
                }
                SessionState.SetFloat("h_bossmx", mx);
            }

            // 【P2.5-76】分裂命中验证：在枪口正前方 8m 放一只 0.5 倍体型的敌人（钉住不动），
            //   让真实开火去打它 —— 验低位补偿到底生效没有（GB_H_SPLIT=1）
            if (SessionState.GetInt(K_SPL, 0) == 1 && Time.time > 2f
                && SessionState.GetInt(K_SPLS, 0) == 0 && pl != null)
            {
                SessionState.SetInt(K_SPLS, 1);
                var wr0 = pl.GetComponentInChildren<WeaponRuntime>(true);
                if (wr0 != null && wr0.def != null)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                        "Assets/_Project/Prefabs/Enemies/Enemy_Fast_SkeletonMinion.prefab");
                    if (prefab != null)
                    {
                        Vector3 o = wr0.transform.position, d = wr0.transform.forward;
                        Vector3 sp = o + d * 8f; sp.y = 0f;
                        var go = (GameObject)Object.Instantiate(prefab, sp, Quaternion.identity);
                        go.transform.localScale = go.transform.localScale * 0.5f;
                        foreach (var e in new List<EnemyHealth>(EnemyHealth.All))
                            if (e != null && e.gameObject != go) { try { Object.Destroy(e.gameObject); } catch { } }
                        var ag = go.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (ag != null) ag.enabled = false;
                        var mv = go.GetComponent<EnemyMovement>(); if (mv != null) mv.enabled = false;
                        var eh0 = go.GetComponent<EnemyHealth>();
                        if (eh0 != null)
                        {
                            SessionState.SetInt(K_SPLID, go.GetInstanceID());
                            SessionState.SetInt(K_SPLHP0, eh0.starth);
                            SessionState.SetInt(K_SPLMAX, eh0.maxHp);
                            splEnemy = eh0;
                            SessionState.SetInt(K_SPLHP, eh0.starth);
                        }
                        Progress("[SPLIT] 测试小怪放置于 " + sp.ToString("F2")
                                 + " 体型x0.5 hp=" + (eh0 != null ? eh0.starth : -1)
                                 + " 枪口=" + o.ToString("F3") + " 方向=" + d.ToString("F3"));
                    }
                }
            }

            // 【P2.5-77】暂停菜单实测：打开它并把每个 RectTransform 的上下边 dump 出来
            // 【P2.5-82】到点强制击杀玩家（验「阵亡 -> 结算」且不再自动重开场景）
            if (SessionState.GetInt("h_killm", 0) == 1 && SessionState.GetInt("h_killc", 0) == 0
                && Time.time > 8f && pl != null)
            {
                SessionState.SetInt("h_killc", 1);
                var phk = pl.GetComponent<PlayerHealth>();
                if (phk != null) { phk.takedamage(99999); Progress("[LEVEL] 已强制击杀玩家 t=" + Time.time.ToString("F1")); }
            }

            // 【P2.5-82 · P3-01】关卡导演冒烟：把节奏压到几十秒内能走完整条线
            if (SessionState.GetInt("h_godm", 0) == 1) DebugPanel.GodMode = true;
            B4ShieldProbe();
            B5BehemothProbe();
            B6CaptainProbe();
            BossPhaseProbe();
            BossBarDumpTick();
            if (SessionState.GetInt("h_autom", 0) == 1 && BuffRuntime.uiOpen && BuffChoiceUI.instance != null)
                BuffChoiceUI.instance.AutoChoose(0);
            // GB_H_LEVEL=2 -> 压节奏冒烟；=1 -> 只挂 dump（跑真计划）
            if (SessionState.GetInt("h_lvm", 0) == 2 && SessionState.GetInt("h_lvc", 0) == 0 && Time.time > 0.5f)
            {
                SessionState.SetInt("h_lvc", 1);
                LevelDirector ld = LevelDirector.instance;
                if (ld != null)
                {
                    ld.prepareTime = 0.6f;
                    ld.betweenSpawn = 0.12f;
                    ld.waveClearDelay = 0.3f;
                    ld.waveTimeout = 12f;
                    ld.bossHpMul = 0.25f;
                    ld.bossScale = 1.30f;
                    ld.bossEscortFast = 1;
                    ld.bossEscortTank = 0;
                    if (ld.waves != null)
                        for (int i = 0; i < ld.waves.Length; i++)
                        {
                            ld.waves[i].fast = 2; ld.waves[i].tank = 0; ld.waves[i].big = 0;
                            ld.waves[i].window = 0.4f; ld.waves[i].upgradeAfter = true;
                        }
                    Progress("[LEVEL] 冒烟计划已装载（3x2 小怪 + 弱首领）");
                }
                else Progress("[LEVEL] !! LevelDirector.instance == null");
            }

            // 【P3-10】难度分档：局中切换并 dump 生效值
            if (SessionState.GetInt("h_tierm", 0) == 1 && SessionState.GetInt("h_tierc", 0) == 0 && Time.time > 1.2f)
            {
                SessionState.SetInt("h_tierc", 1);
                LevelDirector ld3 = LevelDirector.instance;
                if (ld3 != null)
                {
                    int t = SessionState.GetInt("h_tier", -1);
                    if (t >= 0) ld3.ApplyDifficultyTier(t);
                    if (SessionState.GetInt("h_fto", 0) == 1) ld3.waveTimeout = 6f;
                    Progress("[P3-10] tier=" + ld3.difficultyTier + "(" + LevelDirector.TierName(ld3.difficultyTier)
                        + ") enemySpeedMul=" + EnemyMovement.difficultySpeedMul.ToString("F2")
                        + " prepareTime=" + ld3.prepareTime.ToString("F2")
                        + " waveTimeout=" + ld3.waveTimeout.ToString("F1"));
                }
            }

            // 【P2.5-81】光标验收：先把封面收掉，造出「真·Playing」状态
            if (SessionState.GetInt("h_curm", 0) == 1 && Time.time > 2.5f && SessionState.GetInt("h_curc", 0) == 0)
            {
                SessionState.SetInt("h_curc", 1);
                var cov = GameObject.Find("GunbondCover");     // CoverUI.IsShowing = 该 panel 是否 activeInHierarchy
                if (cov != null) cov.SetActive(false);
                CoverUI.isOpen = false;
                var gsu = Object.FindObjectOfType<GunSelectUI>();
                if (gsu != null) { try { gsu.Hide(); } catch { } }
                Progress("[CUR] 已收掉封面/选枪");
            }

            // 【P2.5-81】暂停后延迟复读光标（同帧读的是旧值：GameCursor.Update 还没跑）
            if (SessionState.GetInt("h_pzw", 0) == 0 && Time.time > 4.5f && PauseMenu.isOpen)
            {
                SessionState.SetInt("h_pzw", 1);
                Progress("[CUR] 暂停后（下一帧起）光标 visible=" + Cursor.visible
                    + "  pauseOpen=" + PauseMenu.isOpen + "（期望 True）");
            }

            // 【P2.5-79】音频验收：开机时谁在响 + 融合枪开火音事件名 + BGM 有效音量
            if (SessionState.GetInt("h_aum", 0) == 1 && Time.time > 0.5f && SessionState.GetInt("h_auc", 0) == 0)
            {
                SessionState.SetInt("h_auc", 1);
                var ab = new StringBuilder();
                var srcs = Object.FindObjectsOfType<AudioSource>();
                ab.AppendLine("[AUDIO] 开机时场景里的音源数 = " + srcs.Length);
                foreach (var s in srcs)
                {
                    if (s == null) continue;
                    ab.AppendLine("[AUDIO]   " + s.gameObject.name
                        + "  clip=" + (s.clip != null ? s.clip.name : "(null)")
                        + "  playing=" + s.isPlaying + "  vol=" + s.volume.ToString("F3")
                        + "  onAwake=" + s.playOnAwake + "  loop=" + s.loop);
                }
                float mv = AudioManager.MusicVolume;
                ab.AppendLine("[AUDIO] MusicVolume=" + mv.ToString("F2")
                    + "  MusicBoost=" + BgmDirector.MusicBoost.ToString("F2")
                    + "  => 有效增益 " + (20f * Mathf.Log10(Mathf.Max(0.0001f, mv * BgmDirector.MusicBoost))).ToString("F1") + " dB");

                var gm2 = GunManager.instance;
                var wr2 = pl != null ? pl.GetComponentInChildren<WeaponRuntime>(true) : null;
                var mif = typeof(WeaponRuntime).GetMethod("FireEventId", BindingFlags.NonPublic | BindingFlags.Instance);
                foreach (var gid in new string[] { "AR", "AR+BURN", "FT+BURN", "SR+FROST", "GL+BLAST", "SG+PIERCE" })
                {
                    try
                    {
                        if (gm2 != null) gm2.EquipId(gid);
                        if (wr2 != null && mif != null && wr2.def != null)
                        {
                            string ev = (string)mif.Invoke(wr2, null);
                            ab.AppendLine("[AUDIO]   武器 " + gid + " (def.id=" + wr2.def.id + ") -> 事件 " + ev
                                + "  库里有=" + SoundLibrary.Has(ev));
                        }
                    }
                    catch (System.Exception ex) { ab.AppendLine("[AUDIO]   " + gid + " 异常 " + ex.Message); }
                }
                SessionState.SetString("h_auddump", ab.ToString());
                Progress(ab.ToString());
            }

            // 【P2.5-78】伤害数字避让验收：同一世界点同一帧连弹 8 个（最坏情形），量两两距离
            if (SessionState.GetInt("h_dmgm", 0) == 1 && Time.time > 3f && SessionState.GetInt("h_dmgc", 0) == 0)
            {
                SessionState.SetInt("h_dmgc", 1);
                try
                {
                    DamageNumberUI.EnsureExists();
                    var dn = DamageNumberUI.instance;
                    Vector3 hp2 = pl != null ? pl.transform.position + Vector3.up * 1.2f : Vector3.up * 1.2f;
                    for (int i = 0; i < 8; i++) dn.Show(hp2, 7, false);

                    var dc = GameObject.Find("DamageCanvas");
                    var pts = new List<Vector2>();
                    var dd = new StringBuilder();
                    if (dc != null)
                        foreach (Transform ch in dc.transform)
                        {
                            if (!ch.gameObject.activeSelf) continue;
                            var rt = ch as RectTransform;
                            if (rt != null) pts.Add(rt.position);
                        }
                    int bad = 0;
                    for (int i = 0; i < pts.Count; i++)
                        for (int j = i + 1; j < pts.Count; j++)
                        {
                            float dx = Mathf.Abs(pts[i].x - pts[j].x), dy = Mathf.Abs(pts[i].y - pts[j].y);
                            if (dx < 36f && dy < 22f) bad++;
                        }
                    dd.AppendLine("[DMG] 同帧弹 8 个 -> 活跃数字 " + pts.Count + " 个；"
                        + (bad == 0 ? "【两两都不重叠】" : ("!! 重叠对数 = " + bad)));
                    for (int i = 0; i < pts.Count; i++)
                        dd.AppendLine("        #" + i + " (" + pts[i].x.ToString("F1") + ", " + pts[i].y.ToString("F1") + ")");
                    SessionState.SetString("h_dmgdump", dd.ToString());
                    Progress(dd.ToString());
                }
                catch (System.Exception ex) { Progress("[DMG] 异常: " + ex.Message); }
            }

            // 【P2.5-78】增益牌排版验收：真的弹一次三选一，量每张卡每个标签的「框高 vs 文字需要高」
            if (SessionState.GetInt("h_bufm", 0) == 1 && Time.time > 4f && SessionState.GetInt("h_bufc", 0) == 0)
            {
                SessionState.SetInt("h_bufc", 1);
                try
                {
                    BuffChoiceUI.EnsureExists();
                    var bu = BuffChoiceUI.instance;
                    var mi2 = typeof(BuffChoiceUI).GetMethod("ShowOffers", BindingFlags.NonPublic | BindingFlags.Instance);
                    if (mi2 != null && bu != null) mi2.Invoke(bu, null);

                    var panel = GameObject.Find("BuffChoicePanel");
                    var bd = new StringBuilder();
                    int bad = 0, nCard = 0;
                    if (panel == null) bd.AppendLine("[BUFF] !! 找不到 BuffChoicePanel");
                    else
                        foreach (Transform card in panel.transform)
                        {
                            if (card.name != "BuffCard") continue;
                            nCard++;
                            var crt = card.GetComponent<RectTransform>();
                            bd.AppendLine("[BUFF] 卡 " + nCard + " 高=" + crt.sizeDelta.y.ToString("F0"));
                            foreach (Transform ch in card.transform)
                            {
                                var txt = ch.GetComponent<UnityEngine.UI.Text>();
                                if (txt == null) continue;
                                float box = ch.GetComponent<RectTransform>().rect.height;
                                float need = txt.preferredHeight;
                                bool over = need > box + 0.5f;
                                if (over) bad++;
                                bd.AppendLine(string.Format("[BUFF]    {0,-8} 框高={1,6:F1} 文字需要={2,6:F1} {3}",
                                    ch.name, box, need, over ? "!! 会溢出压到下一个元素" : "OK"));
                            }
                        }
                    bd.AppendLine("[BUFF] 卡片数=" + nCard + "  溢出标签数=" + bad);
                    SessionState.SetString("h_buffdump", bd.ToString());
                    Progress(bd.ToString());
                }
                catch (System.Exception ex) { Progress("[BUFF] 异常: " + ex.Message); }
            }

            // 【P2.5-78】封面按钮出界检查：开局封面还在，趁早 dump 一次
            if (SessionState.GetInt("h_uim", 0) == 1 && Time.time > 0.3f && SessionState.GetInt("h_uic", 0) == 0)
            {
                SessionState.SetInt("h_uic", 1);
                string cov = DumpPanel("GunbondCover");
                SessionState.SetString("h_coverdump", cov);
                Progress(cov);
            }

            if (SessionState.GetInt(K_PAUSE, 0) == 1 && Time.time > 3f && SessionState.GetInt("h_pz", 0) == 0)
            {
                SessionState.SetInt("h_pz", 1);
                bool curBefore = Cursor.visible;   // 【P2.5-81】
                Progress("[CUR] State=" + GameManager.State + "  pauseOpen=" + PauseMenu.isOpen
                    + "  buffUI=" + BuffRuntime.uiOpen + "  cover=" + CoverUI.IsShowing
                    + "  gunsel=" + GunSelectUI.IsShowing + "  visible=" + Cursor.visible);
                PauseMenu.EnsureExists();
                if (PauseMenu.instance != null) PauseMenu.instance.Pause();
                var card = GameObject.Find("PauseCard");
                var db = new StringBuilder();
                if (card == null) db.AppendLine("[PAUSE] !! 找不到 PauseCard");
                else
                {
                    var crt = card.GetComponent<RectTransform>();
                    var cw = new Vector3[4]; crt.GetWorldCorners(cw);
                    float cBy = cw[0].y, cTy = cw[2].y;             // 0=左下 2=右上
                    db.AppendLine("[PAUSE] 卡片 size=" + crt.sizeDelta.ToString("F0")
                        + "  world 底=" + cBy.ToString("F1") + " 顶=" + cTy.ToString("F1"));
                    int outside = 0;
                    foreach (Transform ch in card.transform)
                    {
                        var rt = ch as RectTransform;
                        if (rt == null) continue;
                        var w = new Vector3[4]; rt.GetWorldCorners(w);
                        float by = w[0].y, ty = w[2].y;
                        bool under = by < cBy - 0.01f, over = ty > cTy + 0.01f;
                        if (under || over) outside++;
                        db.AppendLine(string.Format("[PAUSE]   {0,-14} 底={1,7:F1}(距卡片底{2,7:F1}) 顶={3,7:F1}(距卡片顶{4,7:F1}) {5}",
                            ch.name, by, by - cBy, ty, cTy - ty,
                            under ? "!! 下边出界" : (over ? "!! 上边出界" : "OK")));
                    }
                    db.AppendLine("[PAUSE] 出界元素数 = " + outside);
                }
                db.AppendLine("[PAUSE] 光标 visible：暂停前=" + curBefore + " 暂停后=" + Cursor.visible
                    + "  lockState=" + Cursor.lockState + "（期望 前 False / 后 True）");
                // 【P3-8】在暂停里开图鉴：验「暂停面板被收起 -> 关图鉴后恢复」
                if (SessionState.GetInt(K_CODEX, 0) == 1)
                {
                    var panelGo = GameObject.Find("PausePanel");
                    bool beforeActive = panelGo != null && panelGo.activeSelf;
                    var mi = typeof(PauseMenu).GetMethod("OpenCodex",
                        BindingFlags.NonPublic | BindingFlags.Instance);
                    if (mi != null && PauseMenu.instance != null)
                        mi.Invoke(PauseMenu.instance, null);
                    bool afterHide = panelGo != null && !panelGo.activeSelf;
                    bool codexShown = CodexUI.IsShowing;
                    if (CodexUI.instance != null)
                        CodexUI.instance.Hide();
                    bool restored = panelGo != null && panelGo.activeSelf;
                    db.AppendLine("[CODEX] 开图鉴前 暂停面板 active=" + beforeActive + "(期望 True)"
                        + " | 开图鉴后 暂停面板 active=" + (!afterHide) + "(期望 False) CodexIsShowing=" + codexShown + "(期望 True)"
                        + " | 关图鉴后 暂停面板 active=" + restored + "(期望 True)");
                }
                SessionState.SetString("h_pzdump", db.ToString());
                Progress(db.ToString());
            }

            if (splEnemy != null)
            {
                // ★ 每帧把它钉在枪口正前方 8m（地面）：玩家在持续转向，固定不动会脱离弹道
                var wr1 = pl != null ? pl.GetComponentInChildren<WeaponRuntime>(true) : null;
                if (wr1 != null)
                {
                    Vector3 o1 = wr1.transform.position, d1 = wr1.transform.forward;
                    Vector3 p1 = o1 + d1 * 8f; p1.y = 0f;
                    splEnemy.transform.position = p1;
                    Physics.SyncTransforms();
                }
                SessionState.SetInt(K_SPLHP, splEnemy.starth);

                // 每 2 秒：清掉别的敌人 + 打一条诊断（裸射线 / 补偿射线 各命中什么）
                if (Time.time - SessionState.GetFloat("h_spt", -99f) > 2f)
                {
                    SessionState.SetFloat("h_spt", Time.time);
                    foreach (var e in new List<EnemyHealth>(EnemyHealth.All))
                        if (e != null && e != splEnemy) { try { Object.Destroy(e.gameObject); } catch { } }
                    if (wr1 != null)
                    {
                        Vector3 o1 = wr1.transform.position, d1 = wr1.transform.forward;
                        int mk = LayerMask.GetMask("shootable");
                        RaycastHit hh, hh2;
                        bool ok1 = CombatUtil.Hitscan(o1, d1, 60f, mk, out hh);
                        bool ok2 = CombatUtil.HitscanAssist(o1, d1, 60f, mk, out hh2);
                        Progress(string.Format("[SPLIT] t={0:F1} 敌pos={1} hp={2} dead={3} | 原点={4} 方向={5} | 裸={6} 补偿={7} {8}",
                            Time.time, splEnemy.transform.position.ToString("F2"), splEnemy.starth, splEnemy.isdead,
                            o1.ToString("F2"), d1.ToString("F3"),
                            ok1 ? "命中" : "空", ok2 ? "命中" : "空",
                            ok2 ? (hh2.collider != null ? hh2.collider.name : "null") + " y=" + hh2.point.y.ToString("F2") : ""));
                    }
                }
            }

            var all = EnemyHealth.All;
            int alive = 0; float minD = SessionState.GetFloat(K_MIN, 999f), maxC = SessionState.GetFloat(K_MAXC, 0f);
            int offNav = SessionState.GetInt(K_OFFNAV, 0), stuck = SessionState.GetInt(K_STUCK, 0);
            foreach (var e in all)
            {
                if (e == null) continue;
                alive++;
                int id = e.GetInstanceID();
                seen.Add(id);
                if (!firstSeen.ContainsKey(id)) firstSeen[id] = Time.time;
                if (e.isdead) deadSeen.Add(id);
                var p = e.transform.position;
                if (!Finite(p)) { SessionState.SetInt(K_NAH, SessionState.GetInt(K_NAH, 0) + 1); continue; }
                float c = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)); if (c > maxC) maxC = c;
                if (pl != null)
                {
                    float d = Vector3.Distance(p, pl.transform.position); if (d < minD) minD = d;
                    var ag = e.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    // 登场动画期间会主动关 Agent（非异常）⇒ 只统计出生 3s 之后的离网
                    if (ag != null && !ag.isOnNavMesh && !e.isdead && Time.time - firstSeen[id] > 3f) offNav++;   // 排除死亡下沉段
                    if (d > 5f && ag != null && ag.velocity.magnitude < 0.15f)
                    {
                        float acc; stuckAcc.TryGetValue(id, out acc); acc += Time.deltaTime; stuckAcc[id] = acc;
                        if (acc > 2.5f && acc - Time.deltaTime <= 2.5f) stuck++;
                    }
                    else stuckAcc[id] = 0f;
                }
            }
            int maxAlive = SessionState.GetInt(K_MAXALIVE, 0); if (alive > maxAlive) maxAlive = alive;
            int spanCount = seen.Count;
            int kills = deadSeen.Count;

            if (pl != null)
            {
                var ph = pl.GetComponent<PlayerHealth>();
                if (ph != null)
                {
                    int hp = ph.starthealth;
                    if (hp > 0 && hp < SessionState.GetInt(K_MINHP, 999999)) SessionState.SetInt(K_MINHP, hp);
                    int last = SessionState.GetInt(K_LASTHP, -1);
                    if (last > 0 && hp <= 0) SessionState.SetInt(K_DEATHS, SessionState.GetInt(K_DEATHS, 0) + 1);
                    SessionState.SetInt(K_LASTHP, hp);
                }
                var pp = pl.transform.position;
                if (!Finite(pp)) SessionState.SetInt(K_NAH, SessionState.GetInt(K_NAH, 0) + 1);
                float pc = Mathf.Max(Mathf.Abs(pp.x), Mathf.Abs(pp.z)); if (pc > maxC) maxC = pc;
            }
            SessionState.SetFloat(K_MIN, minD); SessionState.SetFloat(K_MAXC, maxC);
            SessionState.SetInt(K_OFFNAV, offNav); SessionState.SetInt(K_STUCK, stuck);
            SessionState.SetInt(K_MAXALIVE, maxAlive); SessionState.SetInt(K_SPAWNS, spanCount); SessionState.SetInt(K_KILLS, kills);
        }
        catch (System.Exception) { }

        if (Time.time >= dur || frames >= maxFrames) Finish(false);
    }

    // ==================== 【v0.2f】贴墙测试 ====================
    /// <summary>把玩家挪到北墙前 3m，全屏找「相机射线打到 Wall」的点，
    /// 再量同一目标点用枪口起算会偏多少像素。旧做法（枪口起算）的误差就是它。</summary>
    /// <summary>
    /// 【P4-6a 2026-10-23】贴墙探针重写：旧版 0 样本（只认准星射线首击是 TMP_Wall，
    /// 一旦先打到地面/掩体就 continue，最后输出「没有射到」）。
    /// 现在三件事一起量：
    ///   ① 新命中射线（相机射线）落点 vs 准星点 —— 应为 0px
    ///   ② 旧实现（枪口朝准星点）落点 vs 准星点 —— 贴墙时的真实误差，>=0
    ///   ③ 反射调用 ComputeShot，核对它返回的就是相机射线（而不是枪口）
    /// 另外记录首击命中的 collider 名字，探针再坏也能看出打到什么。
    /// </summary>
    /// <summary>
    /// 【P4-6a 2026-10-23】贴墙探针重写。旧版 0 样本：只要准星射线第一下不是 TMP_Wall 就 continue，
    /// 最后输出「没有射到」，既不报打到了什么，也永远给不出误差。
    ///
    /// 现在一次量三件事（全用 Raycast，不做平面解析）：
    ///   ① 新实现：ScreenOverride=准星像素 → AimSolver.Solve() → 反射调用 ComputeShot，
    ///      拿真实 origin/dir 再打一次，落点应回到同一个像素（偏差 ~0）
    ///   ② 旧实现：枪口 + 水平 yaw 方向（HIT-GEO 之前的真实做法）打同一点，落点偏多少像素
    ///   ③ 自诊断：每个样本的相机射线首击是谁（TMP_Wall / 地面 / 掩体 / miss）
    /// </summary>
    static void WallTest(GameObject pl)
    {
        var rb = pl.GetComponent<Rigidbody>();
        Vector3 spot = new Vector3(0f, 0.05f, 0f);
        pl.transform.position = spot;
        if (rb != null) { rb.position = spot; rb.velocity = Vector3.zero; }

        Camera cam = Camera.main;
        if (cam == null) { Progress("[WALLTEST] no camera"); return; }

        // 收掉封面，确保相机/玩家处在真实 Playing 状态
        var cov = GameObject.Find("GunbondCover");
        if (cov != null) cov.SetActive(false);
        CoverUI.isOpen = false;
        var um = UpgradeManager.instance;
        if (um != null) { try { um.selectedGun = 2; } catch { } }
        Physics.SyncTransforms();

        Vector3 fwd = cam.transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 C = spot + fwd * 3.2f + Vector3.up * 1.0f;
        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.name = "TMP_Wall";
        wall.transform.position = C;
        wall.transform.rotation = Quaternion.LookRotation(fwd);
        wall.transform.localScale = new Vector3(4f, 1.2f, 0.3f);
        Physics.SyncTransforms();

        var wr = pl.GetComponentInChildren<WeaponRuntime>(true);
        Vector3 muzzle = wr != null ? wr.transform.position : spot + Vector3.up * 1.0f;
        var mi = wr != null ? typeof(WeaponRuntime).GetMethod("ComputeShot",
            BindingFlags.Instance | BindingFlags.NonPublic) : null;

        Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;
        float[] dxs = { -1.3f, 0f, 1.3f };
        float[] dys = { -0.4f, 0f, 0.4f };

        int n = 0, camWall = 0, other = 0, legacyMiss = 0;
        float maxNew = 0f, maxAng = 0f, maxLegacy = 0f;
        string firstOther = "-";

        for (int ix = 0; ix < dxs.Length; ix++)
        {
            for (int iy = 0; iy < dys.Length; iy++)
            {
                Vector3 P = C + right * dxs[ix] + Vector3.up * dys[iy];
                Vector2 sp = cam.WorldToScreenPoint(P);
                Ray cr = cam.ScreenPointToRay(sp);
                n++;

                RaycastHit ch;
                if (Physics.Raycast(cr, out ch, 60f, AimSolver.Mask, QueryTriggerInteraction.Ignore)
                    && ch.collider != null && ch.collider.name == "TMP_Wall") camWall++;
                else
                {
                    other++;
                    if (firstOther == "-")
                        firstOther = ch.collider != null ? ch.collider.name : "miss";
                }

                // ① 新实现：准星像素 -> Solve -> ComputeShot（反射）
                if (mi != null)
                {
                    AimSolver.ScreenOverride = sp;
                    AimSolver.Solve();
                    object[] a = new object[] { Vector3.zero, Vector3.zero, 0f, Vector3.zero };
                    mi.Invoke(wr, a);
                    Vector3 o = (Vector3)a[0];
                    Vector3 d = (Vector3)a[1];
                    float shotAng = Vector3.Angle(d, cr.direction);
                    RaycastHit nh;
                    if (Physics.Raycast(o, d, out nh, 60f, AimSolver.Mask, QueryTriggerInteraction.Ignore))
                        maxNew = Mathf.Max(maxNew,
                            Vector2.Distance(cam.WorldToScreenPoint(nh.point), sp));
                    maxAng = Mathf.Max(maxAng, shotAng);
                }

                // ② 旧实现：枪口 + 水平 yaw
                Vector3 dirOld = AimSolver.HorizontalDir;
                RaycastHit mh;
                if (!Physics.Raycast(muzzle, dirOld, out mh, 60f, AimSolver.Mask, QueryTriggerInteraction.Ignore)
                    || mh.collider == null || mh.collider.name != "TMP_Wall")
                {
                    legacyMiss++;
                }
                else
                {
                    maxLegacy = Mathf.Max(maxLegacy,
                        Vector2.Distance(cam.WorldToScreenPoint(mh.point), sp));
                }
            }
        }

        AimSolver.ScreenOverride = null;
        Object.DestroyImmediate(wall);
        Progress("[WALLTEST] 样本=" + n + "/9 相机射线命中墙=" + camWall + " 其他=" + other + "(" + firstOther + ")"
            + " | 新射线偏差max=" + maxNew.ToString("F1") + "px 方向差=" + maxAng.ToString("F2") + "deg"
            + " | 旧式(枪口+水平yaw)最大偏差=" + maxLegacy.ToString("F0") + "px 脱靶=" + legacyMiss + "/" + n
            + " | cam=" + cam.transform.position.ToString("F1")
            + " muzzle=" + muzzle.ToString("F2"));
    }

    // ==================== 【v0.2f】AIM2 探针 ====================
    static int aim2Samples;
    static float maxRetErr, maxCamErr, maxMuzzleErr, maxYawErr, maxGunErr;
    static float aim2MinYaw = 9999f, aim2MaxYaw = -9999f;

    /// <summary>每 0.2s 采一次：
    ///   1) 准星反算屏幕坐标 vs AimSolver.ScreenPoint -> 准星 UI 是否贴鼠标
    ///   2) 相机射线命中点投影 vs 准星 -> 世界落点是否在准星下
    ///   3) 枪口射线命中点投影 vs 准星 -> 旧做法的误差（用来证明 A 方案的必要性）
    ///   4) 角色 yaw vs AimSolver.Yaw -> 转身是否当帧到位
    ///   5) 枪管方向 vs 水平瞄准 -> 枪是否指对
    /// </summary>
    static void MeasureAim2(GameObject pl)
    {
        if (Time.time - SessionState.GetFloat("h_a2t", -999f) < 0.2f) return;
        SessionState.SetFloat("h_a2t", Time.time);

        Camera cam = Camera.main;
        if (cam == null || !AimSolver.HasSolution) return;
        // 封面还开着时准星故意不显示（IsActuallyPlaying=false），这段不能计入误差
        if (!CrosshairUI.IsVisible) return;

        Vector2 sp = AimSolver.ScreenPoint;
        Vector2 ret = CrosshairUI.ReticlePos;
        float retErr = Vector2.Distance(sp, ret);

        Vector3 camHit = AimSolver.HitPoint;
        Vector2 camScr = cam.WorldToScreenPoint(camHit);
        float camErr = Vector2.Distance(camScr, ret);

        var wr = pl.GetComponentInChildren<WeaponRuntime>(true);
        Vector3 muzzle = wr != null ? wr.transform.position : pl.transform.position;
        Vector3 mDir = camHit - muzzle;
        Vector3 mHit = camHit;
        if (mDir.sqrMagnitude > 1e-6f)
        {
            RaycastHit h;
            if (Physics.Raycast(muzzle, mDir.normalized, out h, 200f, AimSolver.Mask, QueryTriggerInteraction.Ignore))
                mHit = h.point;
        }
        float muzzleErr = Vector2.Distance(cam.WorldToScreenPoint(mHit), ret);

        float yawErr = Mathf.Abs(Mathf.DeltaAngle(pl.transform.eulerAngles.y, AimSolver.Yaw));
        aim2MinYaw = Mathf.Min(aim2MinYaw, AimSolver.Yaw);
        aim2MaxYaw = Mathf.Max(aim2MaxYaw, AimSolver.Yaw);

        float gunErr = -1f;
        var ga = pl.GetComponentInChildren<GunAimAlign>(true);
        if (ga != null)
        {
            Vector3 b = ga.transform.TransformDirection(ga.barrelLocal.normalized);
            b.y = 0f;
            if (b.sqrMagnitude > 1e-6f) gunErr = Vector3.Angle(b.normalized, AimSolver.HorizontalDir);
        }

        aim2Samples++;
        maxRetErr = Mathf.Max(maxRetErr, retErr);
        maxCamErr = Mathf.Max(maxCamErr, camErr);
        maxMuzzleErr = Mathf.Max(maxMuzzleErr, muzzleErr);
        maxYawErr = Mathf.Max(maxYawErr, yawErr);
        if (gunErr >= 0f) maxGunErr = Mathf.Max(maxGunErr, gunErr);

        if (aim2Samples <= 10 || aim2Samples % 10 == 0)
            Progress(string.Format("[AIM2] n={0} sp=({1:F0},{2:F0}) 准星={3:F2}px 相机落点={4:F2}px 枪口射线={5:F2}px yaw={6:F2}° 枪={7:F1}°",
                aim2Samples, sp.x, sp.y, retErr, camErr, muzzleErr, yawErr, gunErr));

        // 【一次性墙边扫描】在整屏 9x5 网格里找「枪口射线 vs 相机射线」落点差最大的一点。
        //   这是 A 方案的直接证据：贴墙时旧做法（枪口起算）会偏多少像素。
        if (aim2Samples == 10)
        {
            float best = 0f; Vector2 bestSp = Vector2.zero;
            for (int ix = 1; ix <= 9; ix++)
            {
                for (int iy = 1; iy <= 5; iy++)
                {
                    Vector2 p = new Vector2(Screen.width * ix / 10f, Screen.height * iy / 6f);
                    Ray cr = cam.ScreenPointToRay(p);
                    RaycastHit ch;
                    if (!Physics.Raycast(cr, out ch, 200f, AimSolver.Mask, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 md = ch.point - muzzle;
                    if (md.sqrMagnitude < 1e-6f) continue;
                    RaycastHit mh;
                    Vector3 wallHit = ch.point;
                    if (Physics.Raycast(muzzle, md.normalized, out mh, 200f, AimSolver.Mask, QueryTriggerInteraction.Ignore))
                        wallHit = mh.point;
                    float d = Vector2.Distance(cam.WorldToScreenPoint(ch.point), cam.WorldToScreenPoint(wallHit));
                    if (d > best) { best = d; bestSp = p; }
                }
            }
            Progress("[AIM2WALL] 全屏扫描：枪口射线 vs 相机射线 最大落点差=" + best.ToString("F1") + "px @ (" + bestSp.x.ToString("F0") + "," + bestSp.y.ToString("F0") + ")");
        }

        if (aim2Samples == 5)
        {
            var ci = CrosshairUI.instance;
            var cv = ci != null ? ci.GetComponentInChildren<Canvas>(true) : null;
            var rt = ci != null ? ci.transform.Find("CrosshairCanvas/Reticle") as RectTransform : null;
            Progress("[AIM2DBG] Screen=" + Screen.width + "x" + Screen.height
                + " canvasPixel=" + (cv != null ? cv.pixelRect.ToString() : "null")
                + " canvasScale=" + (cv != null ? cv.scaleFactor.ToString("F2") : "-")
                + " anchored=" + (rt != null ? rt.anchoredPosition.ToString("F1") : "null")
                + " rootPos=" + (rt != null ? rt.position.ToString("F1") : "null")
                + " ret=" + ret.ToString("F1") + " sp=" + sp.ToString("F1")
                + " visible=" + CrosshairUI.IsVisible
                + " state=" + GameManager.State
                + " cover=" + CoverUI.IsShowing + " gunsel=" + GunSelectUI.IsShowing
                + " pause=" + PauseMenu.isOpen + " buff=" + BuffRuntime.uiOpen);
        }
    }

    // 【P2.5-69c】真的调 WeaponRuntime 的开火（私有 Shoot()），用来验证弹道/枪口/火花
    // 【v0.2gh10 · P5】弱射伤害表：榴弹系 damage=0 必须回落到 explosionDamage，
    //   否则弱射只有 1 点 —— 10 血小怪要 10 发，5 杀出口永远不可达。
    static void GateDamageTick(GameObject pl)
    {
        if (Time.time < 4f || SessionState.GetInt("h_gd", 0) == 1) return;
        SessionState.SetInt("h_gd", 1);
        var wr = pl.GetComponentInChildren<WeaponRuntime>(true);
        if (wr == null) return;
        var gm = GunManager.instance;
        string[] ids = { "AR", "SR", "GL", "GL+BLAST", "GL+FROST" };
        int enemyHp = 10;
        var sb = new System.Text.StringBuilder();
        sb.Append("[DMG] 弱射伤害表（敌人 10 血）");
        foreach (var id in ids)
        {
            if (gm != null) { try { gm.EquipId(id); } catch { } }
            var d = wr.def;
            if (d == null) { sb.Append("\n  " + id + " 装不上"); continue; }
            int calm = wr.ComputeWeakDamage(d, false);
            int fam = wr.ComputeWeakDamage(d, true);
            int need = (enemyHp + fam - 1) / Mathf.Max(1, fam);
            sb.Append("\n  " + id.PadRight(10) + " dmg=" + d.damage + " exp=" + d.explosionDamage
                + " 弱射(平时)=" + calm + " 弱射(枯竭)=" + fam + " 每杀需=" + need + " 发");
        }
        Progress(sb.ToString());
    }

    // 【v0.2gh9 · P4】低料入窗验收：料=1 + 贵枪（一发 1.44）——
    //   旧判据（料==0）在这里永远进不了窗，新判据（付不起）应立即进窗。
    static void GateEntryTick(GameObject pl)
    {
        if (Time.time < 4f) return;
        var wr2 = pl.GetComponentInChildren<WeaponRuntime>(true);
        if (wr2 == null) return;
        if (SessionState.GetInt("h_ge0", 0) == 0)
        {
            SessionState.SetInt("h_ge0", 1);
            var gm = GunManager.instance;
            if (gm != null) { try { gm.EquipId(Env("GB_H_GUN", "GL")); } catch { } }
            MaterialWallet.mat = 1m;
            Progress("[ENTRY] 开始：料=1 枪=" + (wr2.def != null ? wr2.def.id : "null")
                + " 单发耗=" + (wr2.def != null ? wr2.def.ammoCost.ToString("0.##") : "-1")
                + " 期望=2 秒后进枯竭（旧判据永远不进）");
            return;
        }
        MaterialWallet.mat = 1m;   // 钉在 1：还原真机上「料停在 1、弱射不耗料」的死锁现场
        if (Time.time > 13f && SessionState.GetInt("h_ge1", 0) == 0)
        {
            SessionState.SetInt("h_ge1", 1);
            bool on = FamineGuard.instance != null && FamineGuard.instance.IsActive;
            int bu = FamineGuard.instance != null ? FamineGuard.instance.BloodUsesLeft : -1;
            Progress("[ENTRY] t=" + Time.time.ToString("F1") + " mat=" + MaterialWallet.mat
                + " weakNow=" + WeaponRuntime.weakNow + " 枯竭中=" + on + " 换弹剩=" + bu
                + " 判定=" + (on && bu > 0 ? "OK（付不起就进窗，以血换弹可选）" : "!! 不对"));
            return;
        }
        float l2 = SessionState.GetFloat("h_get", -99f);
        if (Time.time - l2 >= 2f)
        {
            SessionState.SetFloat("h_get", Time.time);
            Progress("[ENTRY] t=" + Time.time.ToString("F1") + " mat=" + MaterialWallet.mat
                + " weakNow=" + WeaponRuntime.weakNow
                + " 枯竭中=" + (FamineGuard.instance != null && FamineGuard.instance.IsActive));
        }
    }

    // 【v0.2gh8 · P1】发火门控验收：料恒为 0 + 强制按住开火，
    //   期望「总射 == 弱射」且料不为负 —— 旧版这里会是「总射 >> 弱射，弱射 0」。
    static void GateTick(GameObject pl)
    {
        if (EnvI("GB_H_GATE", 0) == 2) { GateEntryTick(pl); return; }
        if (EnvI("GB_H_GATE", 0) == 3) { GateDamageTick(pl); return; }
        if (Time.time < 4f) return;
        var wr = pl.GetComponentInChildren<WeaponRuntime>(true);
        if (wr == null) return;
        if (SessionState.GetInt("h_gate0", 0) == 0)
        {
            SessionState.SetInt("h_gate0", 1);
            var gm = GunManager.instance;
            if (gm != null) { try { gm.EquipId(Env("GB_H_GUN", "AR")); } catch { } }
            MaterialWallet.mat = 0m;
            InputHub.ForceFireHeld = true;
            Progress("[GATE] 开始：料压 0 + 强制按住开火，枪=" + (wr.def != null ? wr.def.id : "null")
                + " 单发耗=" + (wr.def != null ? wr.def.ammoCost.ToString("0.###") : "-1")
                + " 期望=只出弱射、料不为负");
            return;
        }
        MaterialWallet.mat = 0m;
        if (Time.time > 13f && SessionState.GetInt("h_gate1", 0) == 0)
        {
            SessionState.SetInt("h_gate1", 1);
            InputHub.ForceFireHeld = false;
            int total = WeaponRuntime.ShotsFired, weak = WeaponRuntime.WeakShotsFired;
            bool ok = weak > 0 && total == weak && MaterialWallet.mat >= 0m;
            Progress("[GATE] 结束 t=" + Time.time.ToString("F1") + " 总射=" + total + " 弱射=" + weak
                + " mat=" + MaterialWallet.mat + " 判定=" + (ok ? "OK（0 料只出弱射）" : "!! 不对"));
            return;
        }
        float last = SessionState.GetFloat("h_gatet", -99f);
        if (Time.time - last >= 2f)
        {
            SessionState.SetFloat("h_gatet", Time.time);
            Progress("[GATE] t=" + Time.time.ToString("F1") + " mat=" + MaterialWallet.mat
                + " weakNow=" + WeaponRuntime.weakNow + " 总射=" + WeaponRuntime.ShotsFired
                + " 弱射=" + WeaponRuntime.WeakShotsFired);
        }
    }

    static void FireReal(GameObject pl, float iv)
    {
        if (Time.time - SessionState.GetFloat(K_TGF, -999f) < iv) return;
        SessionState.SetFloat(K_TGF, Time.time);
        // 首次：先装一把枪（无头下没人点 UI，def 会是 null -> Shoot() 直接 NRE）
        if (SessionState.GetInt("h_eq", 0) == 0)
        {
            SessionState.SetInt("h_eq", 1);
            var gm = GunManager.instance;
            if (gm != null) { try { gm.EquipId(Env("GB_H_GUN", "AR")); } catch { }   }
        }
        var wr = pl.GetComponentInChildren<WeaponRuntime>(true);
        if (wr == null) return;
        if (wr.def == null) return;
        var mi = typeof(WeaponRuntime).GetMethod("Shoot", BindingFlags.NonPublic | BindingFlags.Instance);
        if (mi == null) return;
        SessionState.SetInt(K_RF, SessionState.GetInt(K_RF, 0) + 1);
        try { mi.Invoke(wr, null); }
        catch (System.Exception e)
        {
            errCount++;
            if (emsg.Count < 12) emsg.Add("FireReal: " + (e.InnerException != null ? e.InnerException.Message : e.Message));
        }
    }

    // ==================== 【P3-6f B】单发命中率 ====================
    static EnemyHealth hrE;
    static readonly float[] HrDist = { 5f, 10f, 20f };

    static void HrTick(GameObject pl)
    {
        int ph = SessionState.GetInt("h_hrp", 0);
        bool mv = SessionState.GetInt("h_hr2", 0) == 1;
        float spd = SessionState.GetFloat("h_hrv", 4.5f);

        if (ph == 0 && Time.time > 1.5f)
        {
            var cov = GameObject.Find("GunbondCover");
            if (cov != null) cov.SetActive(false);
            CoverUI.isOpen = false;
            var gsu = Object.FindObjectOfType<GunSelectUI>();
            if (gsu != null) { try { gsu.Hide(); } catch { } }
            var um = UpgradeManager.instance;
            if (um != null) { try { um.selectedGun = 0; } catch { } }
            string gid = SessionState.GetString(K_GUNID, "AR");
            var gm = GunManager.instance;
            if (gm != null) { try { gm.EquipId(gid); } catch (System.Exception e) { Progress("[HR] EquipId 失败 " + e.Message); } }
            DebugPanel.GodMode = true;
            SessionState.SetInt("h_hrp", 1);
            Progress("[HR] 开局 gun=" + gid + " 模式=" + (mv ? ("移动 " + spd.ToString("F1") + "m/s") : "静止"));
            return;
        }
        if (ph == 1)
        {
            EnemyHealth cand = null;
            foreach (var e in EnemyHealth.All) { if (e != null && !e.isdead) { cand = e; break; } }
            if (cand == null) return;
            hrE = cand;
            hrE.maxHp = 100000; hrE.starth = 100000;
            var ag = hrE.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (ag != null) ag.enabled = false;
            var emv = hrE.GetComponent<EnemyMovement>(); if (emv != null) emv.enabled = false;
            SessionState.SetInt("h_hrp", 2);
            SessionState.SetInt("h_hrn", 0);
            SessionState.SetFloat("h_hrw", -999f);
            SessionState.SetFloat("h_hrt0", Time.time);
            SessionState.SetFloat("h_hrd0", Time.time);
            Progress("[HR] 目标已就位");
            return;
        }
        if (hrE == null) return;

        foreach (var e in EnemyHealth.All)
            if (e != null && e != hrE && e.gameObject.activeSelf) e.gameObject.SetActive(false);

        int di = SessionState.GetInt("h_hrdi", 0);
        float r = HrDist[di];
        Vector3 c = new Vector3(pl.transform.position.x, hrE.transform.position.y, pl.transform.position.z);
        float ang = mv ? (Time.time - SessionState.GetFloat("h_hrt0", Time.time)) * (spd / Mathf.Max(0.5f, r)) : 0f;
        hrE.transform.position = c + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
        Physics.SyncTransforms();

        var cam = Camera.main;
        if (cam != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(hrE.transform.position + Vector3.up * 0.4f);
            if (sp.z > 0f) AimSolver.ScreenOverride = new Vector2(sp.x, sp.y);
        }
        var wr = pl.GetComponentInChildren<WeaponRuntime>(true);
        if (wr == null || wr.def == null) return;
        int n0 = SessionState.GetInt("h_hrn", 0);
        if (n0 == 0 && Time.time - SessionState.GetFloat("h_hrd0", 0f) < 1.5f) return;
        float iv = CombatUtil.FireInterval(wr.def.fireInterval, CombatUtil.IsFusion(wr.def));
        if (Time.time - SessionState.GetFloat("h_hrw", -999f) < iv * 1.02f) return;
        SessionState.SetFloat("h_hrw", Time.time);

        if (n0 == 0) SessionState.SetInt("h_hrhp0", hrE.starth);
        int hpBefore = hrE.starth;
        AimSolver.Solve();
        var mi = typeof(WeaponRuntime).GetMethod("Shoot", BindingFlags.NonPublic | BindingFlags.Instance);
        if (mi != null) { try { mi.Invoke(wr, null); } catch { } }
        int n = n0 + 1;
        SessionState.SetInt("h_hrn", n);
        if (System.Environment.GetEnvironmentVariable("GB_H_GEO") == "1")
            Progress("[SHOT] d=" + r.ToString("F0") + " #" + n + " dmg=" + (hpBefore - hrE.starth)
                + " hitpt=" + (AimSolver.HasSolution ? AimSolver.HitPoint.ToString("F2") : "none"));

        if (n >= 15)
        {
            int dmg = SessionState.GetInt("h_hrhp0", 100000) - hrE.starth;
            float exp = wr.def.damage > 0f ? wr.def.damage : wr.def.explosionDamage;
            int hits = exp > 0f ? Mathf.Clamp(Mathf.RoundToInt(dmg / exp), 0, n) : 0;
            string line = "[HR] " + wr.def.id + "  d=" + r.ToString("F0") + "m  "
                + (mv ? ("移动 " + spd.ToString("F1") + "m/s") : "静止")
                + "  发=" + n + "  伤害=" + dmg + "  命中≈" + hits + "  (" + (100 * hits / n) + "%)";
            Progress(line);
            SessionState.SetString("h_hrs", SessionState.GetString("h_hrs", "") + line + "\n");
            di++;
            SessionState.SetInt("h_hrn", 0);
            SessionState.SetFloat("h_hrt0", Time.time);
            SessionState.SetFloat("h_hrd0", Time.time);
            if (di >= HrDist.Length)
            {
                SessionState.SetInt("h_hrp", 4);
                Progress("[HR] 全部完成");
                Finish(false);
                return;
            }
            SessionState.SetInt("h_hrdi", di);
        }
    }
    // ==================== 【P3-6f A/B】枪械对比 ====================
    static void AbTick(GameObject pl)
    {
        if (SessionState.GetInt("h_hr", 0) == 1) { HrTick(pl); return; }
        // 1) 开局：收封面/选枪面板，装上指定枪
        if (SessionState.GetInt(K_ABC, 0) == 0 && Time.time > 1.5f)
        {
            SessionState.SetInt(K_ABC, 1);
            var cov = GameObject.Find("GunbondCover");
            if (cov != null) cov.SetActive(false);
            CoverUI.isOpen = false;
            var gsu = Object.FindObjectOfType<GunSelectUI>();
            if (gsu != null) { try { gsu.Hide(); } catch { } }
            var um = UpgradeManager.instance;
            if (um != null) { try { um.selectedGun = 0; } catch { } }
            string gid = SessionState.GetString(K_GUNID, "");
            var gm = GunManager.instance;
            if (gm != null && !string.IsNullOrEmpty(gid))
            {
                try { gm.EquipId(gid); }
                catch (System.Exception e) { Progress("[AB] EquipId 失败 " + gid + " : " + e.Message); }
            }
            var wr0 = pl.GetComponentInChildren<WeaponRuntime>(true);
            Progress("[AB] 开局 gun=" + gid
                + "  def=" + (wr0 != null && wr0.def != null ? wr0.def.id : "null")
                + "  dmg=" + (wr0 != null && wr0.def != null ? wr0.def.damage.ToString("F1") : "?")
                + "  iv=" + (wr0 != null && wr0.def != null ? wr0.def.fireInterval.ToString("F2") : "?")
                + "  mat=" + (long)MaterialWallet.mat
                + "  tier=" + (LevelDirector.instance != null ? LevelDirector.instance.difficultyTier : -1));
        }

        var wr = pl.GetComponentInChildren<WeaponRuntime>(true);
        if (wr == null || wr.def == null) return;

        // 2) 自动瞄准：把准星屏幕点设到最近敌人
        EnemyHealth best = null; float bd = 80f;
        foreach (var e in EnemyHealth.All)
        {
            if (e == null) continue;
            float d = Vector3.Distance(e.transform.position, pl.transform.position);
            if (d < bd) { bd = d; best = e; }
        }
        var cam = Camera.main;
        if (best != null && cam != null)
        {
            Vector3 sp = cam.WorldToScreenPoint(best.transform.position + Vector3.up * 0.5f);
            if (sp.z > 0f) AimSolver.ScreenOverride = new Vector2(sp.x, sp.y);
        }

        // 3) 走位：追到 9m 就停（所有枪同一套，保证 A/B 公平）
        var rb = pl.GetComponent<Rigidbody>();
        Vector3 pp = rb != null ? rb.position : pl.transform.position;
        if (best != null)
        {
            Vector3 ep = new Vector3(best.transform.position.x, pp.y, best.transform.position.z);
            Vector3 dirv = (ep - pp);
            if (dirv.sqrMagnitude > 1e-4f) dirv.Normalize();
            // ??????????<7m ?????????????
            Vector3 want = bd > 12f ? dirv : (bd < 7f ? -dirv : Vector3.zero);
            if (want.sqrMagnitude > 1e-4f)
            {
                Vector3 step = pp + want * 4.8f * Time.deltaTime;
                if (rb != null) rb.MovePosition(step); else pl.transform.position = step;
            }
        }

        // 4) 真实开火：按武器真实射速（融合件吃 CombatUtil.fusionFireRateMul）
        float ivEff = CombatUtil.FireInterval(wr.def.fireInterval, CombatUtil.IsFusion(wr.def));
        int dn = SessionState.GetInt("h_abdn", 0);
        if (dn < 4 && best != null && cam != null)
        {
            SessionState.SetInt("h_abdn", dn + 1);
            Progress("[ABDIAG] Screen=" + Screen.width + "x" + Screen.height
                + " cam.px=" + cam.pixelWidth + "x" + cam.pixelHeight
                + " ov=" + (AimSolver.ScreenOverride.HasValue ? AimSolver.ScreenOverride.Value.ToString("F0") : "null")
                + " yaw=" + AimSolver.Yaw.ToString("F1")
                + " hit=" + AimSolver.HitPoint.ToString("F2")
                + " enemy=" + best.transform.position.ToString("F2")
                + " dist=" + bd.ToString("F2"));
        }
        if (Time.time - SessionState.GetFloat(K_ABF, -999f) < ivEff * 1.02f) return;
        SessionState.SetFloat(K_ABF, Time.time);
        var mi = typeof(WeaponRuntime).GetMethod("Shoot", BindingFlags.NonPublic | BindingFlags.Instance);
        if (mi == null) return;
        SessionState.SetInt(K_RF, SessionState.GetInt(K_RF, 0) + 1);
        try { mi.Invoke(wr, null); } catch { }
    }

    // ==================== 机器人 ====================
    static void Bot(GameObject pl, float shotIv, float wpIv)
    {
        var rb = pl.GetComponent<Rigidbody>();
        int hold = SessionState.GetInt(K_HOLD, 0);
        float spd = SessionState.GetFloat(K_WPSPD, 4.5f);
        if (Time.time - SessionState.GetFloat(K_TWP, -999f) > wpIv)
        {
            SessionState.SetFloat(K_TWP, Time.time);
            if (hold == 0) { hold = 1; SessionState.SetInt(K_HOLD, 1); SessionState.SetInt(K_WPS, SessionState.GetInt(K_WPS, 0) + 1); }
            else
            {
                hold = 0; SessionState.SetInt(K_HOLD, 0);
                SessionState.SetFloat(K_WPX, Random.Range(-32f, 32f));
                SessionState.SetFloat(K_WPZ, Random.Range(-32f, 32f));
            }
        }
        if (hold == 0)   // 站桩那一段：敌人能追上来打（测接战 / 扣血 / 死亡）
        {
            var wp = new Vector3(SessionState.GetFloat(K_WPX, 0f), pl.transform.position.y, SessionState.GetFloat(K_WPZ, 0f));
            var cur = rb != null ? rb.position : pl.transform.position;
            var next = Vector3.MoveTowards(cur, wp, spd * Time.deltaTime);
            if (rb != null) rb.MovePosition(next); else pl.transform.position = next;
        }

        if (SessionState.GetInt("h_tdps", 1) == 1 && Time.time - SessionState.GetFloat(K_TSH, -999f) > shotIv)
        {
            SessionState.SetFloat(K_TSH, Time.time);
            EnemyHealth best = null; float bd = 40f;
            foreach (var e in EnemyHealth.All)
            {
                if (e == null) continue;
                float d = Vector3.Distance(e.transform.position, pl.transform.position);
                if (d < bd) { bd = d; best = e; }
            }
            if (best != null)
            {
                best.takedamage(14, best.transform.position + Vector3.up * 0.5f, 0f);
                SessionState.SetInt(K_SHT, SessionState.GetInt(K_SHT, 0) + 1);
            }
        }
    }


    /// <summary>【P4-2 · B4】正面盾自证：找一只盾兵，从正面/背面各打 5。
    ///   正面期望 2（5 - round(5*0.6)），背面期望 5；打完还原 HP，不污染本局。
    ///   为什么不用真子弹测：无头下 AImSolver 的屏幕点经常在屏外，真开火常常 0 击杀，
    ///   这个判定必须确定性。</summary>
    static void B4ShieldProbe()
    {
        if (SessionState.GetInt("h_b4probe", 0) != 1) return;
        if (SessionState.GetInt("h_b4done", 0) == 1) return;
        if (Time.time < 10f) return;

        EnemyHealth target = null;
        var all = Object.FindObjectsOfType<EnemyHealth>();
        for (int i = 0; i < all.Length; i++)
        {
            EnemyHealth e = all[i];
            if (e != null && !e.isdead && e.frontShield && e.starth >= 10) { target = e; break; }
        }
        if (target == null) return;

        SessionState.SetInt("h_b4done", 1);

        int hp0 = target.starth;
        Vector3 fwd = target.transform.forward;
        // 预热：中心命中（dir≈0，不受盾影响）——先吃掉 firstHitReduce，再量前后差
        target.takedamage(1, target.transform.position, 0f);
        int warm = hp0 - target.starth;

        int hp1 = target.starth;
        target.takedamage(5, target.transform.position + fwd * 0.8f + Vector3.up * 0.3f, 0f);
        int front = hp1 - target.starth;

        int hp2 = target.starth;
        target.takedamage(5, target.transform.position - fwd * 0.8f + Vector3.up * 0.3f, 0f);
        int back = hp2 - target.starth;

        // 【2026-10-27】盾参数从 70°/60% 收到 60°/45% 后，期望值跟着变：
        //   正面 = 5 - max(1, round(5 × reduction))；背面不受影响始终 5。
        int expectFront = 5 - Mathf.Max(1, Mathf.RoundToInt(5f * target.frontShieldReduction));
        bool ok = front == expectFront && back == 5;
        Debug.Log("[B4PROBE] " + (ok ? "PASS" : "FAIL") + " 盾兵=" + target.name
            + " 预热=" + warm + " 正面=" + front + "(期望" + expectFront + ") 背面=" + back + "(期望5)"
            + " 弧=±" + target.frontShieldArc.ToString("F0") + "° 减伤=" + target.frontShieldReduction.ToString("F2")
            + " 盾累计=" + target.shieldBlockedCount + " 次");

        if (!target.isdead) target.starth = hp0;   // 还原
    }

    /// <summary>【P4-2 · B5】巨像单挑探针：清场后只在玩家前方 11m 生成 1 只 Golem，
    ///   专门验“冲锋能不能真的逼近/撞到”，因为满场 80+ 只时推挤会把冲锋卡死（日志只能看到速度，看不到位移）。</summary>
    static void B5BehemothProbe()
    {
        if (SessionState.GetInt("h_b5probe", 0) != 1) return;
        if (SessionState.GetInt("h_b5done", 0) == 1) return;
        if (Time.time < 8f) return;

        GameObject pl = GameObject.FindGameObjectWithTag("Player");
        if (pl == null) return;
        SessionState.SetInt("h_b5done", 1);

        // 清场：只留这一只，避免人群推挤干扰
        var all = Object.FindObjectsOfType<EnemyHealth>();
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null) Object.Destroy(all[i].gameObject);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/Enemies/Enemy_Big_SkeletonGolem.prefab");
        if (prefab == null)
        {
            Debug.Log("[B5PROBE] FAIL 找不到 Golem prefab");
            return;
        }

        Vector3 dir = pl.transform.forward; dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
        dir.Normalize();
        Vector3 pos = pl.transform.position + dir * 11f;
        UnityEngine.AI.NavMeshHit hit;
        if (UnityEngine.AI.NavMesh.SamplePosition(pos, out hit, 5f, UnityEngine.AI.NavMesh.AllAreas))
            pos = hit.position;
        if (pos.y < 0f) pos.y = 0f;

        var go = Object.Instantiate(prefab, pos, Quaternion.LookRotation(-dir));
        go.name = "B5Probe_Golem";
        Debug.Log("[B5PROBE] 生成 " + go.name + " at " + pos.ToString("F1")
            + " 玩家距=" + Vector3.Distance(pos, pl.transform.position).ToString("F1")
            + " role=" + (go.GetComponent<EnemyRoleTag>() != null ? go.GetComponent<EnemyRoleTag>().role.ToString() : "无tag"));
    }

    /// <summary>【P4-2 · B6】守卫长阶段探针：每 2s 把场上未过半血的守卫长压到 ~45%，逼它进阶段2。
    ///   目的：阶段机制不依赖"机器人恰好把 420 血打完"（无头下它常去点更近的小怪）。</summary>
    static void B6CaptainProbe()
    {
        if (SessionState.GetInt("h_b6probe", 0) != 1) return;
        if (Time.time < 12f) return;
        if (Time.time - SessionState.GetFloat("h_b6t", -99f) < 2f) return;
        SessionState.SetFloat("h_b6t", Time.time);
        var caps = Object.FindObjectsOfType<EnemyCaptain>();
        for (int i = 0; i < caps.Length; i++)
        {
            var c = caps[i];
            if (c == null) continue;
            var hp = c.GetComponent<EnemyHealth>();
            if (hp == null || hp.isdead || hp.HpRatio <= 0.5f) continue;
            int dmg = Mathf.CeilToInt(hp.starth * 0.55f);
            hp.takedamage(dmg, hp.transform.position, 0f, true);
            Progress("[B6PROBE] 压血 守卫长 变体=" + c.variant + " 伤害=" + dmg);
        }
    }
    /// <summary>【P4-3】Boss 三阶段探针：每 2s 把 Boss 血量压 20%，直到进到阶段3。
    ///   无头机器人往往打不到 720 血（或先被护卫耗死），阶段机不能靠它自然触发。</summary>
    static void BossPhaseProbe()
    {
        if (SessionState.GetInt("h_bossprobe", 0) != 1) return;
        if (Time.time - SessionState.GetFloat("h_bpt", -99f) < 2f) return;
        SessionState.SetFloat("h_bpt", Time.time);
        var bs = Object.FindObjectsOfType<BossPhase>();
        for (int i = 0; i < bs.Length; i++)
        {
            var b = bs[i];
            if (b == null) continue;
            var hp = b.GetComponent<EnemyHealth>();
            if (hp == null || hp.isdead) continue;
            if (b.phase >= 3)
            {
                if (SessionState.GetInt("h_bpm", 0) == 0)
                {
                    SessionState.SetInt("h_bpm", 1);
                    int before = hp.starth;
                    hp.takedamage(10, hp.transform.position, 0f, true);
                    int delta = before - hp.starth;
                    Progress("[BOSSPROBE] 处决窗口验伤 10 -> " + delta + "（期望 10*2-骨甲3 = 17）");
                    if (EnvI("GB_H_BOSSEXEC", 0) == 1)
                    {
                        hp.takedamage(hp.starth + 5, hp.transform.position, 0f, true);
                        Progress("[BOSSPROBE] 处决窗口内击杀");
                    }
                }
                continue;
            }
            int dmg = Mathf.CeilToInt(hp.maxHp * 0.2f);
            hp.takedamage(dmg, hp.transform.position, 0f, true);
            Progress("[BOSSPROBE] 压血 " + dmg + " -> hp=" + hp.starth + "/" + hp.maxHp + " 阶段=" + b.phase);
        }
    }
    /// <summary>【P4-3·3a】首领血条几何自检：等条真正显示后打一次锚点（无头截不到 Overlay UI）。</summary>
    static void BossBarDumpTick()
    {
        if (EnvI("GB_H_BOSSDUMP", 0) != 1) return;
        if (SessionState.GetInt("h_bdm", 0) == 1) return;
        if (Time.time < 55f) return;
        if (LevelDirector.instance == null) return;
        string s = LevelDirector.instance.BossBarDump();
        if (s == "no bar" || !s.Contains("barActive=True")) return;
        SessionState.SetInt("h_bdm", 1);
        Progress("[BOSSDump] " + s);
    }
    // ==================== 收尾 ====================
    static void Finish(bool timeout)
    {
        var sb = new StringBuilder();
        int frames = SessionState.GetInt(K_FR, 0);
        sb.AppendLine("== GUNBOND 自动试玩 harness ==");
        sb.AppendLine("tag=" + SessionState.GetString(K_TAG, "run") + "  超时中断=" + timeout + "  游戏帧=" + frames
            + "  Time.time=" + Time.time.ToString("F2") + "s");
        sb.AppendLine("参数: dur=" + SessionState.GetFloat(K_DUR, 0f) + " bot=" + SessionState.GetInt(K_BOT, 0)
            + " seed=" + SessionState.GetInt(K_SEED, 0) + " shotIv=" + SessionState.GetFloat(K_SHOT, 0f)
            + " wpIv=" + SessionState.GetFloat(K_WPI, 0f) + " spd=" + SessionState.GetFloat(K_WPSPD, 0f));
        sb.AppendLine();
        sb.AppendLine("[敌人] 同时存活峰值 = " + SessionState.GetInt(K_MAXALIVE, 0)
            + "   累计出现过 = " + SessionState.GetInt(K_SPAWNS, 0) + "   击杀 = " + SessionState.GetInt(K_KILLS, 0));
        float mn = SessionState.GetFloat(K_MIN, 999f);
        sb.AppendLine("[接近] 敌人离玩家最近 = " + (mn < 900f ? mn.ToString("F2") + " m" : "无接触"));
        sb.AppendLine("[玩家] 最低血量 = " + SessionState.GetInt(K_MINHP, 999999) + "   死亡次数 = " + SessionState.GetInt(K_DEATHS, 0));
        sb.AppendLine("[机器人] 开枪 = " + SessionState.GetInt(K_SHT, 0) + " 次   巡游/站桩切换 = " + SessionState.GetInt(K_WPS, 0) + " 次");
        sb.AppendLine("[边界] 最大 |coord| = " + SessionState.GetFloat(K_MAXC, 0f).ToString("F2") + " m（墙在 40.0）");
        sb.AppendLine("[寻路] Agent 离网采样(出生3s后) = " + SessionState.GetInt(K_OFFNAV, 0) + "   卡死>2.5s 累计 = " + SessionState.GetInt(K_STUCK, 0));
        sb.AppendLine("[健全] NaN/Inf 位置采样 = " + SessionState.GetInt(K_NAH, 0) + "   Console Error/Exception = " + errCount);
        sb.AppendLine("[盾] 正面挡下 " + EnemyHealth.TotalFrontBlocks + " 次 · 共减伤 " + EnemyHealth.TotalFrontAbsorbed
            + "（均 " + (EnemyHealth.TotalFrontBlocks > 0 ? ((float)EnemyHealth.TotalFrontAbsorbed / EnemyHealth.TotalFrontBlocks).ToString("F2") : "0") + "/次）");
        sb.AppendLine("[巨像] 冲锋 " + EnemyBehemothAI.Charges + " 次 · 震荡 " + EnemyBehemothAI.Slams
            + " 次 · 震荡命中 " + EnemyBehemothAI.SlamHits + " 次 · 冲撞击退 " + EnemyBehemothAI.ChargeKnockbacks
            + " 次 · 震荡击退 " + EnemyBehemothAI.SlamKnockbacks + " 次");
        sb.AppendLine("[精英] 出场 " + EnemyElite.Spawned + " 只 · 守卫长 " + EnemyCaptain.Spawned
            + " 只 · 阶段2 " + EnemyCaptain.Phased + " 次");
        sb.AppendLine("[Boss] 登场 " + BossPhase.Spawned + " 只 · 阶段2 " + BossPhase.Reached2 + " 次 · 阶段3 " + BossPhase.Reached3
            + " 次 · 处决窗口 " + BossPhase.Executions + " 次 · 处决击杀 " + BossPhase.ExecuteKills + " 次");

        // 【R3】性能汇总：平均 / p95 / 最大帧时间 + GC 峰值
        if (SessionState.GetInt(K_PERF, 0) == 1 && perfDt.Count > 0)
        {
            var arr = new List<float>(perfDt); arr.Sort();
            // 载入/切场景会有一次 >0.5s 的 hitch，平均会被它拉低，单独统计
            var clean = new List<float>();
            int hitch = 0;
            for (int i = 0; i < arr.Count; i++) { if (arr[i] > 0.5f) hitch++; else clean.Add(arr[i]); }
            float sum = 0f;
            for (int i = 0; i < clean.Count; i++) sum += clean[i];
            float avg = clean.Count > 0 ? sum / clean.Count : 0f;
            int pi = Mathf.Clamp(Mathf.RoundToInt(clean.Count * 0.95f) - 1, 0, Mathf.Max(0, clean.Count - 1));
            float p95 = clean.Count > 0 ? clean[pi] : 0f;
            sb.AppendLine("[PERF] 采样=" + arr.Count + " 帧（hitch>0.5s=" + hitch + "）  平均="
                + (avg * 1000f).ToString("F2") + "ms（" + (avg > 0f ? (1f / avg).ToString("F1") : "?")
                + " fps）  p95=" + (p95 * 1000f).ToString("F2") + "ms  max=" + (arr[arr.Count - 1] * 1000f).ToString("F2")
                + "ms  GC 起始=" + (perfGc0 / 1048576f).ToString("F1") + "MB 峰值=" + (perfPeak / 1048576f).ToString("F1") + "MB");
        }
        if (SessionState.GetInt("h_hr", 0) == 1)
            sb.AppendLine("---- 单发命中率 ----\n" + SessionState.GetString("h_hrs", "(无结果)"));
        if (SessionState.GetInt(K_AB, 0) == 1)
        {
            var wrf = (GameObject.FindGameObjectWithTag("Player") != null)
                ? GameObject.FindGameObjectWithTag("Player").GetComponentInChildren<WeaponRuntime>(true) : null;
            sb.AppendLine("[AB] gun=" + SessionState.GetString(K_GUNID, "")
                + "  def=" + (wrf != null && wrf.def != null ? wrf.def.id : "null")
                + "  result=" + (abResult == "" ? "(超时未结束)" : abResult)
                + "  ShotsFired=" + WeaponRuntime.ShotsFired
                + "  mat=" + (long)MaterialWallet.mat
                + "  帧=" + frames);
        }
        if (SessionState.GetInt(K_AIM2, 0) == 1)
            sb.AppendLine("[AIM2] 样本=" + aim2Samples
                + "  准星-鼠标 max=" + maxRetErr.ToString("F2") + "px"
                + "  相机落点-准星 max=" + maxCamErr.ToString("F2") + "px"
                + "  枪口射线-准星 max=" + maxMuzzleErr.ToString("F2") + "px"
                + "  转身 yaw max=" + maxYawErr.ToString("F2") + "°"
                + "  yaw范围=" + (aim2MaxYaw - aim2MinYaw).ToString("F1") + "°"
                + "  枪管 max=" + maxGunErr.ToString("F1") + "°");
        if (SessionState.GetInt("h_aum", 0) == 1)
            sb.AppendLine(SessionState.GetString("h_auddump", "(无 audio dump)"));

        if (SessionState.GetInt("h_dmgm", 0) == 1)
            sb.AppendLine(SessionState.GetString("h_dmgdump", "(无 dmg dump)"));

        if (SessionState.GetInt("h_ohm", 0) == 1)
            sb.AppendLine(SessionState.GetString("h_ohdump", "(无超血 dump)"));
        if (SessionState.GetInt("h_elem", 0) == 1)
            sb.AppendLine(SessionState.GetString("h_elemdump", "(无象 dump)"));
        if (SessionState.GetInt("h_ecard", 0) == 1)
            sb.AppendLine(SessionState.GetString("h_ecarddump", "(无象卡 dump)"));
        {
            float bmx = SessionState.GetFloat("h_bossmx", 0f);
            float ldMul = (LevelDirector.instance != null) ? LevelDirector.instance.bossSpeedMul : -1f;
            // ★ 首领是 clone：clone 分支会把难度乘区约掉 ⇒ 有效速度 = 3.2 x bossSpeedMul
            float exp = 3.2f * Mathf.Max(0f, ldMul);
            sb.AppendLine("[P3-14] 首领 nav.speed 峰值 = " + bmx.ToString("F2")
                + "  期望 ≈ 3.2 x bossSpeedMul " + ldMul.ToString("F2") + " = " + exp.ToString("F2")
                + "（clone 会约掉难度乘区 " + EnemyMovement.difficultySpeedMul.ToString("F3") + "）"
                + "  玩家 4.8");
        }

        if (SessionState.GetInt("h_bufm", 0) == 1)
            sb.AppendLine(SessionState.GetString("h_buffdump", "(无 buff dump)"));

        if (SessionState.GetInt("h_uim", 0) == 1)
            sb.AppendLine(SessionState.GetString("h_coverdump", "(无封面 dump)"));
        if (SessionState.GetInt(K_PAUSE, 0) == 1)
            sb.AppendLine(SessionState.GetString("h_pzdump", "(无 dump)"));

        if (SessionState.GetInt("h_lvm", 0) >= 1)
        {
            LevelDirector ld = LevelDirector.instance;
            sb.AppendLine("[LEVEL] 导演 instance=" + (ld != null) + "  结算面板 isOpen=" + ResultScreenUI.isOpen);
            if (ld != null)
                sb.AppendLine("[LEVEL] 【P3-10】难度档 = " + ld.difficultyTier + "(" + LevelDirector.TierName(ld.difficultyTier)
                    + ")  敌人移速乘区 = " + EnemyMovement.difficultySpeedMul.ToString("F2")
                    + "  波间准备 = " + ld.prepareTime.ToString("F2") + "s"
                    + "  waveTimeout = " + ld.waveTimeout.ToString("F1")
                    + "  强化次数 = " + BuffRuntime.offersGiven);
                // 【P3-12】关卡递进 + 扩容：结构化断言（关数 / 每关波数 / 总怪量 / 密度参数）
                {
                    int lc = ld.LevelCount();
                    int[] per = new int[lc + 1];
                    for (int i = 0; i < ld.waves.Length; i++)
                    {
                        int lv = ld.waves[i].level;
                        if (lv >= 1 && lv <= lc) per[lv]++;
                    }
                    string pl = "";
                    for (int l = 1; l <= lc; l++) pl += (l > 1 ? "/" : "") + per[l];
                    sb.AppendLine("[P3-12] 关数=" + lc + " 波数=" + ld.waves.Length + " 每关波数=" + pl
                        + " 总怪量=" + ld.TotalEnemies()
                        + " 关1怪量=" + LevelChunk(ld, 1) + " 关2怪量=" + LevelChunk(ld, 2) + " 关3怪量=" + LevelChunk(ld, 3));
                    sb.AppendLine("[P3-12] 密度参数 betweenSpawn=" + ld.betweenSpawn.ToString("F2")
                        + " betweenWaveGap=" + ld.betweenWaveGap.ToString("F2")
                        + " supplyPerEnemy=" + ld.supplyPerEnemy.ToString("F2")
                        + " levelSpeedStep=" + ld.levelSpeedStep.ToString("F2")
                        + " 首领护卫=" + (ld.bossEscortFast + ld.bossEscortTank)
                        + " fusionFireRateMul=" + CombatUtil.fusionFireRateMul.ToString("F2")
                        + " 最终敌人乘区=" + EnemyMovement.difficultySpeedMul.ToString("F3")
                        + " 当前关=" + (ld.waves.Length > 0 ? ld.waves[System.Math.Min(ld.waves.Length - 1, 0)].level : -1));
                    int pc = 0;
                    foreach (var ln in ld.trace) if (ln.Contains("关间休整（第")) pc++;
                    sb.AppendLine("[P3-12] 关间面板出现次数=" + pc + "（期望 = 关数 3；波间不应出现）");
                }
            if (ld != null)
            {
                sb.AppendLine("[LEVEL] 当前阶段 = " + ld.CurrentPhase);
                sb.AppendLine("[LEVEL] 全过程：");
                foreach (var l in ld.trace) sb.AppendLine("    " + l);
            }
            sb.AppendLine("[LEVEL] 场上敌人导航状态（最多 12）：");
            int ci = 0;
            foreach (var e in EnemyHealth.All)
            {
                if (e == null || ci >= 12) continue;
                var ag = e.GetComponent<UnityEngine.AI.NavMeshAgent>();
                sb.AppendLine("[LEVEL]   #" + ci + " kind=" + e.kind
                    + " scale=" + e.transform.localScale.x.ToString("F2")
                    + " isdead=" + e.isdead
                    + (ag != null ? (" agent.enabled=" + ag.enabled + " onMesh=" + ag.isOnNavMesh + " r=" + ag.radius.ToString("F2") + " h=" + ag.height.ToString("F2") + " spd=" + ag.speed.ToString("F2")) : " agent=null")
                    + " pos=" + e.transform.position.ToString("F1"));
                ci++;
            }
            GameObject card = GameObject.Find("ResultCard");
            if (card != null) sb.AppendLine(DumpPanel("ResultCard"));
            sb.AppendLine("[LEVEL] 阵亡后是否仍在同一场景（Time.time=" + Time.time.ToString("F1")
                + "s，>12s 说明没有在 2s 后自动重载）= " + (Time.time > 12f));
        }

        if (SessionState.GetInt(K_SPL, 0) == 1)
        {


            int hp0 = SessionState.GetInt(K_SPLHP0, -1);
            int hpm = SessionState.GetInt(K_SPLMAX, -1);
            int hp  = SessionState.GetInt(K_SPLHP, -1);
            bool splDead = splEnemy != null && splEnemy.isdead;
            int rf  = SessionState.GetInt(K_RF, 0);
            string verdict = (hp <= 0 || splDead)
                ? "【被打死了 -> 低位补偿生效】"
                : (hp0 >= 0 && hp < hp0 ? "【掉血 -> 低位补偿生效】" : "!! 一点血没掉（补偿没生效）");
            sb.AppendLine("[分裂怪·低位补偿] 放置=" + (SessionState.GetInt(K_SPLID, 0) != 0)
                + "  真实开火=" + rf + " 次  体型=x0.5  初期 hp=" + hp0 + "/" + hpm
                + "  结束 hp=" + hp + "  isdead=" + splDead + "  " + verdict);
        }

        if (SessionState.GetInt(K_FAMINE, 0) > 0)
        {
            FamineGuard fg = FamineGuard.instance;
            sb.AppendLine("[FAMINE] 模式=" + SessionState.GetInt(K_FAMINE, 0)
                + "  组件=" + (fg != null) + "  当前 IsActive=" + (fg != null && fg.IsActive)
                + "  isFamine=" + FamineGuard.isFamine
                + "  保底射击=" + SessionState.GetInt(K_FMW, 0) + " 次"
                + "  mat=" + (long)MaterialWallet.mat
                + "  结算屏 isOpen=" + ResultScreenUI.isOpen);
            if (fg != null)
            {
                sb.AppendLine("[FAMINE] 记录：");
                foreach (var l in fg.trace) sb.AppendLine("    " + l);
            }
            GameObject rcard = GameObject.Find("ResultCard");
            if (rcard != null) sb.AppendLine(DumpPanel("ResultCard"));
        }

        int e0 = SessionState.GetInt(K_ESC0, 0), e1 = EscLines();
        sb.AppendLine("[出界] escape_log " + e0 + " → " + e1 + "（新增 " + (e1 - e0) + "，应为 0）");
        sb.AppendLine();
        sb.AppendLine("---- 开场侦察 ----");
        foreach (var l in SessionState.GetString(K_NOTES, "").Split('\n')) sb.AppendLine("  " + l);
        sb.AppendLine();
        sb.AppendLine("---- 运行期 Error/Exception 样本（最多 12 条）----");
        if (emsg.Count == 0) sb.AppendLine("  （无）");
        foreach (var m in emsg) sb.AppendLine("  " + m);

        string txt = Path.Combine(OutDir, "harness_" + SessionState.GetString(K_TAG, "run") + ".txt");
        File.WriteAllText(txt, sb.ToString(), new UTF8Encoding(false));
        Progress(sb.ToString());
        SessionState.SetInt(K_ARM, 0);
        Kill();
    }

    /// <summary>【P2.5-78】面板直接子物体 vs 该面板矩形，找越界元素（世界坐标，避免坐标系混用）。</summary>
    static string DumpPanel(string name)
    {
        var go = GameObject.Find(name);
        if (go == null) return "[UI] !! 找不到 " + name;
        var prt = go.GetComponent<RectTransform>();
        if (prt == null) return "[UI] " + name + " 没有 RectTransform";
        var pc = new Vector3[4]; prt.GetWorldCorners(pc);
        float pBy = pc[0].y, pTy = pc[2].y;
        var db = new StringBuilder();
        db.AppendLine("[UI] " + name + " size=" + prt.sizeDelta.ToString("F0")
            + " world 底=" + pBy.ToString("F1") + " 顶=" + pTy.ToString("F1"));
        int outside = 0;
        foreach (Transform ch in go.transform)
        {
            var rt = ch as RectTransform;
            if (rt == null) continue;
            var w = new Vector3[4]; rt.GetWorldCorners(w);
            float by = w[0].y, ty = w[2].y;
            bool under = by < pBy - 0.01f, over = ty > pTy + 0.01f;
            if (under || over) outside++;
            db.AppendLine(string.Format("[UI]   {0,-16} 底={1,7:F1}(距底{2,7:F1}) 顶={3,7:F1}(距顶{4,7:F1}) {5}",
                ch.name, by, by - pBy, ty, pTy - ty, under ? "!! 下出界" : (over ? "!! 上出界" : "OK")));
        }
        db.AppendLine("[UI] " + name + " 出界元素数 = " + outside);
        return db.ToString();
    }

    static bool Finite(Vector3 v) { return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z)); }
    // 【P3-14c】顶部 HUD 重叠探针：用 Text.preferredWidth/Height 的真实字形框，而不是 Rect。
    static string DumpTopHud()
    {
        var sb = new StringBuilder();
        Canvas main = UiScaler.Main();
        if (main == null) return "[TOPHUD] !! 主画布 null";
        var mainRt = main.transform as RectTransform;
        sb.AppendLine("[TOPHUD] 屏=" + Screen.width + "x" + Screen.height
            + " 画布=" + (mainRt != null ? mainRt.rect.size.ToString("F0") : "?"));

        Canvas.ForceUpdateCanvases();
        RectTransform rootRt = main.transform as RectTransform;
        if (rootRt == null) return "[TOPHUD] !! 主画布没有 RectTransform";

        var texts = new List<UnityEngine.UI.Text>();
        // 只量「顶部 HUD 本身」：LevelHud 子树 + 场景里的 score。
        // 不扫全画布（调试面板/升级面板也在画布里，会误报）。
        var hud = GameObject.Find("LevelHud");
        if (hud != null) texts.AddRange(hud.GetComponentsInChildren<UnityEngine.UI.Text>(false));
        var scoreGo = GameObject.Find("score");
        if (scoreGo != null)
        {
            var st = scoreGo.GetComponent<UnityEngine.UI.Text>();
            if (st != null) texts.Add(st);
        }

        var boxes = new List<KeyValuePair<string, Rect>>();

        for (int i = 0; i < texts.Count; i++)
        {
            var t = texts[i];
            if (t == null || !t.isActiveAndEnabled || string.IsNullOrEmpty(t.text)) continue;
            RectTransform rt = t.rectTransform;
            var w = new Vector3[4]; rt.GetWorldCorners(w);
            // 统一换算到主画布局部单位（不随屏幕/缩放变化）
            Vector2 p0 = rootRt.InverseTransformPoint(w[0]);
            Vector2 p2 = rootRt.InverseTransformPoint(w[2]);
            float cx = (p0.x + p2.x) * 0.5f;
            float cy = (p0.y + p2.y) * 0.5f;
            float bw = Mathf.Min(t.preferredWidth, Mathf.Max(8f, rt.rect.width));
            float bh = Mathf.Min(t.preferredHeight, Mathf.Max(8f, rt.rect.height));
            if (bw <= 1f || bh <= 1f) continue;

            Rect r = new Rect(cx - bw * 0.5f, cy - bh * 0.5f, bw, bh);
            // 按对齐方式取真实字形框（UpperCenter 不能当居中算）
            float bx = r.xMin, by = r.yMin;
            switch (t.alignment)
            {
                case TextAnchor.UpperLeft: case TextAnchor.MiddleLeft: case TextAnchor.LowerLeft:
                    bx = r.xMin; break;
                case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight:
                    bx = r.xMax - bw; break;
                default:
                    bx = cx - bw * 0.5f; break;
            }
            switch (t.alignment)
            {
                case TextAnchor.UpperLeft: case TextAnchor.UpperCenter: case TextAnchor.UpperRight:
                    by = r.yMax - bh; break;
                case TextAnchor.LowerLeft: case TextAnchor.LowerCenter: case TextAnchor.LowerRight:
                    by = r.yMin; break;
                default:
                    by = cy - bh * 0.5f; break;
            }
            r = new Rect(bx, by, bw, bh);
            string label = t.name + "「" + Short(t.text) + "」";
            boxes.Add(new KeyValuePair<string, Rect>(label, r));
            sb.AppendLine(string.Format("[TOPHUD]   {0,-26} x={1:F0}..{2:F0} y={3:F0}..{4:F0}",
                label, r.xMin, r.xMax, r.yMin, r.yMax));
        }

        // 右上「暂停 Esc」按钮也占顶部，一并纳入防回归
        var pauseGo = GameObject.Find("PauseHotkey");
        if (pauseGo != null && pauseGo.activeInHierarchy)
        {
            RectTransform prt = pauseGo.GetComponent<RectTransform>();
            if (prt != null)
            {
                var pw = new Vector3[4]; prt.GetWorldCorners(pw);
                Vector2 q0 = rootRt.InverseTransformPoint(pw[0]);
                Vector2 q2 = rootRt.InverseTransformPoint(pw[2]);
                Rect pr = new Rect(q0.x, q0.y, q2.x - q0.x, q2.y - q0.y);
                boxes.Add(new KeyValuePair<string, Rect>("PauseHotkey", pr));
                sb.AppendLine(string.Format("[TOPHUD]   {0,-26} x={1:F0}..{2:F0} y={3:F0}..{4:F0}",
                    "PauseHotkey", pr.xMin, pr.xMax, pr.yMin, pr.yMax));
            }
        }

        int bad = 0;
        for (int i = 0; i < boxes.Count; i++)
        {
            for (int j = i + 1; j < boxes.Count; j++)
            {
                Rect a = boxes[i].Value, b = boxes[j].Value;
                a.xMin -= 2f; a.xMax += 2f; a.yMin -= 2f; a.yMax += 2f;   // 单侧 2px 安全边（双边会重复放大）
                if (a.Overlaps(b))
                {
                    bad++;
                    sb.AppendLine("[TOPHUD] !! 重叠: " + boxes[i].Key + " × " + boxes[j].Key);
                }
            }
        }
        sb.AppendLine("[TOPHUD] 顶部文本数=" + boxes.Count + "  重叠对数=" + bad
            + "  判定=" + (bad == 0 ? "OK（无重叠）" : "!! 有重叠"));
        return sb.ToString();
    }

    static string Short(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.Replace("\n", " " );
        return s.Length <= 18 ? s : s.Substring(0, 18) + "…";
    }

    static string Env(string k, string d) { var v = System.Environment.GetEnvironmentVariable(k); return string.IsNullOrEmpty(v) ? d : v; }
    static float EnvF(string k, float d) { float f; return float.TryParse(Env(k, ""), out f) ? f : d; }
    static int EnvI(string k, int d) { int i; return int.TryParse(Env(k, ""), out i) ? i : d; }
    static int EscLines() { try { string p = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "escape_log.txt"); return File.Exists(p) ? File.ReadAllLines(p).Length : 0; } catch { return -1; } }
    static void Progress(string s) { try { File.AppendAllText(Path.Combine(OutDir, "harness_progress.txt"), System.DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\n", new UTF8Encoding(false)); } catch { } }
    static void Kill()
    {
        try
        {
            var me = System.Diagnostics.Process.GetCurrentProcess();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            { FileName = "cmd.exe", Arguments = "/c timeout /t 2 >nul & taskkill /PID " + me.Id + " /T /F", CreateNoWindow = true, UseShellExecute = false });
        }
        catch { }
    }
}
