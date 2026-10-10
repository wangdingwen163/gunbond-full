// P2.5-55 黑边治理落地：① 提亮虚空 ② 提亮+提前雾 ③ 墙外过渡地砖  —— ★ 会 SaveScene
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_VoidLand
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    static readonly Color VoidCol = new Color(0.075f, 0.082f, 0.098f);   // ① 深蓝灰（不再是黑）
    static readonly Color FogCol = new Color(0.085f, 0.095f, 0.115f);    // ② 雾色提亮
    const float FogStart = 22f, FogEnd = 70f;                             // ② 雾提前
    const float RingR0 = 40.3f, RingR1 = 48.5f;                           // ③ 墙外过渡带

    [MenuItem("Tools/GUNBOND/边界-黑边治理落地(①②③)", false, 57)]
    public static void Land()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-55 黑边治理落地（①②③）==");

        // ---- ① 虚空提亮 ----
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Generated/Materials/M_Void.mat");
        if (mat == null) sb.AppendLine("!! 找不到 M_Void.mat");
        else
        {
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", VoidCol);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            sb.AppendLine("① M_Void 颜色 → " + VoidCol);
        }

        // ---- ② 雾 ----
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = FogCol;
        RenderSettings.fogStartDistance = FogStart;
        RenderSettings.fogEndDistance = FogEnd;
        sb.AppendLine("② 雾 = Linear " + FogStart.ToString("F0") + "→" + FogEnd.ToString("F0") + "  色 " + FogCol);

        // ---- ③ 墙外过渡地砖 ----
        var old = GameObject.Find("VoidDirtRing");
        if (old != null) Object.DestroyImmediate(old);
        int n = BuildDirtRing(RingR0, RingR1);
        sb.AppendLine("③ 墙外过渡地砖 = " + n + " 件（环 " + RingR0.ToString("F1") + "~" + RingR1.ToString("F1") + "m）");

        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        sb.AppendLine("场景保存 = " + ok);

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "void_land.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
    }

    static int BuildDirtRing(float r0, float r1)
    {
        var names = new string[] { "floor_dirt_large_rocky", "floor_dirt_large" };
        var probe = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + names[1] + ".obj"));
        var pb = Bounds(probe);
        float tile = Mathf.Max(pb.size.x, pb.size.z);
        Object.DestroyImmediate(probe);
        if (tile <= 0.1f) tile = 4f;

        var root = new GameObject("VoidDirtRing");
        root.transform.position = Vector3.zero;
        int rows = Mathf.Max(1, Mathf.CeilToInt((r1 - r0) / tile));
        int total = 0;

        for (int side = 0; side < 4; side++)
            for (int rr = 0; rr < rows; rr++)
            {
                float ring = r0 + tile * (rr + 0.5f);
                if (ring > r1) break;
                int per = Mathf.Max(2, Mathf.RoundToInt(ring * 2f / tile));
                for (int i = 0; i < per; i++)
                {
                    float t = -1f + 2f * (i + 0.5f) / per;
                    float a = t * ring;
                    Vector3 p;
                    switch (side)
                    {
                        case 0: p = new Vector3(a, 0f, ring); break;
                        case 1: p = new Vector3(ring, 0f, a); break;
                        case 2: p = new Vector3(a, 0f, -ring); break;
                        default: p = new Vector3(-ring, 0f, a); break;
                    }
                    var nm = names[(i + rr + side) % names.Length];
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + nm + ".obj");
                    if (asset == null) continue;
                    var go = (GameObject)Object.Instantiate(asset, root.transform);
                    go.name = "VoidDirt_" + side + "_" + rr + "_" + i;
                    SetLayer0(go);
                    var b0 = Bounds(go);
                    go.transform.localScale = Vector3.one * (tile / Mathf.Max(0.01f, Mathf.Max(b0.size.x, b0.size.z)));
                    go.transform.rotation = Quaternion.Euler(0f, 90f * side, 0f);
                    go.transform.position = p;
                    var b = Bounds(go);
                    go.transform.position += new Vector3(0f, 0.20f - b.min.y, 0f);
                    total++;
                }
            }
        return total;
    }

    static void SetLayer0(GameObject go) { go.layer = 0; foreach (Transform t in go.transform) SetLayer0(t.gameObject); }

    static Bounds Bounds(GameObject root)
    {
        bool first = true; Bounds b = default(Bounds);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
}
