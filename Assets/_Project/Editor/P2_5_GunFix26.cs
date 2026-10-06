// P2.5-26 枪改挂固定挂点 + 用「相机可见性」自动挑最佳位置
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_GunFix26
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/P2.5-26 枪挂点", false, 71)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        EditorSceneManager.MarkSceneDirty(scene);
        var cam = Camera.main;
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl == null || cam == null) { sb.AppendLine("!! 缺 Player/Camera"); Dump(sb); return; }

        Transform rifle = null, ve = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true)) if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true)) if (t.name == "Visual_Engineer") ve = t;
        if (rifle == null || ve == null) { sb.AppendLine("!! 缺 枪 或 Visual_Engineer"); Dump(sb); return; }
        sb.AppendLine("改挂前: 父=" + rifle.parent.name + " 世界位置=" + rifle.position.ToString("F3") + " 世界旋转=" + rifle.rotation.eulerAngles.ToString("F1"));

        // 建固定挂点（不挂在任何骨骼下 -> 不受动画影响）
        var old = ve.Find("GunMount");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var mount = new GameObject("GunMount");
        mount.transform.SetParent(ve, false);
        mount.transform.localPosition = Vector3.zero;
        mount.transform.localRotation = Quaternion.identity;
        mount.transform.localScale = Vector3.one * (1f / Mathf.Max(0.0001f, ve.lossyScale.x));

        // 保留枪的"世界旋转"（那时枪身是水平的、枪管大致朝 +z），只改位置
        Quaternion keepRot = rifle.rotation;
        rifle.SetParent(mount.transform, true);
        rifle.rotation = keepRot;
        sb.AppendLine("改挂后: 父=" + rifle.parent.name);

        // 用「相机可见性」挑最佳位置（对角色自身碰撞体做遮挡判定）
        Vector3[] cands = {
            new Vector3(0.42f,1.06f,0.34f), new Vector3(0.50f,1.12f,0.22f), new Vector3(0.58f,1.16f,0.10f),
            new Vector3(0.34f,0.98f,0.52f), new Vector3(0.46f,1.22f,0.28f), new Vector3(0.62f,1.02f,0.30f),
            new Vector3(0.30f,1.10f,0.62f), new Vector3(0.66f,1.20f,0.16f) };
        var bodyCols = new List<Collider>();
        foreach (var c in pl.GetComponentsInChildren<Collider>(true)) if (c.transform != rifle && !c.transform.IsChildOf(rifle)) bodyCols.Add(c);

        int best = -1, bestVis = -1; Vector3 bestPos = Vector3.zero;
        for (int i = 0; i < cands.Length; i++)
        {
            rifle.position = cands[i];
            int vis = CornerVis(cam, rifle.GetComponent<Renderer>(), bodyCols);
            sb.AppendLine(string.Format("  候选 {0} pos={1}  相机可见 {2}/8", i, cands[i].ToString("F2"), vis));
            if (vis > bestVis) { bestVis = vis; best = i; bestPos = cands[i]; }
        }
        rifle.position = bestPos;
        sb.AppendLine("选中候选 " + best + " -> " + bestPos.ToString("F3") + "  可见 " + bestVis + "/8");

        var b = rifle.GetComponent<Renderer>().bounds;
        sb.AppendLine("枪 世界包围盒 center=" + b.center.ToString("F3") + " size=" + b.size.ToString("F3"));
        // 身体包围盒对比
        Bounds bb = default; bool f = true;
        foreach (var r in pl.GetComponentsInChildren<Renderer>(true))
        { if (r.transform == rifle || r.transform.IsChildOf(rifle)) continue; if (f) { bb = r.bounds; f = false; } else bb.Encapsulate(r.bounds); }
        sb.AppendLine("身体包围盒 center=" + bb.center.ToString("F3") + " size=" + bb.size.ToString("F3"));
        sb.AppendLine("枪是否伸出身体外: " + (b.max.x > bb.max.x ? "右侧伸出 " + (b.max.x - bb.max.x).ToString("F2") + "m" : "") + (b.max.y > bb.max.y ? " 上方伸出 " + (b.max.y - bb.max.y).ToString("F2") + "m" : ""));

        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        Dump(sb);
    }

    static int CornerVis(Camera cam, Renderer r, List<Collider> body)
    {
        var b = r.bounds; int vis = 0;
        for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
        {
            Vector3 c = b.center + new Vector3(b.extents.x * sx, b.extents.y * sy, b.extents.z * sz);
            Vector3 s2 = cam.WorldToScreenPoint(c);
            if (s2.z <= 0) continue;
            bool blocked = false;
            Vector3 o = cam.transform.position, d = (c - o).normalized; float dist = (c - o).magnitude;
            foreach (var col in body)
            {
                RaycastHit h;
                if (col.Raycast(new Ray(o, d), out h, dist) && h.distance < dist - 0.02f) { blocked = true; break; }
            }
            if (!blocked) vis++;
        }
        return vis;
    }
    static void Dump(StringBuilder sb) { Debug.Log(sb.ToString()); File.WriteAllText(Path.Combine(OutDir, "gunfix26_report.txt"), sb.ToString(), new UTF8Encoding(false)); Debug.Log("[P2.5-26] DONE"); }
}