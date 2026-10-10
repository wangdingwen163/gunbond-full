// P2.5-43 常驻场件工具：把"地洞 / 雾眼"锚点写进主场景（出怪点坐标从 EnemySpawner.point 读，不写死）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EntranceProps
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/登场-建常驻场件(地洞/雾眼)", false, 46)]
    public static void Build()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // 幂等：先把旧的锚点清掉
        foreach (var a in Object.FindObjectsOfType<EntranceFxAnchor>(true))
            Object.DestroyImmediate(a.gameObject);

        var spawners = Object.FindObjectsOfType<EnemySpawner>(true);
        var pts = new List<Vector3>();
        foreach (var sp in spawners)
        {
            var t = sp.point != null ? sp.point.transform : sp.transform;
            bool dup = false;
            foreach (var q in pts) if ((q - t.position).sqrMagnitude < 1f) dup = true;
            if (!dup) pts.Add(t.position);
        }

        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-43 常驻场件锚点 ==");
        sb.AppendLine("EnemySpawner 数 = " + spawners.Length + "   去重后的出怪点 = " + pts.Count);
        foreach (var p in pts) sb.AppendLine("  出怪点 " + p.ToString("F2"));

        if (pts.Count == 0)
        {
            sb.AppendLine("!! 没找到出怪点，放弃");
            File.WriteAllText(Path.Combine(OutDir, "entrance_props_report.txt"), sb.ToString(), new UTF8Encoding(false));
            Debug.LogError("[P2.5-43] 场景里没找到 EnemySpawner / point");
            return;
        }

        // 西 = x 最小 → 破土（地洞）；北 = z 最大 → 雾现（雾眼）
        Vector3 west = pts[0], north = pts[0];
        foreach (var p in pts)
        {
            if (p.x < west.x) west = p;
            if (p.z > north.z) north = p;
        }

        Make("EntranceFxAnchor_Den", west, EntranceFxAnchor.Kind.Den);
        Make("EntranceFxAnchor_FogEye", north, EntranceFxAnchor.Kind.FogEye);

        sb.AppendLine("地洞锚点(西) " + west.ToString("F2"));
        sb.AppendLine("雾眼锚点(北) " + north.ToString("F2"));

        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        sb.AppendLine("场景保存 = " + ok);

        File.WriteAllText(Path.Combine(OutDir, "entrance_props_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-43] 常驻场件锚点已写入场景\n" + sb);
    }

    static void Make(string name, Vector3 p, EntranceFxAnchor.Kind k)
    {
        var go = new GameObject(name);
        go.transform.position = new Vector3(p.x, 0.2f, p.z);
        go.AddComponent<EntranceFxAnchor>().kind = k;
    }
}
