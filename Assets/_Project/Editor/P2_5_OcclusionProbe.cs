// P2.5-16d 离线遮挡探针 v3：分段统计（边界带 |coord|>=33 硬门槛 / 场内仅报告）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_OcclusionProbe
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    static readonly float[] KEY_Y = { 0.15f, 0.60f, 1.10f };
    static readonly string[] KEY_N = { "foot", "chest", "head" };

    [MenuItem("Tools/GUNBOND/遮挡探针 v3 分段 (P2.5-16d)", false, 46)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-16d Occlusion Probe v3 (分段) ==");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        var cam = Camera.main;
        if (cam == null) { sb.AppendLine("!! 没有 Main Camera"); Dump(sb); return; }
        var ct = cam.transform;
        sb.AppendLine(string.Format("相机 pos={0} rot={1} fov={2:F1}", ct.position, ct.eulerAngles, cam.fieldOfView));

        var env = GameObject.Find("ENV_Dungeon");
        var occluders = new List<Renderer>();
        if (env != null)
            foreach (var r in env.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                if (r.bounds.max.y <= 0.45f) continue;          // 地面/地砖/铺饰（数学上遮不住）
                if (HasAncestorNamed(r.transform, "Boundary")) continue;
                if (HasAncestorNamed(r.transform, "Tiles")) continue;
                occluders.Add(r);
            }
        sb.AppendLine("occluders = " + occluders.Count);

        int totB = 0, totI = 0;
        int[] covB = new int[3], covI = new int[3];
        var worst = new List<string>();
        var blameB = new Dictionary<string, int>();
        var blameI = new Dictionary<string, int>();

        for (float x = -39f; x <= 39.01f; x += 1f)
            for (float z = -39f; z <= 39.01f; z += 1f)
            {
                Vector3 mid = new Vector3(x, 0.60f, z);
                var hits = Physics.OverlapSphere(mid, 0.5f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                foreach (var h in hits)
                {
                    string n = h.gameObject.name;
                    if (n == "ground" || n == "FloorBase" || n.StartsWith("Boundary") || n.StartsWith("floor_")) continue;
                    blocked = true; break;
                }
                bool band = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) >= 33f;
                if (blocked) continue;
                if (band) totB++; else totI++;
                for (int yi = 0; yi < 3; yi++)
                {
                    Vector3 wp = new Vector3(x, KEY_Y[yi], z);
                    Vector3 sp = cam.WorldToScreenPoint(wp);
                    if (sp.z <= 0f) continue;
                    Ray ray = cam.ScreenPointToRay(sp);
                    float pd = Vector3.Dot(wp - ct.position, ct.forward);
                    Renderer hit = null; float hd = 9e9f;
                    foreach (var r in occluders)
                    {
                        float d;
                        if (r.bounds.IntersectRay(ray, out d) && d < pd - 0.02f && d < hd) { hd = d; hit = r; }
                    }
                    if (hit != null)
                    {
                        if (band) covB[yi]++; else covI[yi]++;
                        var blame = band ? blameB : blameI;
                        string bn = hit.transform.parent != null ? hit.transform.parent.name : hit.gameObject.name;
                        if (yi >= 2) blame[bn] = (blame.ContainsKey(bn) ? blame[bn] : 0) + 1;
                        if (!band && yi >= 2 && worst.Count < 15)
                            worst.Add(string.Format("  ({0:F0},{1:F0}) head <- {2} (gap {3:F2})", x, z, hit.transform.parent != null ? hit.transform.parent.name : hit.gameObject.name, pd - hd));
                    }
                }
            }

        sb.AppendLine("");
        sb.AppendLine("---- 边界带 (max(|x|,|z|) >= 33)  [硬门槛] ----");
        sb.AppendLine("  可达采样 = " + totB);
        for (int i = 0; i < 3; i++) sb.AppendLine(string.Format("    {0,-6} {1,5} / {2} = {3:F2}%", KEY_N[i], covB[i], totB, 100f * covB[i] / Mathf.Max(1, totB)));
        sb.AppendLine("---- 场内掩体带 (< 33)  [设计使然, 仅报告] ----");
        sb.AppendLine("  可达采样 = " + totI);
        for (int i = 0; i < 3; i++) sb.AppendLine(string.Format("    {0,-6} {1,5} / {2} = {3:F2}%", KEY_N[i], covI[i], totI, 100f * covI[i] / Mathf.Max(1, totI)));

        if (worst.Count > 0)
        {
            sb.AppendLine("");
            sb.AppendLine("---- 场内头被挡样本（前 15）----");
            foreach (var w in worst) sb.AppendLine(w);
        }

        sb.AppendLine("");
        sb.AppendLine("---- 边界带 头被挡：按遮挡物聚合 ----");
        if (blameB.Count == 0) sb.AppendLine("  (无)");
        else foreach (var kv in blameB) sb.AppendLine(string.Format("  {0,-28} {1}", kv.Key, kv.Value));
        sb.AppendLine("---- 场内 头被挡：按遮挡物聚合（前 8）----");
        var bl = new List<KeyValuePair<string, int>>(blameI); bl.Sort((a, b) => b.Value.CompareTo(a.Value));
        foreach (var kv in bl.GetRange(0, Mathf.Min(8, bl.Count))) sb.AppendLine(string.Format("  {0,-28} {1}", kv.Key, kv.Value));

        bool pass = covB[2] == 0 && covB[1] * 100f / Mathf.Max(1, totB) <= 2f;
        sb.AppendLine("");
        sb.AppendLine(pass ? "VERDICT: PASS (边界带 头 0%; 胸 <=2%)" : "VERDICT: FAIL (边界带被挡)");
        Dump(sb);
    }

    static bool HasAncestorNamed(Transform t, string name)
    {
        int g = 0;
        while (t != null && g < 12) { if (t.name == name) return true; t = t.parent; g++; }
        return false;
    }
    static void Dump(StringBuilder sb)
    {
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "occlusion_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-16d] DONE");
    }
}