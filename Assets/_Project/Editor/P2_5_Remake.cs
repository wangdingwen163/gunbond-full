// P2.5-37 照搬原版 13 件布局（×1.11）+ 围墙外换草坪（只渲染，不保存）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI;

public static class P2_5_Remake
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string MatDir = "Assets/_Project/Art/Generated/Materials";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float TILE_TOP = 0.1875f;
    const float K = 1.11f;   // 原版 72 -> 我们 80

    class L { public string n; public float x, z, ry, s; public bool solid; }
    static L P(string n, float x, float z, float ry, float s, bool solid = true) { return new L { n = n, x = x, z = z, ry = ry, s = s, solid = solid }; }

    [MenuItem("Tools/GUNBOND/照搬原版布局预演", false, 97)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        var list = Build();
        Replace(list);
        MakeGrassRing();
        Shot(new Vector3(0.55f, 5.6f, -8.1f), new Vector3(0f, 0.9f, 0f), 50f, "rm_nearcam.png");
        Shot(new Vector3(1f, 15f, -22f), new Vector3(0f, 0.9f, 0f), 60f, "rm_oldcam.png");
        ShotOrtho(new Vector3(0f, 72f, 0f), 43f, "rm_plan.png");
        Debug.Log("[rm] DONE (未保存)");
        EditorApplication.Exit(0);
    }

    static List<L> Build()
    {
        // 原版 13 件（不含 Wall/Floor 外壳），坐标 ×K，尺寸按"占地匹配原件 + 高度不超 3.2m"（高件除外）
        return new List<L> {
            P("rubble_large", -10.23f * K,  -8.48f * K, 288f, 0.90f),   // 1 Blox      9.9m
            P("box_stacked",  -22.25f * K,   8.75f * K, 315f, 2.34f),   // 2 Dollhouse ★高件
            P("table_long",   -15.80f * K,  -1.85f * K,   0f, 1.00f),   // 3 Train
            P("rubble_large",  -8.86f * K,  11.34f * K, 322f, 0.87f),   // 4 Robot
            P("keg",           -2.67f * K,   5.58f * K,   0f, 0.70f),   // 5 SpinningTop
            P("pillar",        10.50f * K,  17.67f * K,   0f, 0.85f),   // 8 Clock
            P("column",        28.89f * K,   5.93f * K,  45f, 2.50f),   // 9 Bat
            P("rubble_large",   3.52f * K,  24.22f * K,  45f, 1.85f),   // 10 Drawers   ★高件
            P("bed_frame",      8.25f * K,   8.00f * K,  37f, 1.50f),   // 11 Hearse
            P("table_long",    20.74f * K,   3.30f * K,   0f, 1.40f),   // 12 Firetruck
            P("rubble_half",    5.50f * K, -14.25f * K,  55f, 0.90f),   // 13 Stool
            P("chest_gold",    13.05f * K,  -2.94f * K,   0f, 2.30f),   // 14 Arches
            P("bed_floor",     -5.48f * K, -21.53f * K,  16f, 1.60f),   // 15 DollArm
        };
    }

    static void Replace(List<L> list)
    {
        var env = GameObject.Find("ENV_Dungeon");
        var old = env.transform.Find("Cover");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var cover = new GameObject("Cover"); cover.transform.SetParent(env.transform, false);
        foreach (var p in list)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + p.n + ".obj");
            if (asset == null) { Debug.LogError("[rm] 缺 " + p.n); continue; }
            var inst = (GameObject)Object.Instantiate(asset, cover.transform);
            inst.name = p.n;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Layer0(inst);
            inst.transform.localScale = Vector3.one * p.s;
            inst.transform.rotation = Quaternion.Euler(0f, p.ry, 0f);
            inst.transform.position = new Vector3(p.x, 0f, p.z);
            var b = Union(inst);
            inst.transform.position += new Vector3(0f, TILE_TOP - b.min.y, 0f);
            Solid(inst);
            var b2 = Union(inst);
            Debug.Log(string.Format("[rm] {0,-14} pos=({1,7:F1},{2,7:F1}) ry={3,3:F0} 占地 {4:F1}x{5:F1} 高 {6:F1}",
                p.n, p.x, p.z, p.ry, b2.size.x, b2.size.z, b2.size.y));
        }
    }

    // 围墙外（|x|>33 或 |z|>33 的地砖）换草坪
    static void MakeGrassRing()
    {
        if (!AssetDatabase.IsValidFolder("Assets/_Project/Art/Generated")) AssetDatabase.CreateFolder("Assets/_Project/Art", "Generated");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Project/Art/Generated", "Materials");
        var g = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/M_Grass.mat");
        if (g == null) { g = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(g, MatDir + "/M_Grass.mat"); }
        g.shader = Shader.Find("Standard");
        g.color = new Color(0.235f, 0.44f, 0.19f, 1f);
        g.SetFloat("_Glossiness", 0.05f); g.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(g); AssetDatabase.SaveAssets();
        var env = GameObject.Find("ENV_Dungeon");
        var tiles = env.transform.Find("Tiles");
        int n = 0;
        foreach (Transform c in tiles)
        {
            float ax = Mathf.Abs(c.position.x), az = Mathf.Abs(c.position.z);
            if (ax > 33f || az > 33f) { foreach (var r in c.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = g; n++; } }
        }
        Debug.Log("[rm] 草坪地砖 = " + n);
    }

    static void Solid(GameObject w)
    {
        Bounds lb = default(Bounds); bool first = true;
        foreach (var r in w.GetComponentsInChildren<Renderer>(true))
        { if (r is ParticleSystemRenderer) continue;
          var b = r.bounds; var cc = b.center; var e = b.extents;
          for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
          { Vector3 q = w.transform.InverseTransformPoint(cc + new Vector3(e.x * sx, e.y * sy, e.z * sz)); if (first) { lb = new Bounds(q, Vector3.zero); first = false; } else lb.Encapsulate(q); } }
        if (first) return;
        var bc = w.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size;
        var ob = w.AddComponent<NavMeshObstacle>(); ob.shape = NavMeshObstacleShape.Box; ob.center = lb.center; ob.size = lb.size; ob.carving = true;
    }
    static void Layer0(GameObject go) { go.layer = 0; foreach (Transform t in go.transform) Layer0(t.gameObject); }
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
        Debug.Log("[rm] " + file);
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
        Debug.Log("[rm] " + file);
    }
}