// P2.5-45 绕行代价审计（只读）：量每件的「可见 / 碰撞 / 障碍」三套占地，以及件间缝隙
// ★ 只读取，绝不 SaveScene
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class P2_5_DetourAudit
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float WALL = 39.5f;

    class It
    {
        public string name;
        public Rect vis, col;               // XZ 矩形（min/max）
        public Vector2 obsSize;             // NavMeshObstacle 世界尺寸
        public bool hasObs; public string colT = "-";
        public float gapWall; public float gapNearest = 9999f; public string nearest = "-";
        public float visA { get { return vis.width * vis.height; } }
        public float colA { get { return col.width * col.height; } }
    }

    [MenuItem("Tools/GUNBOND/布局-绕行代价审计(只读)", false, 48)]
    public static void Audit()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 不保存

        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-45 绕行代价审计（只读）==");

        // ---- 玩家碰撞直径（判断"能不能过"） ----
        float playerDia = 0f;
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null)
        {
            var cols = pl.GetComponentsInChildren<Collider>(true);
            foreach (var c in cols)
                playerDia = Mathf.Max(playerDia, Mathf.Max(c.bounds.size.x, c.bounds.size.z));
            sb.AppendLine("玩家: " + pl.name + "  碰撞体 " + cols.Length + " 个  水平直径 = " + playerDia.ToString("F2") + " m");
        }

        // ---- 敌人 Agent 半径（决定 NavMesh 的可用宽度） ----
        float agentR = 0f;
        var ags = Object.FindObjectsOfType<NavMeshAgent>(true);
        if (ags.Length > 0) { agentR = ags[0].radius; sb.AppendLine("敌人 NavMeshAgent: " + ags.Length + " 个  半径 = " + agentR.ToString("F2") + " m"); }
        else sb.AppendLine("敌人 NavMeshAgent: 未找到");

        sb.AppendLine("可通行最小缝宽(玩家) = " + (playerDia).ToString("F2") + " m   敌人绕行所需 = " + (2f * agentR).ToString("F2") + " m");
        sb.AppendLine();

        var env = GameObject.Find("ENV_Dungeon");
        var cover = env != null ? env.transform.Find("Cover") : null;
        var list = new List<It>();
        if (cover == null) sb.AppendLine("!! 没找到 ENV_Dungeon/Cover");
        else
        {
            foreach (Transform c in cover)
            {
                var it = new It(); it.name = c.name;
                var vis = BoundsOf<Renderer>(c.gameObject);
                var col = BoundsOf<Collider>(c.gameObject);
                it.vis = new Rect(vis.min.x, vis.min.z, vis.size.x, vis.size.z);
                it.col = col.size.sqrMagnitude > 0f ? new Rect(col.min.x, col.min.z, col.size.x, col.size.z) : it.vis;

                var bc = c.GetComponent<BoxCollider>();
                if (bc != null) it.colT = "BoxCollider";
                else { var mc = c.GetComponent<MeshCollider>(); if (mc != null) it.colT = "MeshCollider"; }

                var ob = c.GetComponent<NavMeshObstacle>();
                if (ob != null)
                {
                    it.hasObs = true;
                    var s = c.lossyScale;
                    it.obsSize = new Vector2(Mathf.Abs(ob.size.x * s.x), Mathf.Abs(ob.size.z * s.z));
                }

                // 到墙
                it.gapWall = Mathf.Min(WALL - it.col.xMax, WALL + it.col.xMin, WALL - it.col.yMax, WALL + it.col.yMin);
                list.Add(it);
            }
        }

        // 件间最近缝（矩形间最短距离）
        for (int i = 0; i < list.Count; i++)
            for (int j = 0; j < list.Count; j++)
            {
                if (i == j) continue;
                float d = RectGap(list[i].col, list[j].col);
                if (d < list[i].gapNearest) { list[i].gapNearest = d; list[i].nearest = list[j].name; }
            }

        var byCol = new List<It>(list);
        byCol.Sort((a, b) => b.colA.CompareTo(a.colA));

        sb.AppendLine("---- 按【碰撞占地】排序（= 要绕多远） ----");
        sb.AppendLine("占排序 | 碰撞占地 | 可见占地 | 碰撞/可见 | 碰撞长×宽 | 可见长×宽 | 障碍尺寸 | 碰撞体 | 到墙 | 最近件缝 | 位置");
        for (int i = 0; i < byCol.Count; i++)
        {
            var it = byCol[i];
            sb.AppendLine(string.Format(
                "{0,2}. {1,6:F1} m² | {2,5:F1} m² | {3,5:F2}x | {4,4:F1}x{5,4:F1} | {6,4:F1}x{7,4:F1} | {8} | {9} | {10,5:F1} | {11,5:F1} ({12}) | ({13:F1},{14:F1})",
                i + 1, it.colA, it.visA, it.visA > 0 ? it.colA / it.visA : 0f,
                it.col.width, it.col.height, it.vis.width, it.vis.height,
                it.hasObs ? (it.obsSize.x.ToString("F1") + "x" + it.obsSize.y.ToString("F1")) : "无",
                it.colT, it.gapWall,
                it.gapNearest < 9000f ? it.gapNearest : 0f, it.nearest, it.col.center.x, it.col.center.y));
        }

        // 缝隙告警
        sb.AppendLine();
        sb.AppendLine("---- 缝隙告警（玩家过不去 = 必须绕） ----");
        int tight = 0;
        for (int i = 0; i < list.Count; i++)
            for (int j = i + 1; j < list.Count; j++)
            {
                float d = RectGap(list[i].col, list[j].col);
                if (d < playerDia)
                {
                    tight++;
                    sb.AppendLine(string.Format("  {0,5:F2} m 缝 | {1}  ←→  {2}   ({3})",
                        d, list[i].name, list[j].name, d < 0.05f ? "重叠/贴合" : (d < playerDia * 0.5f ? "几乎封死" : "过不去")));
                }
            }
        if (tight == 0) sb.AppendLine("  无（所有件间净缝 >= 玩家直径）");

        // 贴墙告警
        sb.AppendLine();
        sb.AppendLine("---- 到墙净距 ----");
        foreach (var it in list)
            sb.AppendLine(string.Format("  {0,5:F1} m | {1}", it.gapWall, it.name));

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "detour_audit.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-45] 绕行审计完成\n" + sb.ToString());
        // ★ 绝不 SaveScene
    }

    static float RectGap(Rect a, Rect b)
    {
        float dx = Mathf.Max(0f, Mathf.Max(a.xMin, b.xMin) - Mathf.Min(a.xMax, b.xMax));
        float dz = Mathf.Max(0f, Mathf.Max(a.yMin, b.yMin) - Mathf.Min(a.yMax, b.yMax));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    static Bounds BoundsOf<T>(GameObject root) where T : Component
    {
        bool first = true; Bounds b = default(Bounds);
        foreach (var c in root.GetComponentsInChildren<T>(true))
        {
            var r = c as Renderer; if (r != null && r is ParticleSystemRenderer) continue;
            var cl = c as Collider; if (cl != null && cl.isTrigger) continue;
            if (first) { b = r != null ? r.bounds : cl.bounds; first = false; }
            else b.Encapsulate(r != null ? r.bounds : cl.bounds);
        }
        if (first) b = new Bounds(root.transform.position, Vector3.zero);
        return b;
    }
}
