// GUNBOND · 崩溃 / 异常捕获与落盘（P2-4 本地版 · 零账号零网络）
//
// 为什么不用 Unity Cloud Diagnostics：
//   ① 要登录 Unity 账号 + 建组织 + 建 Project ID + 装 services 包，四道坎；
//   ② 免费层政策可变，上架后断了等于没有；
//   ③ 真正要的只是「玩家崩了，我能知道死在哪一步」—— 本地落盘就够。
//
// 覆盖两类崩溃：
//   A. 托管异常（C# Exception / Error / Assert）—— Application.logMessageReceived 抓
//   B. native 崩溃（il2cpp 段错误、显卡驱动崩）—— UnityEngine.CrashReport 抓（下次启动读）
//      前置：Player Settings 里 Enable Crash Report API = 勾上
//
// 产出：{persistentDataPath}/crashlog/crash_*.json
//   每条含「版本 / 关卡 / 波次 / 当前枪 / 血量 / 敌人数 / 材料 / 游戏状态 / 最近 30 行日志」
//   崩溃时只写这一条上下文才有用 —— 光有堆栈不知道死在哪一关。
//
// 玩家侧：F9 打开崩溃记录目录（Steam 默认 F12 截图，故避开）
// 关闭：环境变量 GB_CRASHLOG=0
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CrashReporter
{
    /// <summary>记录目录名（在 persistentDataPath 下）</summary>
    public const string DirName = "crashlog";

    /// <summary>最多保留条数，超出删最旧</summary>
    const int MaxFiles = 20;

    /// <summary>同一处异常 60 秒内只记一次（防刷屏写爆磁盘）</summary>
    const float DedupSeconds = 60f;

    /// <summary>滚动保留的最近日志行数</summary>
    const int RecentMax = 30;

    static readonly Queue<string> recent = new Queue<string>();
    static readonly Dictionary<int, float> seenAt = new Dictionary<int, float>();
    static bool inited;
    static bool busy;              // 防递归：写日志时又触发日志回调
    static int wroteThisRun;
    static string dir;

    /// <summary>记录目录（未初始化时为 null）</summary>
    public static string Dir { get { return dir; } }

    /// <summary>本次运行写了多少条</summary>
    public static int CountThisRun { get { return wroteThisRun; } }

    static bool Disabled
    {
        get { return System.Environment.GetEnvironmentVariable("GB_CRASHLOG") == "0"; }
    }

    // ------------------------------------------------------------------ 启动

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoInit()
    {
        Init();
    }

    public static void Init()
    {
        if (inited || Disabled) return;
        inited = true;

        try
        {
            dir = Path.Combine(Application.persistentDataPath, DirName);
            Directory.CreateDirectory(dir);
        }
        catch (Exception)
        {
            dir = null;
            return;
        }

        Application.logMessageReceived += OnLog;
        Application.quitting += OnQuitting;

        // 补上 native 崩溃元数据（包不一定在，反射试一次，失败就算了）
        TrySetNativeMetadata();

        // native 崩溃报告：上次会话崩过才读得到
        ImportNativeReports();

        PruneOldFiles();

        int n = CountFiles();
        if (n > 0)
            Debug.Log("[CRASH] 捕获已就绪 · 历史崩溃记录 " + n + " 条 → " + dir);
        else
            Debug.Log("[CRASH] 捕获已就绪（本地记录，零网络依赖）→ " + dir);

        // 热键（仅运行时；编辑器里也能用）
        var go = new GameObject("CrashReporterHotkey");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<Hotkey>();

        // 自测：GB_CRASHTEST=1 启动时抛一条假异常，验证「异常 → 落盘」整条链路
        if (System.Environment.GetEnvironmentVariable("GB_CRASHTEST") == "1")
            SelfTest();
    }

    /// <summary>抛一条测试异常（只走捕获链路，不影响游戏逻辑）</summary>
    public static void SelfTest()
    {
        Debug.LogWarning("[CRASH] 自测开始：即将抛一条测试异常，看到后面的 [CRASH] 已记录 即为通过");
        try
        {
            throw new InvalidOperationException(
                "GB_CRASHTEST 自测异常 —— 出现在 crashlog 里说明捕获链路正常");
        }
        catch (Exception e)
        {
            Debug.LogException(e);   // 触发 logMessageReceived(LogType.Exception)
        }
        Debug.Log("[CRASH] 自测结束 ｜ 本次已记录 " + wroteThisRun + " 条 → " + dir);
    }

    // ------------------------------------------------------------------ 抓日志

    static void OnLog(string condition, string stackTrace, LogType type)
    {
        if (busy) return;

        // 普通日志只进滚动缓冲（给人看的上下文）
        if (type == LogType.Log || type == LogType.Warning)
        {
            recent.Enqueue(string.Format("{0,7:F1}s [{1}] {2}",
                Time.realtimeSinceStartup, type == LogType.Log ? "LOG" : "WRN", OneLine(condition)));
            while (recent.Count > RecentMax) recent.Dequeue();
            return;
        }

        if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;

        // 去重
        int h = (condition ?? string.Empty).GetHashCode();
        float now = Time.realtimeSinceStartup;
        float last;
        if (seenAt.TryGetValue(h, out last) && now - last < DedupSeconds) return;
        seenAt[h] = now;

        busy = true;
        try
        {
            string kind = type == LogType.Exception ? "exception"
                        : type == LogType.Assert ? "assert"
                        : "error";
            WriteOne(kind, condition, stackTrace);
        }
        catch (Exception) { }
        finally { busy = false; }
    }

    static void OnQuitting()
    {
        try
        {
            if (dir == null) return;
            var sb = new StringBuilder();
            sb.AppendLine("# GUNBOND 上一局尾日志 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine(Snapshot());
            sb.AppendLine("--- 最近日志 ---");
            foreach (var l in recent) sb.AppendLine(l);
            File.WriteAllText(Path.Combine(dir, "lastrun.log"), sb.ToString(), new UTF8Encoding(false));
        }
        catch (Exception) { }
    }

    // ------------------------------------------------------------------ 写盘

    static void WriteOne(string kind, string message, string stack)
    {
        if (dir == null) return;
        wroteThisRun++;

        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        string path = Path.Combine(dir, "crash_" + stamp + "_" + kind + ".json");

        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append("  \"time\": \"").Append(Esc(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))).Append("\",\n");
        sb.Append("  \"kind\": \"").Append(Esc(kind)).Append("\",\n");
        sb.Append("  \"version\": \"").Append(Esc(LevelDirector.RunVersion)).Append("\",\n");
        sb.Append("  \"message\": \"").Append(Esc(OneLine(message))).Append("\",\n");
        sb.Append("  \"stack\": \"").Append(Esc(stack)).Append("\",\n");
        sb.Append("  \"snapshot\": ").Append(SnapshotJson()).Append(",\n");

        // 只保最近 15 行，压体积
        sb.Append("  \"recentLog\": [\n");
        var arr = recent.ToArray();
        int from = Math.Max(0, arr.Length - 15);
        for (int i = from; i < arr.Length; i++)
        {
            sb.Append("    \"").Append(Esc(arr[i])).Append("\"");
            sb.Append(i == arr.Length - 1 ? "\n" : ",\n");
        }
        sb.Append("  ]\n");
        sb.Append("}\n");

        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));

        // 用 Log 而不是 LogError —— LogError 会再次进回调（虽然 busy 挡住了，但不干净）
        Debug.Log("[CRASH] 已记录 " + kind + " → " + Path.GetFileName(path)
                  + " ｜ 局内上下文：" + Snapshot());
    }

    /// <summary>一行式上下文，写日志/给人看都用它</summary>
    public static string Snapshot()
    {
        var sb = new StringBuilder();
        sb.Append("ver=").Append(LevelDirector.RunVersion);
        sb.Append(" state=").Append(GameManager.State);
        sb.Append(" scene=").Append(SceneName());

        var ld = LevelDirector.instance;
        if (ld != null)
        {
            sb.Append(" L").Append(ld.WaveLevel).Append("/").Append(ld.LevelCount());
            sb.Append(" W").Append(ld.WaveNo).Append("/").Append(ld.WaveTotal);
            sb.Append(" phase=").Append(ld.CurrentPhase);
            try { sb.Append(" fus=").Append(ld.fusionsThisRun); } catch (Exception) { }
        }

        sb.Append(" enemies=").Append(EnemyHealth.All != null ? EnemyHealth.All.Count : 0);

        // 玩家血量 / 材料 / 当前枪 —— 全部编译期直接访问。
        // 【v2 修正】旧版用 Type.GetType("... Assembly-CSharp") 做反射，**il2cpp 包里必失败**
        //   （无动态程序集加载）→ 实测 hp/gun/mat 全为 "?"。改成直引用；
        //   血量字段名叫 starthealth（命名反直觉，但扣血就是扣它，见 PlayerHealth.cs:159）。
        var ph = UnityEngine.Object.FindObjectOfType<PlayerHealth>();
        if (ph != null)
        {
            sb.Append(" hp=").Append(ph.starthealth);
            sb.Append("/").Append(ph.maxHealth);
        }

        var um = UpgradeManager.instance;
        if (um != null) sb.Append(" mat=").Append(um.material);

        var gm = GunManager.instance;
        if (gm != null && gm.CurrentDef != null)
            sb.Append(" gun=").Append(gm.CurrentDef.name);

        sb.Append(" t=").Append(Time.realtimeSinceStartup.ToString("F1")).Append("s");
        return sb.ToString();
    }

    static string SnapshotJson()
    {
        // 逐项显式写，避免整体转义把可读性搞坏
        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append("    \"state\": \"").Append(Esc(GameManager.State.ToString())).Append("\",\n");
        sb.Append("    \"scene\": \"").Append(Esc(SceneName())).Append("\",\n");

        var ld = LevelDirector.instance;
        if (ld != null)
        {
            sb.Append("    \"level\": ").Append(ld.WaveLevel).Append(",\n");
            sb.Append("    \"levels\": ").Append(ld.LevelCount()).Append(",\n");
            sb.Append("    \"wave\": ").Append(ld.WaveNo).Append(",\n");
            sb.Append("    \"waves\": ").Append(ld.WaveTotal).Append(",\n");
            sb.Append("    \"phase\": \"").Append(Esc(ld.CurrentPhase.ToString())).Append("\",\n");
            try { sb.Append("    \"fusions\": ").Append(ld.fusionsThisRun).Append(",\n"); } catch (Exception) { }
        }

        sb.Append("    \"enemies\": ").Append(EnemyHealth.All != null ? EnemyHealth.All.Count : 0).Append(",\n");

        var ph = UnityEngine.Object.FindObjectOfType<PlayerHealth>();
        if (ph != null)
        {
            sb.Append("    \"hp\": ").Append(ph.starthealth).Append(",\n");
            sb.Append("    \"hpMax\": ").Append(ph.maxHealth).Append(",\n");
            sb.Append("    \"hpFullMax\": ").Append(ph.fullMax).Append(",\n");
        }

        var um = UpgradeManager.instance;
        if (um != null)
            sb.Append("    \"material\": ").Append(um.material).Append(",\n");

        var gm = GunManager.instance;
        if (gm != null)
            sb.Append("    \"gun\": \"").Append(Esc(gm.CurrentDef != null ? gm.CurrentDef.name : "-")).Append("\",\n");

        sb.Append("    \"playSeconds\": ").Append(Time.realtimeSinceStartup.ToString("F1")).Append(",\n");
        sb.Append("    \"unity\": \"").Append(Esc(Application.unityVersion)).Append("\",\n");
        sb.Append("    \"os\": \"").Append(Esc(SystemInfo.operatingSystem)).Append("\"\n");
        sb.Append("  }");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ native 崩溃

    /// <summary>把上次会话的 native 崩溃报告导成本地 json（只导一次）</summary>
    static void ImportNativeReports()
    {
        try
        {
            var reports = CrashReport.reports;      // 需要 Enable Crash Report API
            if (reports == null || reports.Length == 0) return;

            for (int i = 0; i < reports.Length; i++)
            {
                var rp = reports[i];
                if (rp == null) continue;

                string stamp = rp.time.ToString("yyyyMMdd_HHmmss");
                string path = Path.Combine(dir, "crash_" + stamp + "_native.json");
                if (File.Exists(path)) continue;    // 已导过

                var sb = new StringBuilder();
                sb.Append("{\n");
                sb.Append("  \"time\": \"").Append(Esc(rp.time.ToString("yyyy-MM-dd HH:mm:ss"))).Append("\",\n");
                sb.Append("  \"kind\": \"native\",\n");
                sb.Append("  \"version\": \"").Append(Esc(LevelDirector.RunVersion)).Append("\",\n");
                sb.Append("  \"message\": \"native crash（上次会话）\",\n");
                sb.Append("  \"stack\": \"").Append(Esc(rp.text)).Append("\",\n");
                sb.Append("  \"snapshot\": ").Append(SnapshotJson()).Append("\n");
                sb.Append("}\n");
                File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));

                Debug.Log("[CRASH] 已导入 native 崩溃报告 → " + Path.GetFileName(path));
            }
        }
        catch (Exception e)
        {
            // 没勾 Enable Crash Report API 时这里会走到
            Debug.Log("[CRASH] native 报告不可用（Player Settings 未勾 Enable Crash Report API）: " + e.GetType().Name);
        }
    }

    static void TrySetNativeMetadata()
    {
        // CrashReportHandler 只在装了 com.unity.services.cloud-diagnostics 时才存在 → 反射调用
        try
        {
            var t = Type.GetType("UnityEngine.CrashReportHandler.CrashReportHandler, UnityEngine.CoreModule");
            if (t == null) return;
            var m = t.GetMethod("SetUserMetadata", new[] { typeof(string), typeof(string) });
            if (m == null) return;
            m.Invoke(null, new object[] { "version", LevelDirector.RunVersion });
            m.Invoke(null, new object[] { "level", LevelDirector.instance != null ? LevelDirector.instance.WaveLevel.ToString() : "0" });
        }
        catch (Exception) { }
    }

    // ------------------------------------------------------------------ 清理 / 导出

    static void PruneOldFiles()
    {
        try
        {
            var files = new List<FileInfo>(new DirectoryInfo(dir).GetFiles("crash_*.json"));
            if (files.Count <= MaxFiles) return;
            files.Sort((a, b) => a.LastWriteTimeUtc.CompareTo(b.LastWriteTimeUtc));
            int drop = files.Count - MaxFiles;
            for (int i = 0; i < drop; i++)
            {
                try { files[i].Delete(); } catch (Exception) { }
            }
            Debug.Log("[CRASH] 清理旧记录 " + drop + " 条，保留 " + MaxFiles);
        }
        catch (Exception) { }
    }

    public static int CountFiles()
    {
        try
        {
            if (string.IsNullOrEmpty(dir)) return 0;
            return new DirectoryInfo(dir).GetFiles("crash_*.json").Length;
        }
        catch (Exception) { return 0; }
    }

    /// <summary>打开崩溃记录目录（给试玩者：按 F9 后把文件发给作者）</summary>
    public static void OpenFolder()
    {
        if (string.IsNullOrEmpty(dir))
        {
            Debug.Log("[CRASH] 记录目录未就绪");
            return;
        }
        int n = CountFiles();
        Debug.Log("[CRASH] 打开目录（" + n + " 条）→ " + dir);
        try { Application.OpenURL("file://" + dir.Replace('\\', '/')); }
        catch (Exception) { }
    }

    // ------------------------------------------------------------------ 小工具

    static string SceneName()
    {
        try { return SceneManager.GetActiveScene().name; }
        catch (Exception) { return "?"; }
    }

    static string OneLine(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c == '\r') continue;
            if (c == '\n') { sb.Append(" ⏎ "); continue; }
            sb.Append(c);
        }
        return sb.ToString();
    }

    static string Esc(string s)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        var sb = new StringBuilder(s.Length + 16);
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            switch (c)
            {
                case '"': sb.Append("\\\""); break;
                case '\\': sb.Append("\\\\"); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < ' ') sb.Append(' ');
                    else sb.Append(c);
                    break;
            }
        }
        return sb.ToString();
    }

    // 反射读实例字段/属性（字段改名不炸，取不到返回 ?）
    static object ReflObj(object target, params string[] names)
    {
        if (target == null) return null;
        var t = target.GetType();
        for (int i = 0; i < names.Length; i++)
        {
            try
            {
                var f = t.GetField(names[i], System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (f != null) return f.GetValue(target);
                var p = t.GetProperty(names[i], System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (p != null && p.CanRead) return p.GetValue(target, null);
            }
            catch (Exception) { }
        }
        return null;
    }

    static string Refl(object target, params string[] names)
    {
        var v = ReflObj(target, names);
        return v == null ? "?" : v.ToString();
    }

    // 【已删】ReflStatic(string typeName, ...) —— 它用 Type.GetType("X, Assembly-CSharp") 找类型，
    //   在 **il2cpp 包里必定返回 null**（无动态程序集加载），实测导致 hp/gun/mat 全为 "?"。
    //   以后要取单例，直接写 `Xxx.instance`（编译期检查，il2cpp 安全）。
    //   实例字段反射（Refl / ReflObj）仍可用 —— il2cpp 支持在已知对象上 GetField。

    // ------------------------------------------------------------------ 热键

    /// <summary>F9 打开崩溃记录目录</summary>
    class Hotkey : MonoBehaviour
    {
        void Update()
        {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.F9)) OpenFolder();
#endif
        }
    }
}
