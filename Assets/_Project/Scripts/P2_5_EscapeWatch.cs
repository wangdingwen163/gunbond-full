// P2.5-11b 运行期「越界/掉落」监视：记录玩家 max|x| / max|z| / minY + 最近碰撞体
using System.IO;
using System.Text;
using UnityEngine;

public class P2_5_EscapeWatch : MonoBehaviour
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    float t, next;
    float maxAbsX, maxAbsZ, minY = 999f;
    Transform pl;
    StringBuilder sb = new StringBuilder();
    bool started;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("P2_5_EscapeWatch");
        go.AddComponent<P2_5_EscapeWatch>();
    }

    void Update()
    {
        t += Time.deltaTime;
        if (!started) { started = true; sb.AppendLine("==== ESCWATCH start " + System.DateTime.Now.ToString("HH:mm:ss") + " ===="); }
        if (pl == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) pl = p.transform; }
        if (pl != null)
        {
            Vector3 q = pl.position;
            maxAbsX = Mathf.Max(maxAbsX, Mathf.Abs(q.x));
            maxAbsZ = Mathf.Max(maxAbsZ, Mathf.Abs(q.z));
            minY = Mathf.Min(minY, q.y);
        }
        if (t >= next)
        {
            next = t + 1f;
            Vector3 p = pl != null ? pl.position : Vector3.zero;
            Vector3 probe = new Vector3(p.x, 0.9f, p.z);
            string near = "-"; float nd = -1f;
            var cols = Physics.OverlapSphere(probe, 3.5f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var c in cols)
            {
                if (pl != null && c.transform.IsChildOf(pl)) continue;
                float d = Vector3.Distance(probe, c.ClosestPoint(probe));
                if (nd < 0f || d < nd) { nd = d; near = c.gameObject.name; }
            }
            bool esc = Mathf.Abs(p.x) > 39.6f || Mathf.Abs(p.z) > 39.6f;
            sb.AppendLine(string.Format("t={0,5:F1} pos=({1:F2},{2:F2},{3:F2}) maxAbsX={4:F2} maxAbsZ={5:F2} minY={6:F2} nearest={7}@{8:F2} ESC={9}",
                t, p.x, p.y, p.z, maxAbsX, maxAbsZ, minY, near, nd, esc));
            File.WriteAllText(Path.Combine(OutDir, "escwatch.txt"), sb.ToString(), new UTF8Encoding(false));
        }
    }
}