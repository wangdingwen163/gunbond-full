// P2.5-52 落地后 Play 检查：敌人会不会被新石墙卡住 / 会不会跑出墙外
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
using UnityEngine.AI;

[InitializeOnLoad]
public static class P2_5_WallPlayCheck
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    static readonly Dictionary<int, float> stuckAcc = new Dictionary<int, float>();
    static int maxAlive, offNav, stuckEver, frames;
    static float minDist = 999f, maxCoord, maxStuck;
    static int escBefore = -1;

    static P2_5_WallPlayCheck() { EditorApplication.update += Tick; }

    [MenuItem("Tools/GUNBOND/边界-落地后Play检查(只读)", false, 54)]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        maxAlive = 0; offNav = 0; stuckEver = 0; frames = 0; minDist = 999f; maxCoord = 0f; maxStuck = 0f;
        stuckAcc.Clear();
        escBefore = EscLines();
        SessionState.SetInt("w52_armed", 1);
        SessionState.SetInt("w52_frames", 0);
        SessionState.SetFloat("w52_t0", (float)EditorApplication.timeSinceStartup);
        SessionState.SetInt("w52_esc0", escBefore);
        Progress("armed");
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (SessionState.GetInt("w52_armed", 0) != 1) return;
        float t0 = SessionState.GetFloat("w52_t0", 0f);
        if (EditorApplication.timeSinceStartup - t0 > 420) { Progress("TIMEOUT"); Finish(); return; }
        if (!EditorApplication.isPlaying) return;
        if (Time.timeScale <= 0f) Time.timeScale = 1f;    // 探针专用：开局 UI 会冻住时间

        frames++;
        try
        {
            var agents = Object.FindObjectsOfType<NavMeshAgent>();
            var pl = GameObject.FindGameObjectWithTag("Player");
            if (agents.Length > maxAlive) maxAlive = agents.Length;
            foreach (var a in agents)
            {
                if (a == null) continue;
                if (!a.isOnNavMesh) { offNav++; continue; }
                float c = Mathf.Max(Mathf.Abs(a.transform.position.x), Mathf.Abs(a.transform.position.z));
                if (c > maxCoord) maxCoord = c;
                if (pl != null)
                {
                    float d = Vector3.Distance(a.transform.position, pl.transform.position);
                    if (d < minDist) minDist = d;
                    int id = a.GetInstanceID();
                    float acc;
                    if (d > 5f && a.velocity.magnitude < 0.15f)
                    {
                        stuckAcc.TryGetValue(id, out acc);
                        acc += Time.deltaTime;
                        stuckAcc[id] = acc;
                        if (acc > maxStuck) maxStuck = acc;
                        if (acc > 2.5f && acc - Time.deltaTime <= 2.5f) stuckEver++;
                    }
                    else stuckAcc[id] = 0f;
                }
            }
        }
        catch { }

        if (Time.time < 6.0f && frames < 16000) return;
        Finish();
    }

    static int EscLines()
    {
        try
        {
            string p = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "escape_log.txt");
            return File.Exists(p) ? File.ReadAllLines(p).Length : 0;
        }
        catch { return -1; }
    }

    static void Progress(string s)
    {
        try { File.AppendAllText(Path.Combine(OutDir, "wall_play_progress.txt"), System.DateTime.Now.ToString("HH:mm:ss") + "  " + s + "\n", new UTF8Encoding(false)); } catch { }
    }

    static void Finish()
    {
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-52 落地后 Play 检查 ==");
        sb.AppendLine("游戏帧 = " + frames + "   Time.time = " + Time.time.ToString("F2") + "s   timeScale = " + Time.timeScale.ToString("F2"));
        sb.AppendLine();
        sb.AppendLine("敌人同时存活峰值 = " + maxAlive);
        sb.AppendLine("敌人离玩家最近距离 = " + (minDist < 900f ? minDist.ToString("F2") + " m" : "无敌人") + "   （<2m 说明追得上）");
        sb.AppendLine("敌人最大 |coord| = " + maxCoord.ToString("F2") + " m   （墙在 40.0，>40.5 就是跑出墙外）");
        sb.AppendLine("Agent 不在 NavMesh 上的采样次数 = " + offNav + "   （应为 0）");
        sb.AppendLine("卡死(离玩家>5m 且速度<0.15)最长 = " + maxStuck.ToString("F2") + " s   超过 2.5s 的敌人累计 = " + stuckEver);
        int esc0 = SessionState.GetInt("w52_esc0", 0);
        int esc1 = EscLines();
        sb.AppendLine("出界取证 escape_log：运行前 " + esc0 + " 行 → 运行后 " + esc1 + " 行（新增 " + (esc1 - esc0) + "，应为 0）");
        File.WriteAllText(Path.Combine(OutDir, "wall_play.txt"), sb.ToString(), new UTF8Encoding(false));
        Progress(sb.ToString());
        SessionState.SetInt("w52_armed", 0);
        Kill();
    }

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
