// P2.5-16a 掉落物重做：KayKit 金币堆 + 金色自发光 + 自转浮动 + 点光
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class P2_5_DropV2
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string Mat = "Assets/_Project/Art/Generated/Materials/M_Drop_Material.mat";
    const string Prefab = "Assets/_Project/Prefabs/Pickups/Drop_Material.prefab";

    [MenuItem("Tools/GUNBOND/掉落物 v2 (P2.5-16a)", false, 53)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-16a DropV2 ==");

        // ---- 材质：金色自发光（复用同名，不删不建 -> 保 guid）----
        var mat = AssetDatabase.LoadAssetAtPath<Material>(Mat);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(mat, Mat);
        }
        mat.shader = Shader.Find("Standard");
        mat.color = new Color(1.00f, 0.80f, 0.22f, 1f);
        mat.EnableKeyword("_EMISSION");
        mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        mat.SetColor("_EmissionColor", new Color(1.00f, 0.70f, 0.14f, 1f) * 2.4f);
        mat.SetFloat("_Glossiness", 0.80f);
        mat.SetFloat("_Metallic", 0.55f);
        EditorUtility.SetDirty(mat);
        sb.AppendLine("金色材质 -> " + Mat);

        // ---- prefab：原地改造（保 guid -> 敌人引用不动）----
        var root = PrefabUtility.LoadPrefabContents(Prefab);
        if (root == null) { sb.AppendLine("!! 打不开 " + Prefab); Dump(sb); return; }

        // 清掉旧的 Visual
        for (int i = root.transform.childCount - 1; i >= 0; i--)
        {
            var c = root.transform.GetChild(i);
            if (c.name == "Visual") Object.DestroyImmediate(c.gameObject);
        }
        // 根上的旧 Mesh
        var oldMf = root.GetComponent<MeshFilter>();
        var oldMr = root.GetComponent<MeshRenderer>();
        if (oldMf != null) Object.DestroyImmediate(oldMf);
        if (oldMr != null) Object.DestroyImmediate(oldMr);

        // 新 Visual：KayKit coin_stack_small
        var coin = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/coin_stack_small.obj");
        if (coin == null) { sb.AppendLine("!! 缺 coin_stack_small.obj"); PrefabUtility.UnloadPrefabContents(root); Dump(sb); return; }
        var coinMf = coin.GetComponentInChildren<MeshFilter>();
        var vis = new GameObject("Visual");
        vis.transform.SetParent(root.transform, false);
        var vmf = vis.AddComponent<MeshFilter>();
        vmf.sharedMesh = coinMf != null ? coinMf.sharedMesh : null;
        var vmr = vis.AddComponent<MeshRenderer>();
        vmr.sharedMaterial = mat;
        vis.AddComponent<DropSpin>();

        // 缩放：coin_stack_small 原始 0.96x0.48x0.90 -> x1.5 => 1.44x0.72x1.35 有点大
        // 取 1.1 => 1.06 x 0.53 x 0.99，再 + 浮动 0.16 足够醒目
        root.transform.localScale = Vector3.one * 1.1f;

        // 保留 DropItem，调参
        var di = root.GetComponent<DropItem>();
        if (di == null) di = root.AddComponent<DropItem>();
        di.attractDistance = 4.5f;
        di.vacuumSpeed = 9f;
        di.heightFloat = 0.35f;

        // 点光：让掉落物自己照亮周围地面（地面越暗越明显）
        var lt = root.GetComponent<Light>();
        if (lt == null) lt = root.AddComponent<Light>();
        lt.type = LightType.Point;
        lt.color = new Color(1f, 0.82f, 0.36f);
        lt.range = 7f;
        lt.intensity = 2.6f;
        lt.shadows = LightShadows.None;
        lt.renderMode = LightRenderMode.ForceVertex;

        PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();

        // ---- 验证：实例化量尺寸 ----
        var chk = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        var inst = (GameObject)Object.Instantiate(chk);
        var b = new Bounds();
        bool first = true;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        sb.AppendLine(string.Format("新掉落物 世界尺寸 = {0:F2} x {1:F2} x {2:F2} m", b.size.x, b.size.y, b.size.z));
        sb.AppendLine("组件: ");
        foreach (var c in inst.GetComponentsInChildren<Component>(true))
            sb.AppendLine("   " + c.transform.name + " -> " + c.GetType().Name);
        Object.DestroyImmediate(inst);

        // ---- 敌人 dropPrefab 重指（无条件）----
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>(Prefab);
        int repoint = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Enemies" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            var pr = PrefabUtility.LoadPrefabContents(p);
            bool dirty = false;
            foreach (var eh in pr.GetComponentsInChildren<EnemyHealth>(true))
            { eh.dropPrefab = pf; dirty = true; repoint++; }
            if (dirty) PrefabUtility.SaveAsPrefabAsset(pr, p);
            PrefabUtility.UnloadPrefabContents(pr);
        }
        sb.AppendLine("敌人 prefab 重指 = " + repoint);
        AssetDatabase.SaveAssets();
        Dump(sb);
    }
    static void Dump(StringBuilder sb)
    {
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "dropv2_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-16a] DONE");
    }
}