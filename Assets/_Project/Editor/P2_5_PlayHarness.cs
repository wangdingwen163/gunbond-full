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
    const string K_FIRE="h_fire", K_TGF="h_tgf";
    const string K_PLAY="h_play";   // GB_H_PLAY=1 -> 强行进入 Playing（验 BGM 切战斗曲）

    static readonly Dictionary<int, float> stuckAcc = new Dictionary<int, float>();
    static readonly Dictionary<int, float> firstSeen = new Dictionary<int, float>();
    static readonly HashSet<int> seen = new HashSet<int>();
    static readonly HashSet<int> deadSeen = new HashSet<int>();
    static readonly List<string> emsg = new List<string>();
    static int errCount;

    static P2_5_PlayHarness() { Application.logMessageReceived += OnLog; EditorApplication.update += Tick; }
    static void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Exception && type != LogType.Error) return;
        errCount++;
        if (emsg.Count < 12)
        {
            string m = (type + ": " + (msg == null ? "" : msg)).Replace("\n", " ").Replace("\r", " ");
            if (m.Length > 190) m = m.Substring(0, 190);
            emsg.Add(m);
        }
    }

    [MenuItem("Tools/GUNBOND/试玩-harness(无头Play)", false, 70)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        errCount = 0; emsg.Clear();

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
        SessionState.SetInt(K_FIRE, EnvI("GB_H_FIRE", 0));   // 【P2.5-69c】GB_H_FIRE=1 -> 真的走 WeaponRuntime.Shoot（验弹道/枪口/火花）
        SessionState.SetFloat(K_TGF, -999f);
        SessionState.SetInt(K_PLAY, EnvI("GB_H_PLAY", 0));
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

    static void Tick()
    {
        if (SessionState.GetInt(K_ARM, 0) != 1) return;
        float t0 = SessionState.GetFloat(K_T0, 0f);
        if (EditorApplication.timeSinceStartup - t0 > 1800f) { Progress("TIMEOUT"); Finish(true); return; }
        if (!EditorApplication.isPlaying) return;
        if (Time.timeScale <= 0f) Time.timeScale = 1f;     // 探针专用：开局 UI 会把时间冻住

        float dur = SessionState.GetFloat(K_DUR, 45f), shotIv = SessionState.GetFloat(K_SHOT, 0.22f);
        float wpIv = SessionState.GetFloat(K_WPI, 3.5f);
        int botOn = SessionState.GetInt(K_BOT, 1), maxFrames = SessionState.GetInt(K_MAXF, 200000);

        int frames = SessionState.GetInt(K_FR, 0) + 1; SessionState.SetInt(K_FR, frames);
        var pl = GameObject.FindGameObjectWithTag("Player");

        try
        {
            if (botOn == 1 && pl != null) Bot(pl, shotIv, wpIv);
            if (SessionState.GetInt(K_FIRE, 0) == 1 && pl != null) FireReal(pl, shotIv);
            // 【S5-4】验 BGM 切换：把 GameState 推到 Playing（Derive() 条件是 selectedGun>=0）
            if (SessionState.GetInt(K_PLAY, 0) == 1 && Time.time > 2f && SessionState.GetInt("h_pg", 0) == 0)
            {
                SessionState.SetInt("h_pg", 1);
                var um = UpgradeManager.instance;
                if (um != null) { try { um.selectedGun = 2; } catch { } }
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

    // 【P2.5-69c】真的调 WeaponRuntime 的开火（私有 Shoot()），用来验证弹道/枪口/火花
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
        try { mi.Invoke(wr, null); }
        catch (System.Exception e)
        {
            errCount++;
            if (emsg.Count < 12) emsg.Add("FireReal: " + (e.InnerException != null ? e.InnerException.Message : e.Message));
        }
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

        if (Time.time - SessionState.GetFloat(K_TSH, -999f) > shotIv)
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

    static bool Finite(Vector3 v) { return !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z)); }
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
