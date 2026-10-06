// P2.5-16b 环境 v4：地砖压深 + 30% 换成泥/木变体砖（同 5x5 脚印，零重叠）+ 删 Inside/Scatter
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EnvV4
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string MatDir = "Assets/_Project/Art/Generated/Materials";
    const float TILE_TOP = 0.1875f;

    [MenuItem("Tools/GUNBOND/环境 v4 地面 (P2.5-16b)", false, 54)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-16b EnvV4 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { sb.AppendLine("!! 没有 ENV_Dungeon"); Dump(sb); return; }
        var tiles = env.transform.Find("Tiles");
        var rail = env.transform.Find("Railing");
        sb.AppendLine("Tiles 子件 = " + (tiles != null ? tiles.childCount.ToString() : "无"));

        // ---- 1) 深色地砖材质（复用同名）----
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Generated")) AssetDatabase.CreateFolder("Assets/_Project/Art", "Generated");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Project/Art/Generated", "Materials");
        var dark = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Tile_Dark.mat");
        if (dark == null)
        {
            dark = new Material(Shader.Find("Standard"));
            AssetDatabase.CreateAsset(dark, MatDir + "/M_Tile_Dark.mat");
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/dungeon_texture.png");
        dark.shader = Shader.Find("Standard");
        if (tex != null) dark.mainTexture = tex;
        dark.color = new Color(0.40f, 0.375f, 0.42f, 1f);   // 深冷石
        dark.SetFloat("_Glossiness", 0.10f);
        dark.SetFloat("_Metallic", 0f);
        dark.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(dark);
        AssetDatabase.SaveAssets();
        sb.AppendLine("地砖深色材质 = " + MatDir + "/M_Tile_Dark.mat  color=" + dark.color);

        // ---- 2) 删 Inside / Scatter（绊脚 + Z-fighting 源头）----
        int del = 0;
        if (rail != null)
            foreach (var nm in new[] { "Inside", "Scatter" })
            {
                var t = rail.Find(nm);
                if (t != null) { Object.DestroyImmediate(t.gameObject); del++; sb.AppendLine("  删除 Railing/" + nm); }
            }
        sb.AppendLine("删除组数 = " + del);

        // ---- 3) 换砖 ~30% + 全部套深色材质 ----
        int swapped = 0, painted = 0;
        if (tiles != null)
        {
            var list = new List<Transform>();
            foreach (Transform c in tiles) list.Add(c);
            for (int i = 0; i < list.Count; i++)
            {
                var cur = list[i];
                if (cur == null) continue;
                var pos = cur.localPosition; var rot = cur.localRotation; var scl = cur.localScale;
                int k = (i * 7) % 10;
                string want = k < 2 ? "floor_dirt_large" : (k < 3 ? "floor_wood_large_dark" : null);
                if (want != null)
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + want + ".obj");
                    if (go != null)
                    {
                        var inst = (GameObject)Object.Instantiate(go, tiles);
                        inst.name = want;
                        inst.transform.localPosition = pos;
                        inst.transform.localRotation = rot;
                        inst.transform.localScale = scl;
                        Object.DestroyImmediate(cur.gameObject);
                        cur = inst.transform;
                        swapped++;
                    }
                }
                foreach (var r in cur.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = dark; painted++; }
            }
        }
        sb.AppendLine("换砖 = " + swapped + " | 套深色材质渲染器 = " + painted);

        // ---- 4) 量地砖面 / 玩家脚（取证：玩家是否陷进地面）----
        float topMin = 9f, topMax = -9f;
        if (tiles != null)
            foreach (Transform c in tiles)
                foreach (var r in c.GetComponentsInChildren<Renderer>(true))
                { topMin = Mathf.Min(topMin, r.bounds.max.y); topMax = Mathf.Max(topMax, r.bounds.max.y); }
        sb.AppendLine(string.Format("地砖顶面 y = {0:F4} .. {1:F4}  (设计值 {2:F4})", topMin, topMax, TILE_TOP));
        var pm = GameObject.FindGameObjectWithTag("Player");
        if (pm != null)
        {
            var smr = pm.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null) sb.AppendLine(string.Format("[取证] Player 蒙皮网格世界 y {0:F3}..{1:F3}  (脚 {0:F3})", smr.bounds.min.y, smr.bounds.max.y));
            else
            {
                Bounds b = default; bool f = true;
                foreach (var r in pm.GetComponentsInChildren<Renderer>(true))
                { if (f) { b = r.bounds; f = false; } else b.Encapsulate(r.bounds); }
                if (!f) sb.AppendLine(string.Format("[取证] Player 包围盒世界 y {0:F3}..{1:F3}", b.min.y, b.max.y));
            }
            sb.AppendLine("[取证] Player 根 pos = " + pm.transform.position);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        Dump(sb);
    }
    static void Dump(StringBuilder sb)
    {
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "envv4_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-16b] DONE");
    }
}