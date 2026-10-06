// P2.5-13b 离线遮挡探针 v2：只统计「玩家可达位置」（用真实碰撞体排除被物件占据的点）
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

    [MenuItem("Tools/GUNBOND/遮挡探针 v2 (P2.5-13b)", false, 46)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-13b Occlusion Probe v2 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        var cam = Camera.main;
        if (cam == null) { sb.AppendLine("!! 没有 Main Camera"); Dump(sb); return; }
        var ct = cam.transform;

        // 只取 ENV_Dungeon/Railing 下的渲染器作为潜在遮挡物（排除地砖/地板/边界）
        var rail = GameObject.Find("ENV_Dungeon");
        var occluders = new List<Renderer>();
        if (rail != null)
        {
            var rn = rail.transform.Find("Railing");
            if (rn != null)
                foreach (var r in rn.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.enabled || r is ParticleSystemRenderer) continue;
                    // 【P2.5-15b】地面铺饰（顶面 <= 0.45m）在数学上遮不住玩家：
                    //   玩家最近 0.5m 处被遮高度 = 顶面 - 0.5*tan(34.3°) = 顶面 - 0.34 <= 0.11 < 脚部采样 0.15
                    if (r.bounds.max.y <= 0.45f) continue;
                    occluders.Add(r);
                }
        }
        sb.AppendLine("occluders (Railing subtree) = " + occluders.Count);

        int total = 0, skipped = 0;
        int[] covered = new int[KEY_Y.Length];
        var worst = new List<string>();

        for (float x = -39f; x <= 39.01f; x += 1f)
            for (float z = -39f; z <= 39.01f; z += 1f)
            {
                // 可达性：用真实碰撞体判断玩家能否站在此处（排除地面/边界）
                Vector3 mid = new Vector3(x, 0.60f, z);
                var hits = Physics.OverlapSphere(mid, 0.5f, ~0, QueryTriggerInteraction.Ignore);
                bool blocked = false;
                foreach (var h in hits)
                {
                    string n = h.gameObject.name;
                    if (n == "ground" || n == "FloorBase" || n.StartsWith("Boundary") || n.StartsWith("floor_tile")) continue;
                    blocked = true; break;
                }
                if (blocked) { skipped++; continue; }

                total++;
                for (int yi = 0; yi < KEY_Y.Length; yi++)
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
                        covered[yi]++;
                        if (yi >= 1 && worst.Count < 20)
                            worst.Add(string.Format("  ({0:F0},{1:F0}) {2} <- {3} (d={4:F2} gap={5:F2})", x, z, KEY_N[yi], hit.transform.parent != null ? hit.transform.parent.name : hit.gameObject.name, hd, pd - hd));
                    }
                }
            }

        sb.AppendLine("reachable samples = " + total + " | skipped(被物件占据) = " + skipped);
        for (int yi = 0; yi < KEY_Y.Length; yi++)
            sb.AppendLine(string.Format("  {0,-6} covered {1,5} / {2} = {3:F2}%", KEY_N[yi], covered[yi], total, 100f * covered[yi] / Mathf.Max(1, total)));
        sb.AppendLine("");
        sb.AppendLine("---- 头/胸被挡样本（前 20）----");
        if (worst.Count == 0) sb.AppendLine("  (无)");
        foreach (var w in worst) sb.AppendLine(w);
        bool pass = covered[2] == 0 && covered[1] * 100f / Mathf.Max(1, total) <= 2f;
        sb.AppendLine("");
        sb.AppendLine(pass ? "VERDICT: PASS (头 0%; 胸 <=2%)" : "VERDICT: FAIL");
        Dump(sb);
    }
    static void Dump(StringBuilder sb)
    {
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "occlusion_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-13b] DONE");
    }
}