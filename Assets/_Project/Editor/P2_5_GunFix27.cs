// P2.5-27 枪挂点再优化：判据 = 相机可见 且 全身渲染包围盒外
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_GunFix27
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/P2.5-27 枪挂点2", false, 72)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        var cam = Camera.main;
        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null, mount = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true)) { if (t.name == "Gun_SpaceRanger_Rifle") rifle = t; if (t.name == "GunMount") mount = t; }
        if (rifle == null || mount == null) { sb.AppendLine("!! 缺 枪/GunMount"); Dump(sb); return; }

        // 身体各部件包围盒（排除枪）
        var parts = new List<Renderer>();
        Bounds body = default; bool f = true;
        foreach (var r in pl.GetComponentsInChildren<Renderer>(true))
        { if (r.transform == rifle || r.transform.IsChildOf(rifle)) continue; parts.Add(r); if (f) { body = r.bounds; f = false; } else body.Encapsulate(r.bounds); }
        sb.AppendLine("身体渲染包围盒 x " + body.min.x.ToString("F2") + ".." + body.max.x.ToString("F2")
            + "  y " + body.min.y.ToString("F2") + ".." + body.max.y.ToString("F2")
            + "  z " + body.min.z.ToString("F2") + ".." + body.max.z.ToString("F2"));
        // 躯干（不含双臂）参考：用 Body/Backpack/Head/Leg 的包围盒
        Bounds torso = default; bool f2 = true;
        foreach (var r in parts)
        {
            var n = r.name;
            if (n.Contains("Body") || n.Contains("Backpack") || n.Contains("Head") || n.Contains("Leg") || n.Contains("Goggles"))
            { if (f2) { torso = r.bounds; f2 = false; } else torso.Encapsulate(r.bounds); }
        }
        if (f2) torso = body;
        sb.AppendLine("躯干(不含手臂)包围盒 x " + torso.min.x.ToString("F2") + ".." + torso.max.x.ToString("F2") + "  y " + torso.min.y.ToString("F2") + ".." + torso.max.y.ToString("F2"));

        var cands = new List<Vector3>();
        for (float x = 0.70f; x <= 1.15f; x += 0.15f)
            for (float y = 1.02f; y <= 1.38f; y += 0.12f)
                for (float z = -0.10f; z <= 0.40f; z += 0.25f)
                    cands.Add(new Vector3(x, y, z));

        int bestVis = -1; float bestClear = -99f; Vector3 bestPos = Vector3.zero;
        var rows = new List<string>();
        foreach (var p in cands)
        {
            rifle.position = p;
            var b = rifle.GetComponent<Renderer>().bounds;
            int vis = CornerVis(cam, b, pl, rifle);
            float clear = Mathf.Max(b.min.x - torso.max.x, b.max.x - torso.max.x, b.min.y - torso.max.y);
            // 我们只要"整体在外"：枪的 AABB 在 x 或 y 上完全超出躯干
            bool fullyOut = (b.min.x >= torso.max.x) || (b.min.y >= torso.max.y);
            rows.Add(string.Format("  {0}  vis={1}/8  躯干外={2}  x间隙={3:F2} 上间隙={4:F2}",
                p.ToString("F2"), vis, fullyOut, b.min.x - torso.max.x, b.min.y - torso.max.y));
            float score = (fullyOut ? 100f : 0f) + vis * 2f + Mathf.Max(b.min.x - torso.max.x, b.min.y - torso.max.y);
            float bestScore = (bestVis < 0) ? -9999f : ((bestClear > 0 ? 100f : 0f) + bestVis * 2f + bestClear);
            if (score > bestScore) { bestScore = score; bestVis = vis; bestPos = p; bestClear = Mathf.Max(b.min.x - torso.max.x, b.min.y - torso.max.y); }
        }
        foreach (var r in rows) sb.AppendLine(r);
        rifle.position = bestPos;
        var fb = rifle.GetComponent<Renderer>().bounds;
        sb.AppendLine("");
        sb.AppendLine("★ 选中 " + bestPos.ToString("F3") + "  vis=" + bestVis + "/8  躯干外 x间隙=" + (fb.min.x - torso.max.x).ToString("F2") + " 上间隙=" + (fb.min.y - torso.max.y).ToString("F2"));
        sb.AppendLine("枪包围盒 x " + fb.min.x.ToString("F2") + ".." + fb.max.x.ToString("F2") + "  y " + fb.min.y.ToString("F2") + ".." + fb.max.y.ToString("F2") + "  z " + fb.min.z.ToString("F2") + ".." + fb.max.z.ToString("F2"));
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        Dump(sb);
    }

    static int CornerVis(Camera cam, Bounds b, GameObject pl, Transform rifle)
    {
        int vis = 0;
        for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
        {
            Vector3 c = b.center + new Vector3(b.extents.x * sx, b.extents.y * sy, b.extents.z * sz);
            Vector3 s2 = cam.WorldToScreenPoint(c);
            if (s2.z <= 0) continue;
            bool blocked = false;
            Vector3 o = cam.transform.position, d = (c - o).normalized; float dist = (c - o).magnitude;
            foreach (var col in pl.GetComponentsInChildren<Collider>(true))
            {
                if (col.transform == rifle || col.transform.IsChildOf(rifle)) continue;
                RaycastHit h;
                if (col.Raycast(new Ray(o, d), out h, dist) && h.distance < dist - 0.02f) { blocked = true; break; }
            }
            if (!blocked) vis++;
        }
        return vis;
    }
    static void Dump(StringBuilder sb) { Debug.Log(sb.ToString()); File.WriteAllText(Path.Combine(OutDir, "gunfix27_report.txt"), sb.ToString(), new UTF8Encoding(false)); Debug.Log("[P2.5-27] DONE"); }
}