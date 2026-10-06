// P2.5-15a 掉落物可见性：把敌人掉的"灰石头"换成亮色发光小物（克隆模板保留全部玩法组件）
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class P2_5_FixDrops
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string SrcDrop = "Assets/_Imported/Prefabs/Environment/stone 01 Variant.prefab";
    const string NewDir = "Assets/_Project/Prefabs/Pickups";
    const string NewDrop = "Assets/_Project/Prefabs/Pickups/Drop_Material.prefab";
    const string MatDir = "Assets/_Project/Art/Generated/Materials";
    const string NewMat = "Assets/_Project/Art/Generated/Materials/M_Drop_Material.mat";

    [MenuItem("Tools/GUNBOND/掉落物可见性 (P2.5-15a)", false, 50)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-15a FixDrops ==");

        var sh = Shader.Find("Standard");
        // 【P2.5-15a 教训】不要 DeleteAsset + CreateAsset（会换 guid 导致已有引用断链）
        //  -> 改成「存在就复用、不存在才创建」
        var mat = AssetDatabase.LoadAssetAtPath<Material>(NewMat);
        if (mat == null)
        {
            mat = new Material(sh);
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Generated")) AssetDatabase.CreateFolder("Assets/_Project/Art", "Generated");
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Project/Art/Generated", "Materials");
            AssetDatabase.CreateAsset(mat, NewMat);
        }
        mat.shader = sh;
        mat.color = new Color(1.0f, 0.78f, 0.18f, 1f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(0.9f, 0.62f, 0.05f, 1f) * 1.6f);
        mat.SetFloat("_Glossiness", 0.65f);
        EditorUtility.SetDirty(mat);
        sb.AppendLine("bright material -> " + NewMat);

        var src = AssetDatabase.LoadAssetAtPath<GameObject>(SrcDrop);
        if (src == null) { sb.AppendLine("!! 找不到掉落模板 " + SrcDrop); Dump(sb); return; }
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs")) AssetDatabase.CreateFolder("Assets/_Project", "Prefabs");
        if (!AssetDatabase.IsValidFolder(NewDir)) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Pickups");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NewDrop);
        if (prefab == null)
        {
            var inst = (GameObject)Object.Instantiate(src);
            inst.name = "Drop_Material";
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = mat;
            inst.transform.localScale = inst.transform.localScale * 1.45f;
            prefab = PrefabUtility.SaveAsPrefabAsset(inst, NewDrop);
            Object.DestroyImmediate(inst);
        }
        else
        {
            foreach (var r in prefab.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = mat;
            EditorUtility.SetDirty(prefab);
        }
        sb.AppendLine("drop prefab -> " + NewDrop + " (exists=" + (AssetDatabase.LoadAssetAtPath<GameObject>(NewDrop) != null) + ")");

        int repointed = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Enemies" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            var root = PrefabUtility.LoadPrefabContents(p);
            bool dirty = false;
            foreach (var eh in root.GetComponentsInChildren<EnemyHealth>(true))
            {
                eh.dropPrefab = prefab;   // 无条件重指（不受旧值是否为 null 影响）
                dirty = true; repointed++;
            }
            if (dirty) PrefabUtility.SaveAsPrefabAsset(root, p);
            PrefabUtility.UnloadPrefabContents(root);
        }
        sb.AppendLine("repointed enemy prefabs' dropPrefab = " + repointed);
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Dump(sb);
    }
    static void Dump(StringBuilder sb)
    {
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "fixdrops_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-15a] DONE");
    }
}