// P2.5-35 出 4 份「目标效果」候选：密度 x 相机 两轴（不保存场景）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI;

public static class P2_5_Concept2
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float TILE_TOP = 0.1875f;

    class L { public string n; public float x, z, ry, s; public bool solid; }
    static L P(string n, float x, float z, float ry, float s, bool solid = true) { return new L { n = n, x = x, z = z, ry = ry, s = s, solid = solid }; }

    [MenuItem("Tools/GUNBOND/出 4 份效果候选", false, 95)]
    public static void Run4()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        // 变体：网格步长 / 大件缩放倍率 / 相机距 / fov / 标签
        object[][] vs = {
            new object[]{ 10f, 1.00f, 9.0f, 50f, "v1_适中密度_适中相机" },
            new object[]{  8f, 0.85f, 9.0f, 50f, "v2_高密度_适中相机" },
            new object[]{ 13f, 1.55f, 9.0f, 50f, "v3_低密度_大件更大" },
            new object[]{ 10f, 1.00f, 6.8f, 45f, "v4_适中密度_近相机" },
        };
        for (int i = 0; i < vs.Length; i++)
        {
            float step = (float)vs[i][0], mul = (float)vs[i][1], dist = (float)vs[i][2], fov = (float)vs[i][3];
            string tag = (string)vs[i][4];
            var list = Build(step, mul, i);
            Place(list);
            Vector3 pos = new Vector3(0.55f, dist * 0.62f, -dist * 0.90f);
            Vector3 tgt = new Vector3(0f, 0.9f, 0f);
            Shot(pos, tgt, fov, "c2_v" + (i + 1) + ".png");
            ShotOrtho(new Vector3(0f, 72f, 0f), 42f, "c2_v" + (i + 1) + "_plan.png");
            Debug.Log("[c2] v" + (i + 1) + " " + tag + " 件数=" + list.Count + "  距玩家=" + Vector3.Distance(pos, tgt).ToString("F1") + "m fov=" + fov);
        }
        Debug.Log("[c2] DONE (未保存)");
        EditorApplication.Exit(0);
    }

    static List<L> Build(float step, float mul, int seed)
    {
        var l = new List<L>();
        var rnd = new System.Random(20261007 + seed * 7717);
        var cells = new List<Vector2>();
        for (float x = -35f; x <= 35.01f; x += step)
            for (float z = -35f; z <= 35.01f; z += step)
            {
                if (Mathf.Abs(x) < 9f && Mathf.Abs(z) < 9f) continue;
                var c = new Vector2(x, z);
                if (Vector2.Distance(c, new Vector2(-20.5f, 12.5f)) < 7f) continue;
                if (Vector2.Distance(c, new Vector2(22.5f, 15f)) < 7f) continue;
                if (Vector2.Distance(c, new Vector2(0f, 32f)) < 7f) continue;
                cells.Add(c);
            }
        for (int i = cells.Count - 1; i > 0; i--) { int j = rnd.Next(i + 1); var t = cells[i]; cells[i] = cells[j]; cells[j] = t; }
        string[] bigPool = { "table_long","bed_floor","rubble_half","box_stacked","crates_stacked","barrel_large","keg","table_medium","bed_frame","spikes" };
        float[] bigBase = { 1.20f,       1.30f,      0.70f,        0.60f,        0.90f,           1.00f,        1.00f, 1.30f,        1.10f,     0.85f };
        string[] midPool = { "barrel_small","chest","trunk_medium_A","trunk_medium_B","stool","box_small","barrel_small_stack","trunk_small_A" };
        int take = cells.Count;
        for (int i = 0; i < take; i++)
        {
            var c = cells[i];
            float jx = step * 0.28f;
            float x = c.x + (float)rnd.NextDouble() * jx * 2f - jx;
            float z = c.y + (float)rnd.NextDouble() * jx * 2f - jx;
            int k = rnd.Next(bigPool.Length);
            l.Add(P(bigPool[k], x, z, (float)rnd.NextDouble() * 360f, bigBase[k] * mul));
            int midN = (i % 3 == 0) ? 2 : 1;
            for (int m = 0; m < midN; m++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float r = step * 0.28f + (float)rnd.NextDouble() * 1.6f;
                l.Add(P(midPool[rnd.Next(midPool.Length)], x + Mathf.Cos(a) * r, z + Mathf.Sin(a) * r,
                        (float)rnd.NextDouble() * 360f, (1.05f + (float)rnd.NextDouble() * 0.5f) * mul));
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

    static void Place(List<L> list)
    {
        var env = GameObject.Find("ENV_Dungeon");
        var old = env.transform.Find("Cover");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var cover = new GameObject("Cover"); cover.transform.SetParent(env.transform, false);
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
        Debug.Log("[c2] placed " + ok);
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
        Debug.Log("[c2] " + file);
    }
    static void ShotOrtho(Vector3 pos, float size, string file)
    {
        var go = new GameObject("C"); var c = go.AddComponent<Camera>();
        c.orthographic = true; c.orthographicSize = size;
        c.transform.position = pos; c.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.1f; c.farClipPlane = 300f;
        int W = 1000, H = 1000;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        Debug.Log("[c2] " + file);
    }
}