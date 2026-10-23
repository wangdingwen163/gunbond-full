// P2.5-10i NavMesh 重烘 V8：只烘 FloorBase + 墙（临时关掉地砖），覆盖整个 80x80 竞技场
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
#pragma warning disable 0618   // NavigationStatic 已废弃，但本项目仍需按旧 flag 清理
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class P2_5_NavBake
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/NavMesh 重烘 V8 (P2.5-10i)", false, 43)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-10i NavBake V8 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        var ot = NavMesh.CalculateTriangulation();
        sb.AppendLine("OLD navmesh verts=" + ot.vertices.Length + " tris=" + (ot.indices.Length / 3));

        // 1) 清掉全场景 NavigationStatic
        int cleared = 0;
        foreach (var g in scene.GetRootGameObjects())
            foreach (var t in g.GetComponentsInChildren<Transform>(true))
            {
                var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                if ((f & StaticEditorFlags.NavigationStatic) != 0)
                {
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.NavigationStatic);
                    cleared++;
                }
            }
        sb.AppendLine("cleared NavigationStatic: " + cleared);

        // 2) 只标 FloorBase + wall
        int marked = 0;
        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) sb.AppendLine("!! ENV_Dungeon missing");
        else
            foreach (var t in env.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "FloorBase" && t.name != "wall") continue;
                var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, f | StaticEditorFlags.NavigationStatic);
                marked++;
            }
        sb.AppendLine("marked nav-static: " + marked + " (FloorBase + walls)");

        // 3) 烘焙时临时关掉地砖（纯视觉，无碰撞）——上次碎片化的根因
        var tiles = GameObject.Find("Tiles");
        bool tileWas = tiles != null && tiles.activeSelf;
        if (tiles != null) tiles.SetActive(false);
        sb.AppendLine("Tiles disabled during bake = " + (tiles != null));
        UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
        if (tiles != null && tileWas) tiles.SetActive(true);
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();

        // 4) 验证
        var tri = NavMesh.CalculateTriangulation();
        sb.AppendLine("NEW navmesh verts=" + tri.vertices.Length + " tris=" + (tri.indices.Length / 3));
        if (tri.vertices.Length > 0)
        {
            Vector3 mn = tri.vertices[0], mx = tri.vertices[0];
            foreach (var v in tri.vertices) { mn = Vector3.Min(mn, v); mx = Vector3.Max(mx, v); }
            sb.AppendLine(string.Format("NEW bounds: x {0:F2}~{1:F2}  z {2:F2}~{3:F2}", mn.x, mx.x, mn.z, mx.z));
        }

        const float STEP = 2f, LIM = 45f;
        int nx = Mathf.RoundToInt(LIM * 2f / STEP) + 1;
        bool[,] on = new bool[nx, nx];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nx; j++)
            {
                NavMeshHit h;
                on[i, j] = NavMesh.SamplePosition(new Vector3(-LIM + i * STEP, 0.5f, -LIM + j * STEP), out h, 1.5f, NavMesh.AllAreas);
            }
        int[,] lab = new int[nx, nx]; int isl = 0;
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nx; j++)
            {
                if (!on[i, j] || lab[i, j] != 0) continue;
                isl++;
                var q = new Queue<Vector2Int>(); q.Enqueue(new Vector2Int(i, j)); lab[i, j] = isl;
                while (q.Count > 0)
                {
                    var c = q.Dequeue();
                    int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
                    for (int k = 0; k < 4; k++)
                    {
                        int a = c.x + dx[k], b = c.y + dz[k];
                        if (a < 0 || b < 0 || a >= nx || b >= nx) continue;
                        if (on[a, b] && lab[a, b] == 0) { lab[a, b] = isl; q.Enqueue(new Vector2Int(a, b)); }
                    }
                }
            }
        sb.AppendLine("NEW islands=" + isl);
        foreach (float half in new float[] { 20f, 25f, 30f, 35f, 38f, 40f })
        {
            int tot = 0, hit = 0;
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nx; j++)
                {
                    float x = -LIM + i * STEP, z = -LIM + j * STEP;
                    if (Mathf.Abs(x) > half || Mathf.Abs(z) > half) continue;
                    tot++; if (on[i, j]) hit++;
                }
            sb.AppendLine(string.Format("coverage |x|,|z|<={0,3:F0}: {1,5:F1}%", half, 100f * hit / Mathf.Max(1, tot)));
        }
        sb.AppendLine("");
        sb.AppendLine("---- key points ----");
        var pts = new Dictionary<string, Vector3>
        {
            { "player_start(0,0)", new Vector3(0, 0.5f, 0) },
            { "spawnFast(-20.5,12.5)", new Vector3(-20.5f, 0.5f, 12.5f) },
            { "spawnTank(22.5,15)", new Vector3(22.5f, 0.5f, 15f) },
            { "spawnBig(0,32)", new Vector3(0f, 0.5f, 32f) },
            { "edge(-40,0)", new Vector3(-40f, 0.5f, 0f) },
            { "edge(0,-40)", new Vector3(0f, 0.5f, -40f) },
            { "corner(-39,-39)", new Vector3(-39f, 0.5f, -39f) },
        };
        foreach (var kv in pts)
        {
            NavMeshHit h;
            bool ok = NavMesh.SamplePosition(kv.Value, out h, 50f, NavMesh.AllAreas);
            sb.AppendLine(string.Format("  {0,-22} ok={1} nearest={2:F2} at=({3:F1},{4:F1})", kv.Key, ok, ok ? h.distance : -1f, ok ? h.position.x : 0f, ok ? h.position.z : 0f));
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "navbake_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[P2.5-10i] DONE");
    }
}