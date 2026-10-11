// P2.5-⑪ NavMesh 运行时诊断：Play 时自动挂载，每秒把"玩家/敌人/寻路"状态写进文件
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
                sb.AppendLine(string.Format("  [{0}] {1} pos={2} dist={3:F2} onNavMesh={4} active={5} enabled={6} path={7} remain={8:F2} vel={9:F2} speed={10:F2} pathLen={11:F2} corners={12}",
                    kin, go.name, go.transform.position.ToString("F2"), dist,
                    ag.isOnNavMesh, ag.isActiveAndEnabled, ag.enabled,
                    pstat, ag.remainingDistance, ag.velocity.magnitude, ag.speed, plen,
                    (path.corners != null ? path.corners.Length : 0)));
                sb.AppendLine("        agent.dest=" + ag.destination.ToString("F2") + "  agent.radius=" + ag.radius + "  stopDist=" + ag.stoppingDistance);
            }
        }
        catch (System.Exception e) { sb.AppendLine("EXCEPTION: " + e.Message); }

        try { File.AppendAllText(Out, sb.ToString(), new UTF8Encoding(false)); } catch { }
    }
}