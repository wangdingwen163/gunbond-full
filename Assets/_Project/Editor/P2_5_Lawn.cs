// P2.5-38 墙外改造：删掉矮栏外侧装饰 + 外侧换草坪/杂草；顺便把 13 件新布局存成 CSV
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_Lawn
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string MatDir = "Assets/_Project/Art/Generated/Materials";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float TILE_TOP = 0.1875f;
    const float GRASS_Y = -0.02f;
    const float K = 1.11f;

    [MenuItem("Tools/GUNBOND/墙外换草坪", false, 98)]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();

        // ---- 草坪材质 ----
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Project/Art/Generated", "Materials");
        var grass = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Grass.mat");
        if (grass == null) { grass = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(grass, MatDir + "/M_Grass.mat"); }
        grass.shader = Shader.Find("Standard");
        grass.color = new Color(0.235f, 0.44f, 0.19f, 1f);
        grass.SetFloat("_Glossiness", 0.05f); grass.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(grass); AssetDatabase.SaveAssets();
        sb.AppendLine("草坪材质 -> " + MatDir + "/M_Grass.mat");

        var env = GameObject.Find("ENV_Dungeon");

        // ---- 1) 删掉矮栏外侧的装饰（|coord| > 40）----
        var rail = env.transform.Find("Railing");
        int killed = 0;
        if (rail != null)
        {
            var kill = new List<GameObject>();
            foreach (Transform c in rail)
            {
                if (c.name == "Inside" || c.name == "Scatter" || c.name == "Cover") continue;
                float m = Mathf.Max(Mathf.Abs(c.position.x), Mathf.Abs(c.position.z));
                if (m > 40.2f) kill.Add(c.gameObject);
            }
            foreach (var g in kill) { sb.AppendLine("  删 " + g.name + " @ " + g.transform.position.ToString("F1")); Object.DestroyImmediate(g); killed++; }
        }
        sb.AppendLine("矮栏外侧装饰 删除 = " + killed);

        // ---- 2) FloorBase 换成草坪 ----
        var fb = env.transform.Find("FloorBase");
        if (fb == null) { var g2 = GameObject.Find("FloorBase"); if (g2) fb = g2.transform; }
        if (fb != null)
        {
            int n = 0;
            foreach (var r in fb.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = grass; n++; }
            sb.AppendLine("FloorBase 换草坪 = " + n + " 个渲染器");
        }
        else sb.AppendLine("!! 找不到 FloorBase");

        // ---- 3) 墙外撒杂草/花草（无碰撞）----
        var deco = new GameObject("LawnDeco");
        deco.transform.SetParent(env.transform, false);
        string[] weeds = { "floor_dirt_small_weeds", "floor_tile_small_weeds_A", "floor_tile_small_weeds_B" };
        var rnd = new System.Random(20265);
        int made = 0;
        for (int side = 0; side < 4; side++)
        {
            bool zSide = side < 2; float sgn = (side % 2 == 0) ? 1f : -1f;
            for (int i = 0; i < 10; i++)
            {
                float u = -38f + i * 8.4f + (float)rnd.NextDouble() * 4f - 2f;
                float off = 42.0f + (float)rnd.NextDouble() * 4.5f;
                Vector3 p = zSide ? new Vector3(u, 0, sgn * off) : new Vector3(sgn * off, 0, u);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + weeds[rnd.Next(weeds.Length)] + ".obj");
                if (asset == null) continue;
                var inst = (GameObject)Object.Instantiate(asset, deco.transform);
                inst.name = weeds[rnd.Next(weeds.Length)];
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
                inst.layer = 0;
                inst.transform.localScale = Vector3.one * (1.1f + (float)rnd.NextDouble() * 0.6f);
                inst.transform.rotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
                inst.transform.position = new Vector3(p.x, 0, p.z);
                var b = Union(inst);
                inst.transform.position += new Vector3(0f, GRASS_Y - b.min.y, 0f);
                made++;
            }
        }
        sb.AppendLine("墙外杂草/花草 = " + made);

        // ---- 截图 ----
        Shot(new Vector3(0.55f, 5.6f, -8.1f), new Vector3(0f, 0.9f, 0f), 50f, "lawn_near.png");
        Shot(new Vector3(30f, 12f, -30f), new Vector3(38f, 0f, -38f), 45f, "lawn_edge.png");
        ShotOrtho(new Vector3(0f, 78f, 0f), 46f, "lawn_plan.png");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        File.WriteAllText(Path.Combine(OutDir, "lawn_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());

        // ---- 顺便把 13 件新布局存成 CSV（明天用）----
        var rows = new List<string> {
            "# GUNBOND 新布局（照搬原版 Environment，坐标 x1.11）—— 2026-10-07 待改",
            "name,x,z,rotY,scale,solid",
            "rubble_large,-11.35,-9.41,288,0.90,1",
            "box_stacked,-24.70,9.71,315,2.34,1",
            "table_long,-17.54,-2.05,0,1.00,1",
            "rubble_large,-9.83,12.59,322,0.87,1",
            "keg,-2.96,6.19,0,0.70,1",
            "pillar,11.66,19.61,0,0.85,1",
            "column,32.07,6.58,45,2.50,1",
            "rubble_large,3.91,26.88,45,1.85,1",
            "bed_frame,9.16,8.88,37,1.50,1",
            "table_long,23.02,3.66,0,1.40,1",
            "rubble_half,6.11,-15.82,55,0.90,1",
            "chest_gold,14.49,-3.26,0,2.30,1",
            "bed_floor,-6.08,-23.90,16,1.60,1",
        };
        File.WriteAllText(Path.Combine(Directory.GetParent(Application.dataPath).FullName, "layout_remake.csv"),
            string.Join("\r\n", rows.ToArray()) + "\r\n", new UTF8Encoding(false));
        Debug.Log("[lawn] layout_remake.csv 已写");
        Debug.Log("[lawn] DONE");
        EditorApplication.Exit(0);
    }

    static Bounds Union(GameObject root)
    { bool first = true; Bounds b = default(Bounds);
      foreach (var r in root.GetComponentsInChildren<Renderer>(true)) { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
      if (first) b = new Bounds(root.transform.position, Vector3.one); return b; }
    static void Shot(Vector3 pos, Vector3 tgt, float fov, string file)
    {
        var go = new GameObject("C"); var c = go.AddComponent<Camera>();
        c.fieldOfView = fov; c.transform.position = pos; c.transform.rotation = Quaternion.LookRotation(tgt - pos);
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.1f; c.farClipPlane = 300f;
        int W = 1100, H = 620;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        Debug.Log("[lawn] " + file);
    }
    static void ShotOrtho(Vector3 pos, float size, string file)
    {
        var go = new GameObject("C"); var c = go.AddComponent<Camera>();
        c.orthographic = true; c.orthographicSize = size;
        c.transform.position = pos; c.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.1f; c.farClipPlane = 300f;
        int W = 1200, H = 1200;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        Debug.Log("[lawn] " + file);
    }
}