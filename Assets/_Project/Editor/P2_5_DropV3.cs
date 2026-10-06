// P2.5-20a 掉落物回退成「米粒」样（原始 stone 网格 + 原材质，正常尺寸，去金光）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEngine;

public static class P2_5_DropV3
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string Prefab = "Assets/_Project/Prefabs/Pickups/Drop_Material.prefab";
    const string SrcStone = "Assets/_Imported/VFX/ExplosionEffect/Prefebs/Meshes/stone 01.prefab";
    const float TARGET_H = 0.30f;   // 目标高度 30cm（可见但仍是「米粒」）

    [MenuItem("Tools/GUNBOND/掉落物 v3 米粒 (P2.5-20a)", false, 56)]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-20a DropV3（米粒样）==");
        var stone = AssetDatabase.LoadAssetAtPath<GameObject>(SrcStone);
        if (stone == null) { sb.AppendLine("!! 找不到 " + SrcStone); Dump(sb); return; }
        var smf = stone.GetComponentInChildren<MeshFilter>(true);
        var smr = stone.GetComponentInChildren<MeshRenderer>(true);
        sb.AppendLine("原始 stone 网格 = " + (smf != null && smf.sharedMesh != null ? smf.sharedMesh.name : "<null>"));
        sb.AppendLine("原始 stone 材质 = " + (smr != null && smr.sharedMaterial != null ? smr.sharedMaterial.name : "<null>")
            + "  path=" + (smr != null && smr.sharedMaterial != null ? AssetDatabase.GetAssetPath(smr.sharedMaterial) : "-"));
        // 量原始尺寸
        var tmp = (GameObject)Object.Instantiate(stone);
        Bounds tb = default; bool f = true;
        foreach (var r in tmp.GetComponentsInChildren<Renderer>(true)) { if (f) { tb = r.bounds; f = false; } else tb.Encapsulate(r.bounds); }
        sb.AppendLine(string.Format("原始 stone 包围盒 = {0:F4} x {1:F4} x {2:F4}", tb.size.x, tb.size.y, tb.size.z));
        Object.DestroyImmediate(tmp);

        var root = PrefabUtility.LoadPrefabContents(Prefab);
        if (root == null) { sb.AppendLine("!! 打不开 prefab"); Dump(sb); return; }

        // 重建 Visual
        for (int i = root.transform.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

        var vis = new GameObject("Visual");
        vis.transform.SetParent(root.transform, false);
        var vmf = vis.AddComponent<MeshFilter>();
        vmf.sharedMesh = smf != null ? smf.sharedMesh : null;
        var vmr = vis.AddComponent<MeshRenderer>();
        vmr.sharedMaterial = (smr != null && smr.sharedMaterial != null) ? smr.sharedMaterial : null;

        // 去掉金光/点光
        var lt = root.GetComponent<Light>();
        if (lt != null) Object.DestroyImmediate(lt);
        var ds = root.GetComponentInChildren<DropSpin>(true);
        if (ds != null) Object.DestroyImmediate(ds);

        // 缩放：让整体高度 = TARGET_H
        float scale = 1f;
        if (tb.size.y > 0.0001f) scale = TARGET_H / tb.size.y;
        root.transform.localScale = Vector3.one * scale;

        var di = root.GetComponent<DropItem>();
        if (di == null) di = root.AddComponent<DropItem>();
        di.attractDistance = 4.5f; di.vacuumSpeed = 9f; di.heightFloat = 0.30f;

        PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();

        sb.AppendLine(string.Format("新缩放 = {0:F4}  => 成品高度 {1:F3} m", scale, tb.size.y * scale));
        var chk = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        var inst = (GameObject)Object.Instantiate(chk);
        Bounds b2 = default; bool f2 = true;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) { if (f2) { b2 = r.bounds; f2 = false; } else b2.Encapsulate(r.bounds); }
        sb.AppendLine(string.Format("成品尺寸 = {0:F3} x {1:F3} x {2:F3} m", b2.size.x, b2.size.y, b2.size.z));
        foreach (var c in inst.GetComponentsInChildren<Component>(true)) sb.AppendLine("   组件 " + c.transform.name + " -> " + c.GetType().Name);
        Object.DestroyImmediate(inst);
        Dump(sb);
    }
    static void Dump(StringBuilder sb)
    { Debug.Log(sb.ToString()); File.WriteAllText(Path.Combine(OutDir, "dropv3_report.txt"), sb.ToString(), new UTF8Encoding(false)); Debug.Log("[P2.5-20a] DONE"); }
}