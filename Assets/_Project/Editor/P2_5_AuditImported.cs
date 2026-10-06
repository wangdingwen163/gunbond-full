// P2.5-14a _Imported 引用审计（只读，不删除任何资产）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class P2_5_AuditImported
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/_Imported 引用审计 (P2.5-14a)", false, 47)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-14a _Imported 引用审计（只读）==");

        var importedAll = new HashSet<string>();
        var importedAssets = new List<string>();
        foreach (var g in AssetDatabase.FindAssets("", new[] { "Assets/_Imported" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (string.IsNullOrEmpty(p)) continue;
            importedAll.Add(p);
            if (!AssetDatabase.IsValidFolder(p)) importedAssets.Add(p);
        }
        sb.AppendLine("_Imported 资产(非文件夹) = " + importedAssets.Count);

        var used = new HashSet<string>();
        int nOuter = 0;
        foreach (var g in AssetDatabase.FindAssets("", new[] { "Assets" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            if (string.IsNullOrEmpty(p)) continue;
            if (p.StartsWith("Assets/_Imported")) continue;
            if (AssetDatabase.IsValidFolder(p)) continue;
            nOuter++;
            foreach (var d in AssetDatabase.GetDependencies(p, false)) used.Add(d);
        }
        sb.AppendLine("外部资产扫描数 = " + nOuter);

        var refList = new List<string>();
        var freeList = new List<string>();
        foreach (var p in importedAssets)
        {
            bool underResources = p.Contains("/Resources/");
            if (used.Contains(p) || underResources) refList.Add(p);
            else freeList.Add(p);
        }
        sb.AppendLine("被引用 = " + refList.Count + " | 无引用(可删候选, 已排除 Resources) = " + freeList.Count);
        sb.AppendLine("");
        sb.AppendLine("---- 被引用的 _Imported 资产（全列）----");
        refList.Sort();
        foreach (var p in refList) sb.AppendLine("  " + p);

        // 按顶层子目录聚合
        sb.AppendLine("");
        sb.AppendLine("---- 按 _Imported 子目录聚合（可删 / 被引用）----");
        var agg = new Dictionary<string, int[]>();
        System.Action<string, bool> add = (p, isRef) =>
        {
            string rel = p.Substring("Assets/_Imported/".Length);
            int slash = rel.IndexOf('/');
            string top = slash < 0 ? "(root)" : rel.Substring(0, slash);
            if (!agg.ContainsKey(top)) agg[top] = new int[2];
            if (isRef) agg[top][0]++; else agg[top][1]++;
        };
        foreach (var p in refList) add(p, true);
        foreach (var p in freeList) add(p, false);
        foreach (var kv in agg)
            sb.AppendLine(string.Format("  {0,-24} 被引用 {1,5}  可删 {2,5}", kv.Key, kv.Value[0], kv.Value[1]));

        sb.AppendLine("");
        sb.AppendLine("---- 可删候选：按子目录 top8 抽样（每目录前 6 个）----");
        var byTop = new Dictionary<string, List<string>>();
        foreach (var p in freeList)
        {
            string rel = p.Substring("Assets/_Imported/".Length);
            int slash = rel.IndexOf('/');
            string top = slash < 0 ? "(root)" : rel.Substring(0, slash);
            if (!byTop.ContainsKey(top)) byTop[top] = new List<string>();
            byTop[top].Add(p);
        }
        foreach (var kv in byTop)
        {
            sb.AppendLine("  [" + kv.Key + "] 共 " + kv.Value.Count);
            kv.Value.Sort();
            for (int i = 0; i < Mathf.Min(6, kv.Value.Count); i++) sb.AppendLine("      " + kv.Value[i].Substring("Assets/_Imported/".Length));
        }

        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "imported_audit.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-14a] DONE");
    }
}