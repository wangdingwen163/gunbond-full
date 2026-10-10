// P2.5-34 「目标效果图」预演：原版语言的大件地标布局 + 拉近后的相机（不保存场景）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI;

public static class P2_5_Concept
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float TILE_TOP = 0.1875f;

    class L { public string n; public float x, z, ry, s; public bool solid; }
    static L P(string n, float x, float z, float ry, float s, bool solid = true) { return new L { n = n, x = x, z = z, ry = ry, s = s, solid = solid }; }

    [MenuItem("Tools/GUNBOND/目标效果图预演", false, 94)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        var list = Build();
        Place(list);
        Debug.Log("[cpt] 件数=" + list.Count);
        // 1) 新相机（拉近）
        Shot(new Vector3(0.6f, 9f, -13f), new Vector3(0f, 0.9f, 0f), 50f, "cpt_newcam.png");
        // 2) 旧相机（对比）
        Shot(new Vector3(1f, 15f, -22f), new Vector3(0f, 0.9f, 0f), 60f, "cpt_oldcam.png");
        // 3) 俯视全景
        ShotOrtho(new Vector3(0f, 70f, 0f), 42f, "cpt_plan.png");
        Debug.Log("[cpt] DONE (未保存)");
        EditorApplication.Exit(0);
    }

    // 按教程密度（每 ~144㎡ 一件大件）→ 80x80 需要 ~44 件
    static List<L> Build()
    {
        var l = new List<L>();
        var rnd = new System.Random(20261007);
        // 抖动网格：每 ~10m 一格，随机取 44 格（留出自然空档）
        var cells = new List<Vector2>();
        for (float x = -35f; x <= 35.01f; x += 10f)
            for (float z = -35f; z <= 35.01f; z += 10f)
            {
                if (Mathf.Abs(x) < 9f && Mathf.Abs(z) < 9f) continue;         // 中央留白
                var c = new Vector2(x, z);
                if (Vector2.Distance(c, new Vector2(-20.5f, 12.5f)) < 7f) continue;
                if (Vector2.Distance(c, new Vector2(22.5f, 15f)) < 7f) continue;
                if (Vector2.Distance(c, new Vector2(0f, 32f)) < 7f) continue;
                cells.Add(c);
            }
        for (int i = cells.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); var t2 = cells[i]; cells[i] = cells[j]; cells[j] = t2; }
        int take = Mathf.Min(44, cells.Count);
        string[] bigPool = { "table_long","bed_floor","rubble_half","box_stacked","crates_stacked","barrel_large","keg","table_medium","bed_frame","spikes" };
        float[] bigScale = { 1.20f,       1.30f,      0.70f,        0.60f,        0.90f,           1.00f,        1.00f, 1.30f,        1.10f,     0.85f };
        string[] midPool = { "barrel_small","chest","trunk_medium_A","trunk_medium_B","stool","box_small","barrel_small_stack","trunk_small_A" };
        for (int i = 0; i < take; i++)
        {
            var c = cells[i];
            float x = c.x + (float)rnd.NextDouble() * 5f - 2.5f;
            float z = c.y + (float)rnd.NextDouble() * 5f - 2.5f;
            int k = rnd.Next(bigPool.Length);
            l.Add(P(bigPool[k], x, z, (float)rnd.NextDouble() * 360f, bigScale[k]));
            int midN = (i % 3 == 0) ? 2 : 1;
            for (int m = 0; m < midN; m++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float r = 2.6f + (float)rnd.NextDouble() * 2.0f;
                l.Add(P(midPool[rnd.Next(midPool.Length)], x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r,
                        (float)rnd.NextDouble() * 360f, 1.05f + (float)rnd.NextDouble() * 0.5f));
            }
        }
        string[] debris = { "candle_triple","coin_stack_small","coin_stack_medium","plate_stack","plate_food_A","plate_food_B","bottle_A_green","bottle_B_brown","plate_small","candle_melted" };
        for (int i = 0; i < 44; i++)
        {
            float x, z; int g = 0;
            do { x = -36f + (float)rnd.NextDouble() * 72f; z = -36f + (float)rnd.NextDouble() * 72f; g++; }
            while (g < 40 && Mathf.Sqrt(x * x + z * z) < 5f);
            l.Add(P(debris[rnd.Next(debris.Length)], x, z, 0f, 1.2f + (float)rnd.NextDouble() * 0.5f, false));
        }
        return l;
    }

    static List<L> BuildOld()
    {
        var l = new List<L>();
        var rnd = new System.Random(20261007);
        // ===== 大件地标（10~14 件，单件 4~6m）=====
        var big = new List<L> {
            P("table_long",   -24f, -18f,  18f, 1.40f),   // 2.8 x 1.4 x 5.6
            P("bed_floor",     18f, -24f, 100f, 1.50f),   // 2.3 x 0.8 x 4.5
            P("rubble_large",  -2f,  27f,  12f, 0.60f),   // 4.9 x 2.1 x 1.9
            P("bed_frame",     30f,  30f, 205f, 1.40f),   // 2.1 x 1.5 x 4.2
            P("table_long",    26f,  -6f, 292f, 1.30f),   // 2.6 x 1.3 x 5.2
            P("box_stacked",  -27f,  20f,  40f, 0.62f),   // 2.2 x 2.1 x 2.3
            P("rubble_half",   28f,  16f,  75f, 0.70f),   // 2.8 x 2.5 x 2.1
            P("crates_stacked",-9f, -31f, 128f, 0.80f),   // 1.7 x 1.7 x 1.8
            P("keg",            9f,  11f, 200f, 0.90f),   // 1.6 x 1.9 x 1.8
            P("barrel_large", -17f, -31f, 340f, 0.90f),   // 1.6 x 1.8 x 1.6
            P("box_stacked",   13f, -32f, 133f, 0.50f),
            P("rubble_half",  -33f,  -7f,  10f, 0.75f),
            P("table_long",   -32f,  33f,  80f, 1.20f),   // 2.4 x 1.2 x 4.8
            P("pillar_decorated", 33f, -30f, 0f, 1.00f),  // 4m 高：唯一的高地标
        };
        l.AddRange(big);
        // ===== 每处大件旁配 2~3 件中件（1~2m）形成"小场景" =====
        string[] midPool = { "barrel_small","chest","trunk_medium_A","trunk_medium_B","stool","box_small","barrel_small_stack","plate_stack" };
        foreach (var a in big)
        {
            int n = 2 + rnd.Next(2);
            for (int k = 0; k < n; k++)
            {
                float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float r = 2.4f + (float)rnd.NextDouble() * 1.8f;
                l.Add(P(midPool[rnd.Next(midPool.Length)], a.x + Mathf.Cos(ang) * r, a.z + Mathf.Sin(ang) * r,
                        (float)rnd.NextDouble() * 360f, 1.1f + (float)rnd.NextDouble() * 0.5f));
            }
        }
        // ===== 无碰撞碎屑（痕迹）=====
        string[] debris = { "candle_triple","coin_stack_small","coin_stack_medium","plate_stack","plate_food_A","plate_food_B","bottle_A_green","bottle_B_brown","plate_small","candle_melted" };
        for (int i = 0; i < 38; i++)
        {
            float x, z; int g = 0;
            do { x = -36f + (float)rnd.NextDouble() * 72f; z = -36f + (float)rnd.NextDouble() * 72f; g++; }
            while (g < 40 && Mathf.Sqrt(x * x + z * z) < 6f);
            l.Add(P(debris[rnd.Next(debris.Length)], x, z, 0f, 1.2f + (float)rnd.NextDouble() * 0.5f, false));
        }
        return l;
    }

    static void Place(List<L> list)
    {
        var env = GameObject.Find("ENV_Dungeon");
        var old = env.transform.Find("Cover");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var cover = new GameObject("Cover"); cover.transform.SetParent(env.transform, false);
        int ok = 0, sol = 0; float maxH = 0; string maxN = "-";
        foreach (var p in list)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + p.n + ".obj");
            if (asset == null) continue;
            var inst = (GameObject)Object.Instantiate(asset, cover.transform);
            inst.name = p.n;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            Layer0(inst);
            inst.transform.localScale = Vector3.one * Mathf.Max(0.05f, p.s);
            inst.transform.rotation = Quaternion.Euler(0f, p.ry, 0f);
            inst.transform.position = new Vector3(p.x, 0f, p.z);
            var b = Union(inst);
            inst.transform.position += new Vector3(0f, TILE_TOP - b.min.y, 0f);
            if (p.solid) { Solid(inst); sol++; }
            ok++;
            var b2 = Union(inst); if (b2.max.y > maxH) { maxH = b2.max.y; maxN = p.n; }
        }
        Debug.Log("[cpt] placed " + ok + " (实体 " + sol + ") 最高 " + maxN + " @ " + maxH.ToString("F2") + "m");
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
        Debug.Log("[cpt] " + file + "  距玩家=" + Vector3.Distance(pos, tgt).ToString("F1") + "m fov=" + fov);
    }
    static void ShotOrtho(Vector3 pos, float size, string file)
    {
        var go = new GameObject("C"); var c = go.AddComponent<Camera>();
        c.orthographic = true; c.orthographicSize = size;
        c.transform.position = pos; c.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.1f; c.farClipPlane = 300f;
        int W = 1100, H = 1100;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        Debug.Log("[cpt] " + file);
    }
}