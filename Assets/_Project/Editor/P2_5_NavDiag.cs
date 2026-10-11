// P2.5-⑪ NavMesh 运行时诊断（已收口）
// 【2026-10-11 收口】原在 Assets/_Project/Scripts/ 下 —— 会进 build、会写到开发机绝对路径、
//   且 Play 时每秒读 ag.remainingDistance ⇒ 对「登场动画中关闭 Agent」的敌人刷 Error 59 次/80s。
//   现移到 Editor/（不进 build）并加显式开关：只有环境变量 GB_NAVDIAG=1 时才启动。
// 用法：设 GB_NAVDIAG=1 后进 Play（或用 harness 之外的专项诊断）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.AI;

public class P2_5_NavDiag : MonoBehaviour
{
    const string Out = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\navdiag.txt";
    const float DURATION = 30f;

    float t = 0f, last = -1f;
    GameObject player;
    readonly StringBuilder sb = new StringBuilder();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        // 【收口】默认不启动；只认环境变量 GB_NAVDIAG=1
        if (System.Environment.GetEnvironmentVariable("GB_NAVDIAG") != "1") return;
        var go = new GameObject("__NAVDIAG__");
        go.AddComponent<P2_5_NavDiag>();
        Object.DontDestroyOnLoad(go);
        try { File.WriteAllText(Out, "==== NAVDIAG start " + System.DateTime.Now.ToString("HH:mm:ss") + " ====\n", new UTF8Encoding(false)); } catch { }
    }

    void Update()
    {
        t += Time.deltaTime;
        if (t - last < 1f) return;
        last = t;
        if (t > DURATION) { enabled = false; return; }

        sb.Length = 0;
        sb.AppendLine("");
        sb.AppendLine("--- t=" + t.ToString("F1") + "s ---");
        try
        {
            if (player == null)
            {
                var pm = Object.FindObjectOfType<PlayerMovement>();
                if (pm != null) player = pm.gameObject;
            }
            if (player == null) { sb.AppendLine("player: 未找到 PlayerMovement"); }
            else
            {
                Vector3 pp = player.transform.position;
                NavMeshHit ph;
                bool okP = NavMesh.SamplePosition(pp, out ph, 8f, NavMesh.AllAreas);
                sb.AppendLine("player pos=" + pp.ToString("F2") + "  SamplePosition ok=" + okP + "  最近网格点距离=" + (okP ? ph.distance.ToString("F2") : "N/A") + "  网格y=" + (okP ? ph.position.y.ToString("F2") : "N/A"));
            }

            var hs = Object.FindObjectsOfType<EnemyHealth>();
            sb.AppendLine("敌人数量=" + hs.Length);
            int shown = 0;
            foreach (var h in hs)
            {
                if (shown++ >= 8) break;
                var go = h.gameObject;
                var ag = go.GetComponent<NavMeshAgent>();
                if (ag == null) ag = go.GetComponentInChildren<NavMeshAgent>();
                string kin = h.kind.ToString();
                if (ag == null)
                {
                    sb.AppendLine("  [" + kin + "] " + go.name + "  ❌ 没有 NavMeshAgent  pos=" + go.transform.position.ToString("F2"));
                    continue;
                }
                float dist = player != null ? Vector3.Distance(go.transform.position, player.transform.position) : -1f;
                var path = new NavMeshPath();
                string pstat = "?";
                float plen = -1f;
                if (player != null)
                {
                    bool ok = NavMesh.CalculatePath(go.transform.position, player.transform.position, NavMesh.AllAreas, path);
                    pstat = ok ? path.status.ToString() : "CALC_FAIL";
                    plen = path.corners != null && path.corners.Length > 1 ? 0f : 0f;
                    if (path.corners != null) for (int i = 1; i < path.corners.Length; i++) plen += Vector3.Distance(path.corners[i - 1], path.corners[i]);
                }
                // 【收口】remainingDistance 只能在"已落在 NavMesh 上"的 Agent 上读
                //（登场动画期间会主动关 Agent ⇒ 直接读会刷 Unity Error）
                float remain = -1f;
                if (ag.isOnNavMesh && ag.isActiveAndEnabled) { try { remain = ag.remainingDistance; } catch { remain = -1f; } }
                sb.AppendLine(string.Format("  [{0}] {1} pos={2} dist={3:F2} onNavMesh={4} active={5} enabled={6} path={7} remain={8} vel={9:F2} speed={10:F2} pathLen={11:F2} corners={12}",
                    kin, go.name, go.transform.position.ToString("F2"), dist,
                    ag.isOnNavMesh, ag.isActiveAndEnabled, ag.enabled,
                    pstat, (remain < 0f ? "n/a(离网)" : remain.ToString("F2")), ag.velocity.magnitude, ag.speed, plen,
                    (path.corners != null ? path.corners.Length : 0)));
                sb.AppendLine("        agent.dest=" + ag.destination.ToString("F2") + "  agent.radius=" + ag.radius + "  stopDist=" + ag.stoppingDistance);
            }
        }
        catch (System.Exception e) { sb.AppendLine("EXCEPTION: " + e.Message); }

        try { File.AppendAllText(Out, sb.ToString(), new UTF8Encoding(false)); } catch { }
    }
}