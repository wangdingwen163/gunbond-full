// P2.5-10h NavMesh 探针：只读，输出 NavMesh 真实覆盖范围/岛/关键点距离
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class P2_5_NavProbe
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/NavMesh 探针（P2.5-10h）", false, 42)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-10h NavMesh Probe ==");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        var tri = NavMesh.CalculateTriangulation();
        sb.AppendLine("tri vertices=" + tri.vertices.Length + "  indices=" + tri.indices.Length);
        if (tri.vertices.Length > 0)
        {
            Vector3 mn = tri.vertices[0], mx = tri.vertices[0];
            foreach (var v in tri.vertices) { mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v); }
            sb.AppendLine(string.Format("tri bounds: x {0:F2}~{1:F2}   y {2:F2}~{3:F2}   z {4:F2}~{5:F2}", mn.x, mx.x, mn.y, mx.y, mn.z, mx.z));
        }
        int sc = NavMesh.GetSettingsCount();
        sb.AppendLine("settings count=" + sc);
        for (int i = 0; i < sc; i++)
        {
            var s = NavMesh.GetSettingsByIndex(i);
            sb.AppendLine(string.Format("  #{0} id={1} name={2} radius={3} height={4} slope={5} climb={6}", i, s.agentTypeID, NavMesh.GetSettingsNameFromID(s.agentTypeID), s.agentRadius, s.agentHeight, s.agentSlope, s.agentClimb));
        }

        const float STEP = 2f, LIM = 50f;
        int nx = Mathf.RoundToInt(LIM * 2f / STEP) + 1;
        bool[,] on = new bool[nx, nx];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nx; j++)
            {
                float x = -LIM + i * STEP, z = -LIM + j * STEP;
                NavMeshHit h;
                on[i, j] = NavMesh.SamplePosition(new Vector3(x, 0.5f, z), out h, 1.2f, NavMesh.AllAreas);
            }

        // 岛（4 邻域 BFS）
        int[,] lab = new int[nx, nx];
        var islands = new List<int>();
        var bnds = new List<string>();
        int cid = 0;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nx; j++)
            {
                if (!on[i, j] || lab[i, j] != 0) continue;
                cid++; int cnt = 0;
                float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f;
                var q = new Queue<Vector2Int>(); q.Enqueue(new Vector2Int(i, j)); lab[i, j] = cid;
                while (q.Count > 0)
                {
                    var c = q.Dequeue(); cnt++;
                    float x = -LIM + c.x * STEP, z = -LIM + c.y * STEP;
                    x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); z0 = Mathf.Min(z0, z); z1 = Mathf.Max(z1, z);
                    int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
                    for (int k = 0; k < 4; k++)
                    {
                        int a = c.x + dx[k], b = c.y + dz[k];
                        if (a < 0 || b < 0 || a >= nx || b >= nx) continue;
                        if (on[a, b] && lab[a, b] == 0) { lab[a, b] = cid; q.Enqueue(new Vector2Int(a, b)); }
                    }
                }
                islands.Add(cnt);
                bnds.Add(string.Format("  island#{0}: cells={1}  x {2:F0}~{3:F0}  z {4:F0}~{5:F0}", cid, cnt, x0, x1, z0, z1));
            }
        sb.AppendLine("islands=" + cid);
        foreach (var b in bnds) sb.AppendLine(b);

        // ASCII 图（上=+z）
        sb.AppendLine("");
        sb.AppendLine("---- coverage map (2m grid, # = on NavMesh, . = off) ----");
        sb.AppendLine("     (x -50..50 left->right, z +50..-50 top->bottom; S1=(0,32) S2=(22,15) S3=(-20,12) P=(0,0))");
        for (int j = nx - 1; j >= 0; j--)
        {
            var row = new StringBuilder();
            row.Append(string.Format("{0,5:F0} ", -LIM + j * STEP));
            for (int i = 0; i < nx; i++)
            {
                float x = -LIM + i * STEP, z = -LIM + j * STEP;
                char c = on[i, j] ? '#' : '.';
                if (Mathf.Abs(x - 0) < 1.1f && Mathf.Abs(z - 32) < 1.1f) c = 'S';
                else if (Mathf.Abs(x - 22) < 1.1f && Mathf.Abs(z - 15) < 1.1f) c = 'T';
                else if (Mathf.Abs(x + 20) < 1.1f && Mathf.Abs(z - 12) < 1.1f) c = 'U';
                else if (Mathf.Abs(x) < 1.1f && Mathf.Abs(z) < 1.1f) c = 'P';
                row.Append(c);
            }
            sb.AppendLine(row.ToString());
        }

        // 覆盖率
        sb.AppendLine("");
        foreach (float half in new float[] { 20f, 25f, 30f, 40f })
        {
            int tot = 0, hit = 0;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nx; j++)
                {
                    float x = -LIM + i * STEP, z = -LIM + j * STEP;
                    if (Mathf.Abs(x) > half || Mathf.Abs(z) > half) continue;
                    tot++; if (on[i, j]) hit++;
                }
            sb.AppendLine(string.Format("coverage |x|,|z| <= {0,3:F0} : {1,5:F1}%  ({2}/{3})", half, 100f * hit / Mathf.Max(1, tot), hit, tot));
        }

        // 关键点
        sb.AppendLine("");
        sb.AppendLine("---- key points: nearest NavMesh distance ----");
        var pts = new Dictionary<string, Vector3>
        {
            { "player_start (0,0)", new Vector3(0, 0.5f, 0) },
            { "spawnFast (-20.5,12.5)", new Vector3(-20.5f, 0.5f, 12.5f) },
            { "spawnTank (22.5,15)", new Vector3(22.5f, 0.5f, 15f) },
            { "spawnBig (0,32)", new Vector3(0f, 0.5f, 32f) },
            { "corner (-39,-39)", new Vector3(-39f, 0.5f, -39f) },
            { "corner (39,39)", new Vector3(39f, 0.5f, 39f) },
            { "edge (-40,0)", new Vector3(-40f, 0.5f, 0f) },
            { "edge (0,-40)", new Vector3(0f, 0.5f, -40f) },
        };
        foreach (var kv in pts)
        {
            NavMeshHit h;
            bool ok = NavMesh.SamplePosition(kv.Value, out h, 50f, NavMesh.AllAreas);
            sb.AppendLine(string.Format("  {0,-24} ok={1}  nearest={2:F2}  at=({3:F1},{4:F1})", kv.Key, ok, ok ? h.distance : -1f, ok ? h.position.x : 0f, ok ? h.position.z : 0f));
        }

        sb.AppendLine("navmesh file: Assets/_Project/Scenes/Gunbond_Main/NavMesh.asset");
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "navprobe.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-10h] DONE");
    }
}