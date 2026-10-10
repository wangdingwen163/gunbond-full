// P2.5-31 「教程式大地标」3 版：少而大的地标 + 开阔地（学自官方 Environment.prefab）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI;

public static class P2_5_Gen2
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float TILE_TOP = 0.1875f;

    class L { public string n; public float x, z, ry, s; public bool solid; }
    static L P(string n, float x, float z, float ry, float s, bool solid = true) { return new L { n = n, x = x, z = z, ry = ry, s = s, solid = solid }; }

    // 大地标（少而大，间隔 8~14m，自然错落）
    static List<L> Landmarks()
    {
        return new List<L> {
            P("table_long",   -24f, -19f,  18f, 1.30f),   // 5.2m 长 · 1.3m 高
            P("bed_floor",     19f, -23f, 100f, 1.50f),   // 4.5m 长 · 0.8m 高
            P("rubble_large",  -4f,  27f,  12f, 0.52f),   // 4.2m 宽 · 1.8m 高
            P("box_stacked",  -27f,  19f,  40f, 0.55f),   // 1.9m 方 · 1.8m 高
            P("table_long",    25f,  -5f, 292f, 1.15f),
            P("rubble_half",   28f,  17f,  75f, 0.62f),
            P("crates_stacked", -8f, -31f, 128f, 0.72f),
            P("bed_frame",     30f,  31f, 205f, 1.40f),   // 4.2m 长 · 1.5m 高
            P("keg",            9f,  11f, 200f, 0.85f),
            P("barrel_large", -17f, -31f, 340f, 0.85f),
            P("box_stacked",   13f,  -32f, 133f, 0.48f),
            P("rubble_half",  -33f,  -6f,  10f, 0.70f),
        };
    }

    static List<L> Build(int v)
    {
        var l = Landmarks();
        var rnd = new System.Random(20261006 + v * 313);
        // T1: 稀疏 —— 地标 + 少量中等件
        if (v == 1)
        {
            l.Add(P("barrel_small", -21.0f, -21.5f, 30f, 1.20f));
            l.Add(P("chest", -20.5f, -16.5f, 205f, 1.45f));
            l.Add(P("stool", -25.5f, -30.0f, 80f, 1.70f));
            l.Add(P("barrel_small", 21.5f, -19.5f, 130f, 1.20f));
            l.Add(P("trunk_medium_A", 16.0f, -25.5f, 310f, 1.60f));
            l.Add(P("stool", 23.0f, -25.0f, 45f, 1.70f));
            l.Add(P("candle_triple", -3.0f, 24.0f, 0f, 1.40f, false));
            l.Add(P("coin_stack_medium", -6.0f, 30.0f, 0f, 1.50f, false));
            l.Add(P("plate_stack", -29.0f, 21.0f, 0f, 1.40f, false));
            l.Add(P("bottle_A_green", 27.5f, 14.5f, 0f, 1.50f, false));
        }
        // T2: 每处地标成组（+2~3 件中件），共 ~44 件
        else if (v == 2)
        {
            for (int i = 0; i < l.Count; i++)
            {
                var a = l[i];
                int n = 2 + rnd.Next(2);
                for (int k = 0; k < n; k++)
                {
                    float ang = (float)rnd.NextDouble() * Mathf.PI * 2f;
                    float r = 2.2f + (float)rnd.NextDouble() * 1.8f;
                    string[] pool = { "barrel_small", "chest", "trunk_medium_A", "stool", "box_small", "barrel_small_stack" };
                    l.Add(P(pool[rnd.Next(pool.Length)], a.x + Mathf.Cos(ang) * r, a.z + Mathf.Sin(ang) * r, (float)rnd.NextDouble() * 360f, 1.1f + (float)rnd.NextDouble() * 0.6f));
                }
            }
            for (int i = 0; i < 16; i++)
                l.Add(P(new[] { "candle_triple", "coin_stack_small", "plate_stack", "bottle_B_brown", "plate_food_A", "candle_melted" }[rnd.Next(6)],
                    -34f + (float)rnd.NextDouble() * 68f, -34f + (float)rnd.NextDouble() * 68f, 0f, 1.4f, false));
        }
        // T3: 地标 + 小件自然散点（小件全部 <=0.9m，不乱）
        else
        {
            for (int i = 0; i < 40; i++)
            {
                float x, z; int g = 0;
                do { x = -34f + (float)rnd.NextDouble() * 68f; z = -34f + (float)rnd.NextDouble() * 68f; g++; }
                while (g < 50 && (Mathf.Sqrt(x * x + z * z) < 11f));
                string[] pool = { "trunk_small_A", "trunk_small_B", "chest", "barrel_small", "box_small", "stool" };
                l.Add(P(pool[rnd.Next(pool.Length)], x, z, (float)rnd.NextDouble() * 360f, 0.9f + (float)rnd.NextDouble() * 0.5f));
            }
            for (int i = 0; i < 24; i++)
                l.Add(P(new[] { "candle_triple", "coin_stack_medium", "plate_stack", "plate_food_B", "bottle_A_green", "plate_small" }[rnd.Next(6)],
                    -34f + (float)rnd.NextDouble() * 68f, -34f + (float)rnd.NextDouble() * 68f, 0f, 1.4f, false));
        }
        return l;
    }

    [MenuItem("Tools/GUNBOND/出 3 版教程式布局", false, 91)]
    public static void Run3()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        for (int v = 1; v <= 3; v++)
        {
            var list = Build(v);
            Place(list);
            RenderOrtho(Path.Combine(OutDir, "t" + v + "_plan.png"));
            RenderGame(Path.Combine(OutDir, "t" + v + "_game.png"));
            Debug.Log("[g2] variant " + v + " 件数=" + list.Count);
        }
        Debug.Log("[g2] DONE (未保存场景)");
        EditorApplication.Exit(0);
    }

    static void Place(List<L> list)
    {
        var env = GameObject.Find("ENV_Dungeon");
        var old = env.transform.Find("Cover");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var cover = new GameObject("Cover"); cover.transform.SetParent(env.transform, false);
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
        }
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

    static Camera MakeCam() { var go = new GameObject("GenCam"); return go.AddComponent<Camera>(); }
    static void Shot(Camera c, int W, int H, string file)
    {
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
    }
    static void RenderOrtho(string file)
    {
        var c = MakeCam();
        c.orthographic = true; c.orthographicSize = 42f;
        c.transform.position = new Vector3(0f, 70f, 0f); c.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.1f; c.farClipPlane = 200f;
        Shot(c, 1100, 1100, file); Object.DestroyImmediate(c.gameObject);
        Debug.Log("[g2] " + file);
    }
    static void RenderGame(string file)
    {
        var c = MakeCam();
        c.fieldOfView = 60f;
        c.transform.position = new Vector3(1f, 15f, -22f); c.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.1f; c.farClipPlane = 300f;
        Shot(c, 1100, 620, file); Object.DestroyImmediate(c.gameObject);
        Debug.Log("[g2] " + file);
    }
}