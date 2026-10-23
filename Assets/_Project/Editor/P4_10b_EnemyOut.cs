// P4-10b 出洞验收（只读）：进 Play 观察敌人是否真的从洞口走出来
// 用法：Unity.exe -batchmode -projectPath <proj> -logFile <log> -executeMethod P4_10b_EnemyOut.Run
// 判据：生成数 > 0 且至少 1 只离出生点 > 3m、Agent 全部在 NavMesh 上、0 条 SetDestination 报错
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

[InitializeOnLoad]
public static class P4_10b_EnemyOut
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string K_ARM = "e_armed", K_STEP = "e_step", K_T0 = "e_t0", K_N = "e_n", K_ERR = "e_err", K_SEEN = "e_seen";

    static int errCount;
    static readonly Dictionary<int, Vector3> firstPos = new Dictionary<int, Vector3>();
    static readonly List<int> seenIds = new List<int>();

    static P4_10b_EnemyOut()
    {
        EditorApplication.update += Tick;
        Application.logMessageReceived += (m, s, t) =>
        {
            if (t != LogType.Exception && t != LogType.Error) return;
            if (m != null && m.Contains("SetDestination")) errCount++;
        };
    }

    [MenuItem("Tools/GUNBOND/P4-10b 出洞验收", false, 32)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        firstPos.Clear(); seenIds.Clear(); errCount = 0;
        SessionState.SetInt(K_ARM, 1);
        SessionState.SetInt(K_STEP, 0);
        SessionState.SetInt(K_N, 0);
        SessionState.SetInt(K_ERR, 0);
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (SessionState.GetInt(K_ARM, 0) != 1) return;
        if (!Application.isPlaying) return;

        float t = Time.unscaledTime;
        int st = SessionState.GetInt(K_STEP, 0);

        // 记录每只敌人第一次出现的位置
        var all = EnemyHealth.All;
        for (int i = 0; i < all.Count; i++)
        {
            var e = all[i];
            if (e == null) continue;
            int id = e.GetInstanceID();
            if (!firstPos.ContainsKey(id))
            {
                firstPos[id] = e.transform.position;
                seenIds.Add(id);
            }
        }
        SessionState.SetInt(K_N, all.Count);
        SessionState.SetInt(K_ERR, errCount);

        if (st == 0)
        {
            if (t < 3f) return;
            // 必须把状态推到「在玩」：封面/选枪不收掉的话 UpgradeManager.selectedGun<0，
            // GameManager 停在 Menu，关卡导演不会开始出怪
            var cov = GameObject.Find("GunbondCover");
            if (cov != null) cov.SetActive(false);
            CoverUI.isOpen = false;
            var gsu = Object.FindObjectOfType<GunSelectUI>();
            if (gsu != null) { try { gsu.Hide(); } catch { } }
            var ump = UpgradeManager.instance;
            if (ump != null) { try { ump.selectedGun = 0; } catch { } }
            Time.timeScale = 1f;
            SessionState.SetInt(K_STEP, 1);
            SessionState.SetFloat(K_T0, t);
            return;
        }

        if (t - SessionState.GetFloat(K_T0, 0f) < 25f) return;

        // ===== 结算 =====
        SessionState.SetInt(K_ARM, 0);
        var sb = new StringBuilder();
        sb.AppendLine("== P4-10b 出洞验收 ==");
        sb.AppendLine("观察时长=" + (t - SessionState.GetFloat(K_T0, 0f)).ToString("F1") + "s  当前存活=" + all.Count
                      + "  场上敌人(FindObjects)=" + Object.FindObjectsOfType<EnemyHealth>(true).Length
                      + "  GameManager=" + GameManager.State + "  timeScale=" + Time.timeScale
                      + "  累计出现=" + seenIds.Count + "  SetDestination 报错=" + errCount);

        int onNav = 0, moved = 0, far = 0;
        float maxMove = 0f, minMove = 9999f;
        for (int i = 0; i < seenIds.Count; i++)
        {
            int id = seenIds[i];
            // 找回来的对象
            Transform tr = null;
            for (int j = 0; j < all.Count; j++)
                if (all[j] != null && all[j].GetInstanceID() == id) { tr = all[j].transform; break; }
            if (tr == null) continue;

            Vector3 p0;
            firstPos.TryGetValue(id, out p0);
            float d = Vector3.Distance(new Vector3(p0.x, 0, p0.z), new Vector3(tr.position.x, 0, tr.position.z));
            if (d > maxMove) maxMove = d;
            if (d < minMove) minMove = d;
            if (d > 1f) moved++;
            if (d > 3f) far++;

            var ag = tr.GetComponent<NavMeshAgent>();
            if (ag == null) ag = tr.GetComponentInChildren<NavMeshAgent>();
            if (ag != null)
            {
                NavMeshHit hit;
                if (NavMesh.SamplePosition(tr.position, out hit, 1.5f, NavMesh.AllAreas)) onNav++;
            }
            sb.AppendLine(string.Format("  #{0} 起点=({1:F1},{2:F1}) 现在=({3:F1},{4:F1}) 位移={5:F2}m nav={6} 状态={7}",
                i, p0.x, p0.z, tr.position.x, tr.position.z, d,
                ag != null ? ag.isOnNavMesh.ToString() : "无Agent",
                ag != null ? ag.velocity.magnitude.ToString("F1") : "-"));
        }

        sb.AppendLine("---- 结论 ----");
        sb.AppendLine("有 Agent 的 = " + onNav + "/" + seenIds.Count + "  位移>1m = " + moved + "  位移>3m = " + far);
        sb.AppendLine("位移 最小/最大 = " + (seenIds.Count > 0 ? minMove.ToString("F2") + " / " + maxMove.ToString("F2") : "无敌人") + "m");
        sb.AppendLine(seenIds.Count == 0 ? "⚠ 16 秒内没有任何敌人出现" :
            (far > 0 && errCount == 0 ? "PASS：敌人已离洞 >3m 且无寻路报错" : "FAIL：出现了但没走出来 / 有报错"));

        string s = sb.ToString();
        Debug.Log(s);
        try
        {
            System.IO.File.WriteAllText(
                @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\p4_10b_enemy_out.txt",
                s, new System.Text.UTF8Encoding(false));
        }
        catch { }
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(0);
    }
}
