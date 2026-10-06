// P2.5-22 非对称分区布局（学习自：Level Design Book 空间层级 / Fortnite 密度与通道 / Epic 负空间）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI;

public static class P2_5_Layout22
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const float TILE_TOP = 0.1875f;

    struct P { public string n; public float x, z, ry, s; public bool solid;
        public P(string N, float X, float Z, float RY, float S, bool SOL) { n=N; x=X; z=Z; ry=RY; s=S; solid=SOL; } }

    // ① 酒馆残骸 (-24,-24) 最密 = 地标
    static readonly P[] A = {
        new P("table_long",-26.5f,-20.0f,18,1.30f,true), new P("table_long",-21.8f,-24.6f,104,1.30f,true),
        new P("table_medium",-27.6f,-25.8f,42,1.20f,true),
        new P("stool",-24.1f,-18.3f,206,1.70f,true), new P("stool",-28.4f,-21.4f,77,1.70f,true),
        new P("stool",-19.9f,-22.7f,318,1.70f,true), new P("stool",-23.3f,-27.1f,132,1.70f,true),
        new P("barrel_large",-29.8f,-17.2f,27,0.72f,true), new P("barrel_small_stack",-18.4f,-19.6f,352,0.82f,true),
        new P("trunk_large_A",-30.2f,-26.8f,96,1.10f,true), new P("trunk_large_C",-16.6f,-26.2f,268,1.10f,true),
        new P("keg",-29.2f,-22.6f,140,0.60f,true),
        new P("candle_triple",-26.0f,-21.2f,0,1.20f,false), new P("candle_triple",-22.6f,-25.3f,0,1.20f,false),
        new P("plate_food_A",-25.3f,-19.5f,0,1.20f,false), new P("plate_food_B",-20.7f,-23.5f,0,1.20f,false),
        new P("plate_small",-27.9f,-24.3f,0,1.20f,false), new P("bottle_A_green",-30.6f,-20.9f,0,1.30f,false),
        new P("bottle_B_brown",-19.3f,-25.9f,0,1.30f,false), new P("coin_stack_small",-28.9f,-18.4f,0,1.40f,false),
        // 【P2.5-23】补大体量，把酒馆从「最弱区」拉起来
        new P("crates_stacked",-31.0f,-30.0f,34,0.62f,true), new P("crates_stacked",-17.2f,-31.0f,118,0.62f,true),
        new P("barrel_large",-30.4f,-29.0f,205,0.78f,true), new P("table_medium",-25.8f,-15.6f,72,1.20f,true),
        new P("stool",-27.4f,-17.6f,12,1.70f,true), new P("stool",-24.2f,-17.8f,150,1.70f,true),
        new P("box_stacked",-18.4f,-16.4f,290,0.48f,true) };

    // 【P2.5-23】中央祭祀圈（纯扁平氛围件, 零碰撞 -> 给负空间一个「视觉引导」，不挡动线）
    static readonly P[] CTR = {
        new P("candle_triple",4.2f,0f,0,1.20f,false), new P("candle_triple",-4.2f,0f,0,1.20f,false),
        new P("candle_triple",0f,4.2f,0,1.20f,false), new P("candle_triple",0f,-4.2f,0,1.20f,false),
        new P("coin_stack_medium",3.0f,3.0f,0,1.45f,false), new P("coin_stack_medium",-3.0f,-3.0f,0,1.45f,false),
        new P("plate_small",3.0f,-3.0f,0,1.25f,false), new P("bottle_A_green",-3.0f,3.0f,0,1.30f,false) };

    // ② 货栈 (-25,+25) 高密
    static readonly P[] B = {
        new P("crates_stacked",-28.5f,27.5f,22,0.62f,true), new P("crates_stacked",-23.6f,23.2f,128,0.62f,true),
        new P("crates_stacked",-26.8f,19.4f,72,0.62f,true),
        new P("box_stacked",-20.2f,27.8f,300,0.48f,true), new P("box_stacked",-29.6f,21.6f,158,0.48f,true),
        new P("trunk_large_B",-22.4f,29.6f,64,1.10f,true), new P("trunk_medium_C",-18.9f,22.4f,210,1.50f,true),
        new P("barrel_small",-19.4f,25.3f,-1,1.15f,true), new P("barrel_small",-30.4f,24.9f,88,1.15f,true),
        new P("barrel_small",-25.4f,31.2f,175,1.15f,true), new P("keg",-17.4f,19.2f,42,0.62f,true),
        new P("coin_stack_medium",-24.6f,20.4f,0,1.45f,false), new P("coin_stack_small",-27.4f,24.6f,0,1.45f,false),
        new P("plate_stack",-21.2f,24.2f,0,1.30f,false), new P("bottle_C_green",-30.9f,27.9f,0,1.30f,false) };

    // ③ 兵营 (+25,-24) 中密
    static readonly P[] C = {
        new P("bed_floor",24.6f,-27.4f,96,1.40f,true), new P("bed_floor",29.2f,-22.4f,12,1.40f,true),
        new P("chest",21.4f,-21.6f,204,1.45f,true), new P("chest_gold",28.4f,-29.4f,318,1.20f,true),
        new P("trunk_medium_A",19.8f,-27.6f,66,1.60f,true), new P("stool",26.4f,-19.8f,150,1.70f,true),
        new P("barrel_small",31.2f,-26.4f,240,1.15f,true),
        new P("candle_triple",25.2f,-24.4f,0,1.20f,false), new P("candle_melted",22.6f,-29.6f,0,1.20f,false),
        new P("plate_stack",29.8f,-20.6f,0,1.30f,false) };

    // ④ 石阵 (+26,+26) 低密 + 大体量（地标, 留白）
    static readonly P[] D = {
        new P("pillar",25.4f,25.6f,18,0.92f,true), new P("pillar_decorated",30.6f,29.4f,64,0.92f,true),
        new P("rubble_large",21.6f,30.2f,128,0.52f,true), new P("rubble_half",30.4f,21.8f,240,0.70f,true),
        new P("column",27.8f,20.4f,0,0.85f,true), new P("column",20.6f,24.6f,0,0.85f,true),
        new P("coin_stack_small",24.2f,28.8f,0,1.45f,false) };

    // 中场游离单件（自然分散，非对称）
    static readonly P[] E = {
        new P("barrel_small",11.6f,17.2f,36,1.10f,true), new P("crate_check",0,0,0,1,false),
        new P("trunk_small_A",-12.4f,14.2f,204,1.60f,true), new P("stool",16.8f,-13.4f,88,1.70f,true),
        new P("barrel_small",-14.2f,-9.6f,132,1.10f,true), new P("trunk_small_C",17.4f,7.6f,300,1.60f,true),
        new P("box_small",-8.6f,20.4f,54,1.30f,true), new P("plate_stack",13.2f,-18.6f,0,1.25f,false),
        new P("candle_triple",-6.4f,-19.2f,0,1.20f,false) };

    [MenuItem("Tools/GUNBOND/P2.5-22 分区布局", false, 68)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        var env = GameObject.Find("ENV_Dungeon");
        var old = env.transform.Find("Cover");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var cover = new GameObject("Cover"); cover.transform.SetParent(env.transform, false);

        var spawns = new List<Vector2> { new Vector2(-20.5f,12.5f), new Vector2(22.5f,15f), new Vector2(0f,32f) };
        var placed = new List<Vector3>();
        int madeS = 0, madeD = 0; float maxH = 0; string maxN = "-";
        var warn = new List<string>();

        foreach (var table in new[] { A, B, C, D, E, CTR })
            foreach (var p in table)
            {
                if (p.n == "crate_check") continue;
                // 【P2.5-23】小/中件整体放大 1.25x（鼎文：东西还可以再放大些）；地标件(>=1.5)不动
                float sc = p.s < 1.5f ? p.s * 1.25f : p.s;
                var go = Spawn(p.n, cover.transform, new Vector3(p.x, 0, p.z), p.ry, sc, p.solid, sb);
                if (go == null) continue;
                if (p.solid) { madeS++; placed.Add(new Vector3(p.x, 0, p.z)); } else madeD++;
                var b = Union(go);
                if (b.max.y > maxH) { maxH = b.max.y; maxN = p.n; }
                if (Mathf.Abs(p.x) > 33f || Mathf.Abs(p.z) > 33f) warn.Add("  越界 " + p.n + " (" + p.x + "," + p.z + ")");
                if (p.solid && Mathf.Abs(p.x) < 14f && Mathf.Abs(p.z) < 14f) warn.Add("  实体件侵入中央空场 " + p.n);
                foreach (var s in spawns) if (Vector2.Distance(new Vector2(p.x, p.z), s) < 6f) warn.Add("  压刷怪点 " + p.n);
            }
        sb.AppendLine("实体件 = " + madeS + "  氛围件 = " + madeD);
        sb.AppendLine(string.Format("最高件 = {0} @ {1:F3}m", maxN, maxH));
        // 间距校验
        int tooClose = 0; string closest = "";
        for (int i = 0; i < placed.Count; i++)
            for (int j = i + 1; j < placed.Count; j++)
            { float d = Vector2.Distance(placed[i], placed[j]); if (d < 2.0f) { tooClose++; if (closest == "") closest = string.Format("({0:F1},{1:F1})<->({2:F1},{3:F1}) = {4:F2}m", placed[i].x, placed[i].z, placed[j].x, placed[j].z, d); } }
        sb.AppendLine("实体件间距 <2.0m 的对数 = " + tooClose + "  " + closest);
        if (warn.Count > 0) { sb.AppendLine("!! 告警:"); foreach (var w in warn) sb.AppendLine(w); } else sb.AppendLine("校验: 无越界 / 中央空场干净 / 不压刷怪点");

        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);

        // 截图
        Shot(new Vector3(0f, 30f, -40f), Quaternion.Euler(38f, 0f, 0f), 60f, "v22_wide.png");
        Shot(new Vector3(-26f, 12f, -40f), Look(new Vector3(-26f, 12f, -40f), new Vector3(-24f, 0f, -20f)), 45f, "v22_zoneA.png");
        Shot(new Vector3(12f, 10f, 6f), Look(new Vector3(12f, 10f, 6f), new Vector3(-25f, 0f, 25f)), 45f, "v22_zoneB.png");
        Shot(new Vector3(6f, 9f, -14f), Look(new Vector3(6f, 9f, -14f), new Vector3(26f, 0f, 26f)), 45f, "v22_zoneD.png");
        File.WriteAllText(Path.Combine(OutDir, "layout22_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString()); Debug.Log("[P2.5-22] DONE");
        EditorApplication.Exit(0);
    }

    static Quaternion Look(Vector3 f, Vector3 t) { return Quaternion.LookRotation(t - f); }
    static GameObject Spawn(string name, Transform parent, Vector3 xz, float rotY, float scale, bool solid, StringBuilder sb)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + name + ".obj");
        if (asset == null) { sb.AppendLine("  X 缺 " + name); return null; }
        var inst = (GameObject)Object.Instantiate(asset, parent);
        inst.name = name;
        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        SetLayer0(inst);
        inst.transform.localScale = Vector3.one * scale;
        inst.transform.rotation = Quaternion.Euler(0, rotY, 0);
        var b = Union(inst);
        inst.transform.position += new Vector3(xz.x - b.center.x, TILE_TOP - b.min.y, xz.z - b.center.z);
        if (solid) AddSolid(inst);
        return inst;
    }
    static void AddSolid(GameObject w)
    {
        Bounds lb = default; bool first = true;
        foreach (var r in w.GetComponentsInChildren<Renderer>(true))
        { if (r is ParticleSystemRenderer) continue;
          var b = r.bounds; var cc = b.center; var e = b.extents;
          for (int sx=-1;sx<=1;sx+=2) for (int sy=-1;sy<=1;sy+=2) for (int sz=-1;sz<=1;sz+=2)
          { Vector3 q = w.transform.InverseTransformPoint(cc + new Vector3(e.x*sx,e.y*sy,e.z*sz)); if (first){lb=new Bounds(q,Vector3.zero);first=false;} else lb.Encapsulate(q); } }
        if (first) return;
        var bc = w.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size;
        var ob = w.AddComponent<NavMeshObstacle>(); ob.shape = NavMeshObstacleShape.Box; ob.center = lb.center; ob.size = lb.size; ob.carving = true;
    }
    static void SetLayer0(GameObject go) { go.layer = 0; foreach (Transform t in go.transform) SetLayer0(t.gameObject); }
    static Bounds Union(GameObject root)
    { bool first = true; Bounds b = default;
      foreach (var r in root.GetComponentsInChildren<Renderer>(true)) { if (r is ParticleSystemRenderer) continue; if (first){b=r.bounds;first=false;} else b.Encapsulate(r.bounds); }
      if (first) b = new Bounds(root.transform.position, Vector3.one); return b; }
    static void Shot(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.10f,0.10f,0.12f,1f);
        c.cullingMask=-1; c.nearClipPlane=0.05f; c.farClipPlane=400f;
        int W=1024,H=640; var rt=new RenderTexture(W,H,24,RenderTextureFormat.ARGB32);
        c.targetTexture=rt; c.Render(); RenderTexture.active=rt;
        var tex=new Texture2D(W,H,TextureFormat.RGB24,false); tex.ReadPixels(new Rect(0,0,W,H),0,0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir,file),tex.EncodeToPNG());
        RenderTexture.active=null; c.targetTexture=null; Object.DestroyImmediate(go);
        Debug.Log("[shot] " + file);
    }
}