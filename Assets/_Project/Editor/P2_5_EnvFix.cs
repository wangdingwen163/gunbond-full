// P2.5-⑩e 环境 V5：隐藏旧模板 Environment + 用局部空间重算墙碰撞体（不重烘 NavMesh）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EnvFix
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/环境修复 V5（P2.5-⑩e）", false, 39)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-10e EnvFix V5 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        // 1) 隐藏旧模板 Environment（只关渲染，保留碰撞/可回滚）
        int hid = 0; var hitNames = new List<string>();
        foreach (var g in scene.GetRootGameObjects())
        {
            if (g.name == "ENV_Dungeon") continue;
            bool isEnv = g.name.ToLowerInvariant().Contains("environment");
            if (!isEnv)
            {
                int l = g.layer;
                if (l == 9 || l == 8 || l == 10) isEnv = true;   // 未命名的自定义层，疑似旧模板
            }
            if (!isEnv) continue;
            int n = 0;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { if (r.enabled) { r.enabled = false; n++; } }
            sb.AppendLine("  hide [" + g.name + "] layer=" + g.layer + " renderers=" + n);
            hid += n; hitNames.Add(g.name);
        }
        sb.AppendLine("hidden total=" + hid + "  objects=" + string.Join(",", hitNames.ToArray()));

        // 2) 重算墙碰撞体（局部空间 AABB，修正旋转后的错误朝向）
        var env = GameObject.Find("ENV_Dungeon");
        int fixedW = 0;
        if (env != null)
        {
            foreach (Transform c in env.transform)
            {
                if (c.name != "wall") continue;
                var w = c.gameObject;
                foreach (var bc0 in w.GetComponents<BoxCollider>()) Object.DestroyImmediate(bc0);
                Bounds lb = default; bool first = true;
                foreach (var r in w.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is ParticleSystemRenderer) continue;
                    var b = r.bounds; var cc = b.center; var e = b.extents;
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sy = -1; sy <= 1; sy += 2)
                            for (int sz = -1; sz <= 1; sz += 2)
                            {
                                Vector3 p = w.transform.InverseTransformPoint(cc + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                                if (first) { lb = new Bounds(p, Vector3.zero); first = false; } else lb.Encapsulate(p);
                            }
                }
                if (first) continue;
                var bc = w.AddComponent<BoxCollider>();
                bc.center = lb.center; bc.size = lb.size;
                fixedW++;
            }
        }
        sb.AppendLine("wall colliders rebuilt=" + fixedW + " (local-space AABB)");

        // 3) 故意不重烘 NavMesh（已从 git 还原为可用版本）
        sb.AppendLine("NavMesh: NOT rebaked (restored from git)");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "envfix_v5_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[P2.5-10e] DONE");
    }
}