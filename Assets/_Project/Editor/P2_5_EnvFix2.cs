// P2.5-10g 环境 V7：把隐藏的旧模板 Environment 的碰撞体也关掉（隐形墙根因）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EnvFix2
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/环境修复 V7 (P2.5-10g)", false, 41)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-10g EnvFix V7 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        sb.AppendLine("");
        sb.AppendLine("---- before: roots with enabled colliders ----");
        foreach (var g in scene.GetRootGameObjects())
        {
            int n = 0;
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) if (c.enabled) n++;
            if (n > 0) sb.AppendLine("   " + g.name + "  layer=" + g.layer + "  colliders=" + n);
        }

        int offC = 0, hidR = 0;
        foreach (var g in scene.GetRootGameObjects())
        {
            if (g.name == "ENV_Dungeon") continue;
            string ln = g.name.ToLowerInvariant();
            bool isEnv = ln.Contains("environment") || ln.Contains("env_") || g.layer == 8 || g.layer == 9 || g.layer == 10;
            if (!isEnv) continue;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { if (r.enabled) { r.enabled = false; hidR++; } }
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) { if (c.enabled) { c.enabled = false; offC++; } }
            sb.AppendLine("  HIDDEN [" + g.name + "] layer=" + g.layer);
        }
        sb.AppendLine("hidden renderers=" + hidR + "  disabled colliders=" + offC);

        sb.AppendLine("");
        sb.AppendLine("---- after: roots with enabled colliders ----");
        foreach (var g in scene.GetRootGameObjects())
        {
            int n = 0;
            foreach (var c in g.GetComponentsInChildren<Collider>(true)) if (c.enabled) n++;
            if (n > 0) sb.AppendLine("   " + g.name + "  layer=" + g.layer + "  colliders=" + n);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        File.WriteAllText(Path.Combine(OutDir, "envfix_v7_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[P2.5-10g] DONE");
    }
}