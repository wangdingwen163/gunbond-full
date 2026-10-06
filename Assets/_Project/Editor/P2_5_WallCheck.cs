// P2.5-11b 墙体碰撞体检（纯几何）+ 加装 4 面连续隐形边界 V9
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_WallCheck
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/墙体体检 + 边界 V9 (P2.5-11b)", false, 44)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-11b WallCheck V9 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { sb.AppendLine("!! no ENV_Dungeon"); Dump(sb); return; }

        int nb = 0;
        foreach (var c in env.GetComponentsInChildren<Collider>(true)) if (c.enabled) nb++;
        sb.AppendLine("ENV_Dungeon enabled colliders = " + nb);

        var walls = new List<BoxCollider>();
        foreach (var bc in env.GetComponentsInChildren<BoxCollider>(true))
            if (bc.gameObject.name == "wall") walls.Add(bc);
        sb.AppendLine("wall BoxColliders = " + walls.Count);

        var groups = new Dictionary<string, List<BoxCollider>>();
        foreach (var bc in walls)
        {
            var b = bc.bounds;
            string key;
            if (Mathf.Abs(b.center.z - 40f) < 1f) key = "N(z=+40)";
            else if (Mathf.Abs(b.center.z + 40f) < 1f) key = "S(z=-40)";
            else if (Mathf.Abs(b.center.x - 40f) < 1f) key = "E(x=+40)";
            else if (Mathf.Abs(b.center.x + 40f) < 1f) key = "W(x=-40)";
            else key = "OTHER";
            if (!groups.ContainsKey(key)) groups[key] = new List<BoxCollider>();
            groups[key].Add(bc);
        }
        foreach (var kv in groups)
        {
            bool alongZ = kv.Key.StartsWith("E") || kv.Key.StartsWith("W");
            float lo = 1e9f, hi = -1e9f, tmin = 1e9f, tmax = -1e9f, hmax = -1e9f;
            foreach (var bc in kv.Value)
            {
                var b = bc.bounds;
                float a0 = alongZ ? b.min.z : b.min.x, a1 = alongZ ? b.max.z : b.max.x;
                lo = Mathf.Min(lo, a0); hi = Mathf.Max(hi, a1);
                float t0 = alongZ ? b.min.x : b.min.z, t1 = alongZ ? b.max.x : b.max.z;
                tmin = Mathf.Min(tmin, t0); tmax = Mathf.Max(tmax, t1);
                hmax = Mathf.Max(hmax, b.max.y);
            }
            sb.AppendLine(string.Format("  {0,-10} segs={1,3}  span {2:F2}~{3:F2} (len {4:F2})  thick {5:F2}~{6:F2}  topY {7:F2}",
                kv.Key, kv.Value.Count, lo, hi, hi - lo, tmin, tmax, hmax));
        }

        // 覆盖采样：墙厚中点 39.8
        for (int side = 0; side < 4; side++)
        {
            int miss = 0, tot = 0;
            for (float u = -40f; u <= 40f; u += 0.25f)
            {
                Vector3 p;
                if (side == 0) p = new Vector3(u, 1.0f, 39.8f);
                else if (side == 1) p = new Vector3(u, 1.0f, -39.8f);
                else if (side == 2) p = new Vector3(39.8f, 1.0f, u);
                else p = new Vector3(-39.8f, 1.0f, u);
                tot++;
                bool cov = false;
                foreach (var bc in walls) if (bc.bounds.Contains(p)) { cov = true; break; }
                if (!cov) miss++;
            }
            sb.AppendLine(string.Format("  side{0} 采样(墙厚中点): 未覆盖 {1}/{2}", side, miss, tot));
        }

        // 玩家信息
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            sb.AppendLine("player layer=" + player.layer + "  pos=" + player.transform.position.ToString("F2"));
            foreach (var c in player.GetComponents<Collider>())
                sb.AppendLine("  collider " + c.GetType().Name + " enabled=" + c.enabled + " bounds=" + c.bounds.ToString("F2"));
            foreach (var c in player.GetComponentsInChildren<Collider>(true))
                if (c.transform != player.transform)
                    sb.AppendLine("  child collider " + c.name + " " + c.GetType().Name + " enabled=" + c.enabled + " layer=" + c.gameObject.layer);
            var rb = player.GetComponent<Rigidbody>();
            if (rb != null) sb.AppendLine("  rb kinematic=" + rb.isKinematic + " gravity=" + rb.useGravity + " constraints=" + rb.constraints + " detect=" + rb.collisionDetectionMode + " mass=" + rb.mass);
        }

        // 加装 4 面连续隐形边界（幂等）
        var oldB = env.transform.Find("Boundary");
        if (oldB != null) Object.DestroyImmediate(oldB.gameObject);
        var broot = new GameObject("Boundary");
        broot.transform.SetParent(env.transform, false);
        float inner = 39.5f, thick = 3.0f, height = 2.8f, halfLen = 45f;
        float c2 = inner + thick * 0.5f;
        AddBox(broot.transform, "Boundary_N", new Vector3(0f, height * 0.5f, c2), new Vector3(halfLen * 2f, height, thick));
        AddBox(broot.transform, "Boundary_S", new Vector3(0f, height * 0.5f, -c2), new Vector3(halfLen * 2f, height, thick));
        AddBox(broot.transform, "Boundary_E", new Vector3(c2, height * 0.5f, 0f), new Vector3(thick, height, halfLen * 2f));
        AddBox(broot.transform, "Boundary_W", new Vector3(-c2, height * 0.5f, 0f), new Vector3(thick, height, halfLen * 2f));
        sb.AppendLine("added Boundary: 内表面 @" + inner + " 厚 " + thick + " 高 " + height + " 长 " + (halfLen * 2f) + " (layer 0, 无渲染器, 非导航静态)");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        Dump(sb);
    }

    static void AddBox(Transform parent, string name, Vector3 c, Vector3 s)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = c;
        go.layer = 0;
        var bc = go.AddComponent<BoxCollider>();
        bc.size = s;
    }
    static void Dump(StringBuilder sb)
    {
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "wallcheck.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-11b] DONE");
    }
}