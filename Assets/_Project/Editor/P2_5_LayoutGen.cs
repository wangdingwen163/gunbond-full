// P2.5-30 出 6 版布局风格，各渲染一张俯视预览图（不保存场景 -> 磁盘上的布局不变）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI;

public static class P2_5_LayoutGen
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float TILE_TOP = 0.1875f;
    static readonly Vector2[] SPAWNS = { new Vector2(-20.5f,12.5f), new Vector2(22.5f,15f), new Vector2(0f,32f) };

    class L { public string n; public float x, z, ry, s; public bool solid; }

    static readonly string[] HEAVY = { "crates_stacked","box_stacked","trunk_large_A","trunk_large_B","barrel_large","keg","pillar_decorated" };
    static readonly string[] MID   = { "barrel_small","barrel_small_stack","chest","trunk_medium_A","trunk_medium_B","table_medium","box_small","stool" };
    static readonly string[] SMALL = { "trunk_small_A","trunk_small_B","chest","barrel_small","box_small","stool","plate_stack" };
    static readonly string[] DECOR = { "candle_triple","coin_stack_small","coin_stack_medium","plate_stack","plate_food_A","bottle_A_green","bottle_B_brown","plate_small","candle_melted" };

    [MenuItem("Tools/GUNBOND/出 6 版布局预览", false, 90)]
    public static void Run6()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        for (int s = 1; s <= 6; s++)
        {
            var list = Build(s);
            Place(list);
            RenderOrtho(Path.Combine(OutDir, "gen_" + s + ".png"));
            Debug.Log("[gen] style " + s + " 件数=" + list.Count);
        }
        Debug.Log("[gen] DONE (未保存场景)");
        EditorApplication.Exit(0);
    }

    // ---------------- 布局生成 ----------------
    static List<L> Build(int style)
    {
        var L2 = new List<L>();
        var rnd = new System.Random(20261006 + style * 977);
        switch (style)
        {
            case 1: // 四区主题
                Zone(L2, rnd, -24, -24, 4.5f, new[]{"table_long","table_long","table_medium","stool","stool","stool","stool","barrel_large","trunk_large_A"}, 1.0f, 1.5f);
                Zone(L2, rnd, -25, 25, 5.0f, new[]{"crates_stacked","crates_stacked","crates_stacked","box_stacked","box_stacked","barrel_small","barrel_small","trunk_large_B"}, 0.9f, 1.4f);
                Zone(L2, rnd, 25, -24, 4.5f, new[]{"bed_floor","bed_floor","chest","chest_gold","trunk_medium_A","trunk_medium_B","stool"}, 1.1f, 1.6f);
                Zone(L2, rnd, 26, 26, 3.0f, new[]{"column","column","rubble_large","rubble_half"}, 1.0f, 1.4f);
                break;
            case 2: // 环形竞技场
                for (int i = 0; i < 14; i++)
                {
                    float a = i / 14f * Mathf.PI * 2f;
                    float r = 25f + (float)rnd.NextDouble() * 3f;
                    var parts = (i % 3 == 0) ? HEAVY : MID;
                    Zone(L2, rnd, Mathf.Cos(a) * r, Mathf.Sin(a) * r, 2.6f, new[]{ parts[rnd.Next(parts.Length)], parts[rnd.Next(parts.Length)], parts[rnd.Next(parts.Length)] }, 0.9f, 1.5f);
                }
                break;
            case 3: // 对角双区
                Zone(L2, rnd, -26, 26, 7.0f, new[]{"crates_stacked","crates_stacked","crates_stacked","box_stacked","box_stacked","barrel_small","barrel_small","barrel_large","trunk_large_A","trunk_large_C","stool"}, 0.9f, 1.5f);
                Zone(L2, rnd, 26, -26, 7.0f, new[]{"crates_stacked","box_stacked","barrel_small_stack","barrel_large","trunk_medium_A","trunk_medium_B","chest","stool","bed_floor"}, 0.9f, 1.5f);
                for (int i = 0; i < 6; i++)
                    Zone(L2, rnd, (i % 2 == 0 ? 1 : -1) * (12f + (float)rnd.NextDouble() * 6f), (i < 2 ? 1 : -1) * (12f + (float)rnd.NextDouble() * 6f), 1.6f, SMALL, 0.9f, 1.3f);
                break;
            case 4: // 走廊迷宫
                for (int row = -1; row <= 1; row++)
                {
                    float z = row * 18f;
                    for (int i = 0; i < 9; i++)
                    {
                        if (row != 0 && i == 4) continue;                 // 留通道口
                        float x = -32f + i * 8f;
                        string p = (i % 2 == 0) ? "crates_stacked" : (row == 0 ? "barrel_small" : "box_stacked");
                        L2.Add(new L { n = p, x = x + (float)rnd.NextDouble() * 1.6f - 0.8f, z = z + (float)rnd.NextDouble() * 1.6f - 0.8f, ry = (float)rnd.NextDouble() * 360f, s = 0.85f + (float)rnd.NextDouble() * 0.5f, solid = true });
                    }
                }
                for (int i = 0; i < 8; i++)
                    L2.Add(new L { n = MID[rnd.Next(MID.Length)], x = -10f + (float)rnd.NextDouble() * 20f, z = -30f + i * 8.5f, ry = (float)rnd.NextDouble() * 360f, s = 1.0f, solid = true });
                break;
            case 5: // 中央大厅（柱阵地标）
                for (int i = 0; i < 8; i++)
                {
                    float a = i / 8f * Mathf.PI * 2f;
                    L2.Add(new L { n = (i % 2 == 0) ? "column" : "pillar_decorated", x = Mathf.Cos(a) * 8f, z = Mathf.Sin(a) * 8f, ry = (float)rnd.NextDouble() * 360f, s = (i % 2 == 0) ? 1.0f : 0.62f, solid = true });
                }
                for (int i = 0; i < 4; i++)
                    L2.Add(new L { n = "rubble_large", x = (i % 2 == 0 ? 1 : -1) * 4.5f, z = (i < 2 ? 1 : -1) * 4.5f, ry = (float)rnd.NextDouble() * 360f, s = 0.45f, solid = true });
                for (int i = 0; i < 4; i++) { }
                Zone(L2, rnd, -25, -25, 3.5f, HEAVY, 1.0f, 1.5f);
                Zone(L2, rnd, 25, -25, 3.5f, HEAVY, 1.0f, 1.5f);
                Zone(L2, rnd, -25, 25, 3.5f, HEAVY, 1.0f, 1.5f);
                Zone(L2, rnd, 25, 25, 3.5f, HEAVY, 1.0f, 1.5f);
                break;
            default: // 6 自然散点
                for (int i = 0; i < 34; i++)
                {
                    float x, z; int guard = 0;
                    do { x = -32f + (float)rnd.NextDouble() * 64f; z = -32f + (float)rnd.NextDouble() * 64f; guard++; }
                    while (guard < 60 && (Mathf.Sqrt(x * x + z * z) < 13f || NearSpawn(x, z)));
                    int kind = i % 4;
                    var pool = kind == 0 ? HEAVY : (kind == 1 ? MID : SMALL);
                    int n = 2 + rnd.Next(3);
                    for (int k = 0; k < n; k++)
                        L2.Add(new L { n = pool[rnd.Next(pool.Length)], x = x + (float)rnd.NextDouble() * 3f - 1.5f, z = z + (float)rnd.NextDouble() * 3f - 1.5f, ry = (float)rnd.NextDouble() * 360f, s = 0.8f + (float)rnd.NextDouble() * 0.8f, solid = true });
                }
                break;
        }
        // 装饰
        int decorN = style == 6 ? 22 : 14;
        for (int i = 0; i < decorN; i++)
        {
            float x, z; int guard = 0;
            do { x = -34f + (float)rnd.NextDouble() * 68f; z = -34f + (float)rnd.NextDouble() * 68f; guard++; }
            while (guard < 60 && FarFromAll(L2, x, z, 1.6f));
            L2.Add(new L { n = DECOR[rnd.Next(DECOR.Length)], x = x, z = z, ry = 0f, s = 1.0f + (float)rnd.NextDouble() * 0.5f, solid = false });
        }
        return L2;
    }

    static void Zone(List<L> dst, System.Random rnd, float cx, float cz, float spread, string[] parts, float sMin, float sMax)
    {
        foreach (var p in parts)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
            float r = (float)rnd.NextDouble() * spread;
            dst.Add(new L { n = p, x = cx + Mathf.Cos(a) * r, z = cz + Mathf.Sin(a) * r, ry = (float)rnd.NextDouble() * 360f, s = sMin + (float)rnd.NextDouble() * (sMax - sMin), solid = true });
        }
    }
    static bool NearSpawn(float x, float z) { foreach (var s in SPAWNS) if (Vector2.Distance(new Vector2(x, z), s) < 6.5f) return true; return false; }
    static bool FarFromAll(List<L> l, float x, float z, float d) { foreach (var o in l) if (!o.solid && Vector2.Distance(new Vector2(x, z), new Vector2(o.x, o.z)) < d) return true; return false; }

    // ---------------- 落地 ----------------
    static void Place(List<L> list)
    {
        var env = GameObject.Find("ENV_Dungeon");
        var old = env.transform.Find("Cover");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var cover = new GameObject("Cover");
        cover.transform.SetParent(env.transform, false);
        int ok = 0;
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
            if (p.solid) Solid(inst);
            ok++;
        }
        Debug.Log("[gen] placed " + ok);
    }
    static void Solid(GameObject w)
    {
        Bounds lb = default(Bounds); bool first = true;
        foreach (var r in w.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            var b = r.bounds; var cc = b.center; var e = b.extents;
            for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
                { Vector3 q = w.transform.InverseTransformPoint(cc + new Vector3(e.x * sx, e.y * sy, e.z * sz)); if (first) { lb = new Bounds(q, Vector3.zero); first = false; } else lb.Encapsulate(q); }
        }
        if (first) return;
        var bc = w.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size;
        var ob = w.AddComponent<NavMeshObstacle>(); ob.shape = NavMeshObstacleShape.Box; ob.center = lb.center; ob.size = lb.size; ob.carving = true;
    }
    static void Layer0(GameObject go) { go.layer = 0; foreach (Transform t in go.transform) Layer0(t.gameObject); }
    static Bounds Union(GameObject root)
    { bool first = true; Bounds b = default(Bounds);
      foreach (var r in root.GetComponentsInChildren<Renderer>(true)) { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
      if (first) b = new Bounds(root.transform.position, Vector3.one); return b; }

    static void RenderOrtho(string file)
    {
        var cam = Camera.main; var go = new GameObject("TopCam");
        var c = go.AddComponent<Camera>();
        c.orthographic = true; c.orthographicSize = 44f;
        c.transform.position = new Vector3(0f, 70f, 0f);
        c.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.1f; c.farClipPlane = 200f;
        int W = 1100, H = 1100;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        Debug.Log("[gen] render " + file);
    }
}