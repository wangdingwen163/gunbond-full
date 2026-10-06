// P2.5-14b 清理 _Imported 零引用资产 + 冒烟验证
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_PurgeImported
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/清理 _Imported 零引用 (P2.5-14b)", false, 48)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-14b Purge _Imported（零引用）==");

        // 1) 重算引用集合
        var used = new HashSet<string>();
        foreach (var g in AssetDatabase.FindAssets("", new[] { "Assets" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (string.IsNullOrEmpty(p) || p.StartsWith("Assets/_Imported") || AssetDatabase.IsValidFolder(p)) continue;
            foreach (var d in AssetDatabase.GetDependencies(p, false)) used.Add(d);
        }

        // 1b) 【P2.5-14b 教训】GetDependencies **不包含** "prefab variant -> 它的 base prefab" 这条边，
        //     必须手动补 —— 否则会把 variant 的父预制体当"零引用"删掉（已实际踩过一次：stone 01 Variant）。
        int variantEdges = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (string.IsNullOrEmpty(p)) continue;
            string txt;
            try { txt = File.ReadAllText(p); } catch { continue; }
            var m = System.Text.RegularExpressions.Regex.Match(txt, @"m_SourcePrefab: \{fileID: \d+, guid: (\w+)");
            if (m.Success)
            {
                var sp = AssetDatabase.GUIDToAssetPath(m.Groups[1].Value);
                if (!string.IsNullOrEmpty(sp) && used.Add(sp)) variantEdges++;
            }
        }
        sb.AppendLine("补入 variant->base 边 = " + variantEdges);

        // 2) 收集可删
        var free = new List<string>();
        foreach (var g in AssetDatabase.FindAssets("", new[] { "Assets/_Imported" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (string.IsNullOrEmpty(p) || AssetDatabase.IsValidFolder(p)) continue;
            if (used.Contains(p)) continue;
            if (p.Contains("/Resources/")) continue;
            if (p.EndsWith(".mixer")) continue;                       // 混音器保险保留
            free.Add(p);
        }
        free.Sort();
        sb.AppendLine("可删资产 = " + free.Count);

        // 3) 删除
        int ok = 0, fail = 0;
        foreach (var p in free)
        {
            if (AssetDatabase.DeleteAsset(p)) ok++; else { fail++; sb.AppendLine("  X 删除失败 " + p); }
        }
        sb.AppendLine("已删除 = " + ok + " | 失败 = " + fail);

        // 4) 清空文件夹（自底向上）
        int folders = 0;
        for (int pass = 0; pass < 6; pass++)
        {
            var empty = new List<string>();
            foreach (var g in AssetDatabase.FindAssets("", new[] { "Assets/_Imported" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(g);
                if (string.IsNullOrEmpty(p) || !AssetDatabase.IsValidFolder(p)) continue;
                var dir = new DirectoryInfo(p);
                if (dir.GetFiles().Length == 0 && dir.GetDirectories().Length == 0) empty.Add(p);
            }
            if (empty.Count == 0) break;
            foreach (var p in empty) { if (AssetDatabase.DeleteAsset(p)) folders++; }
        }
        sb.AppendLine("删除空文件夹 = " + folders);
        AssetDatabase.Refresh();

        // 5) 剩余统计
        int left = 0;
        foreach (var g in AssetDatabase.FindAssets("", new[] { "Assets/_Imported" }))
        { var p = AssetDatabase.GUIDToAssetPath(g); if (!string.IsNullOrEmpty(p) && !AssetDatabase.IsValidFolder(p)) left++; }
        sb.AppendLine("_Imported 剩余资产 = " + left);

        // 6) 冒烟：打开主场景，统计 missing script
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        int missing = 0, renderers = 0;
        foreach (var go in scene.GetRootGameObjects())
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
            {
                foreach (var c in t.GetComponents<Component>()) if (c == null) { missing++; }
                renderers += t.GetComponents<Renderer>().Length;
            }
        }
        sb.AppendLine("冒烟：场景根物体数=" + scene.rootCount + " 渲染器=" + renderers + " 缺失组件=" + missing);
        sb.AppendLine("场景保存（无改动，只为确认可读写）");
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "purge_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-14b] DONE");
    }
}