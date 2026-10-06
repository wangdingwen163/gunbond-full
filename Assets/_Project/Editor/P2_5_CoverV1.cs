// P2.5-16c 场内布局：四象限镜像掩体（有碰撞 + NavMeshObstacle 自动挖洞）+ 贴墙无碰撞氛围件
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class P2_5_CoverV1
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const float TILE_TOP = 0.1875f;

    // 每簇一件：名字, dx, dz, rotY, 缩放, 是否实体(有碰撞+挖洞)
    struct P { public string n; public float dx, dz, ry, s; public bool solid;
        public P(string N, float X, float Z, float RY, float S, bool SOLID) { n = N; dx = X; dz = Z; ry = RY; s = S; solid = SOLID; } }

    // 象限 I 的 4 个簇（会被镜像到 4 个象限 => 共 16 簇）
    static readonly P[][] CLUSTERS = new P[][] {
        // 簇 0：锚点 (15,15)  箱堆掩体
        new P[]{ new P("crates_stacked",0,0,0,0.60f,true), new P("barrel_small",2.2f,-0.4f,20,1.10f,true),
                 new P("barrel_small",2.1f,1.3f,-15,1.10f,true), new P("chest",-2.0f,1.5f,90,1.40f,true),
                 new P("candle_triple",0.8f,-2.0f,0,1.25f,false), new P("plate_stack",-2.3f,-1.3f,0,1.25f,false) },
        // 簇 1：锚点 (26,6)  长桌掩体
        new P[]{ new P("table_medium",0,0,0,1.20f,true), new P("stool",1.9f,1.5f,30,1.80f,true),
                 new P("barrel_small_stack",-2.2f,-1.2f,0,0.80f,true), new P("chest",0.2f,-2.1f,180,1.40f,true),
                 new P("candle_triple",2.2f,-1.0f,0,1.25f,false), new P("coin_stack_small",-1.6f,1.7f,0,1.50f,false) },
        // 簇 2：锚点 (8,26)  床板矮掩体
        new P[]{ new P("bed_floor",0,0,90,1.40f,true), new P("trunk_medium_A",1.7f,1.1f,30,1.60f,true),
                 new P("trunk_medium_B",-1.5f,1.4f,-20,1.60f,true),
                 new P("plate_stack",0.9f,-1.9f,0,1.25f,false), new P("candle_triple",-1.2f,-1.9f,0,1.25f,false) },
        // 簇 3：锚点 (28,28)  角落货堆
        new P[]{ new P("crates_stacked",0,0,45,0.60f,true), new P("box_stacked",2.4f,0.7f,-20,0.45f,true),
                 new P("barrel_large",-2.1f,1.0f,0,0.70f,true),
                 new P("coin_stack_medium",1.3f,-2.0f,0,1.50f,false), new P("candle_triple",-1.8f,-1.6f,0,1.25f,false) },
    };

    // 贴墙无碰撞氛围件（|coord| = 35.5，不挡人）
    static readonly string[] DECOR = { "plate_stack", "coin_stack_small", "candle_triple", "bottle_A_green", "plate", "stool" };

    [MenuItem("Tools/GUNBOND/场内布局 v1 (P2.5-16c)", false, 55)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-16c CoverV1 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { sb.AppendLine("!! 没有 ENV_Dungeon"); Dump(sb); return; }

        // 刷怪点（硬编码 = 探针实测值，用于避让校验）
        var spawns = new List<Vector2> { new Vector2(-20.5f, 12.5f), new Vector2(22.5f, 15f), new Vector2(0f, 32f) };

        var old = env.transform.Find("Cover");
        if (old != null) { Object.DestroyImmediate(old.gameObject); sb.AppendLine("清掉旧 Cover"); }
        var cover = new GameObject("Cover");
        cover.transform.SetParent(env.transform, false);

        int made = 0, solid = 0;
        float maxH = 0f; string maxN = "-";
        var warn = new List<string>();

        int[] sx = { 1, 1, -1, -1 }, sz = { 1, -1, 1, -1 };
        for (int q = 0; q < 4; q++)
            for (int ci = 0; ci < CLUSTERS.Length; ci++)
            {
                var cl = CLUSTERS[ci];
                // 锚点 = 簇内第一件的位置基准
                Vector3 anchor = Anchor(ci);
                float ax = anchor.x * sx[q], az = anchor.y * sz[q];
                foreach (var p in cl)
                {
                    float x = ax + p.dx * sx[q];
                    float z = az + p.dz * sz[q];
                    float ry = p.ry * (sx[q] * sz[q] > 0 ? 1f : -1f);
                    var go = Spawn(p.n, cover.transform, new Vector3(x, 0, z), ry, p.s, p.solid, sb);
                    if (go == null) continue;
                    made++;
                    if (p.solid) solid++;
                    var b = Union(go);
                    if (b.max.y > maxH) { maxH = b.max.y; maxN = p.n; }
                    // 校验
                    if (Mathf.Abs(x) > 34f || Mathf.Abs(z) > 34f) warn.Add(string.Format("  越界 {0} ({1:F1},{2:F1})", p.n, x, z));
                    foreach (var s in spawns)
                        if (Vector2.Distance(new Vector2(x, z), s) < 5.5f) warn.Add(string.Format("  压刷怪点 {0} ({1:F1},{2:F1}) 距 {3:F2}m", p.n, x, z, Vector2.Distance(new Vector2(x, z), s)));
                }
            }
        sb.AppendLine("场内件 = " + made + " (其中实体件 " + solid + ")");
        sb.AppendLine(string.Format("场内最高件 = {0} @ {1:F3}m", maxN, maxH));

        // ---- 贴墙氛围件（无碰撞）----
        int dec = 0;
        for (int side = 0; side < 4; side++)
        {
            bool zSide = side < 2;
            float c = (side % 2 == 0) ? 1f : -1f;
            for (int i = 0; i < 6; i++)
            {
                float u = -27.5f + i * 11f;
                Vector3 pos = zSide ? new Vector3(u, 0, c * 35.5f) : new Vector3(c * 35.5f, 0, u);
                float ry = zSide ? (c > 0 ? 180f : 0f) : (c > 0 ? 270f : 90f);
                var go = Spawn(DECOR[(side * 6 + i) % DECOR.Length], cover.transform, pos, ry, 1.0f, false, sb);
                if (go != null) dec++;
            }
        }
        sb.AppendLine("贴墙无碰撞氛围件 = " + dec);
        if (warn.Count > 0) { sb.AppendLine("!! 校验告警:"); foreach (var w in warn) sb.AppendLine(w); }
        else sb.AppendLine("校验: 无越界 / 无压刷怪点 ✅");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        Dump(sb);
    }

    static Vector3 Anchor(int ci)
    {
        if (ci == 0) return new Vector3(15, 0, 15);
        if (ci == 1) return new Vector3(26, 0, 6);
        if (ci == 2) return new Vector3(8, 0, 26);
        return new Vector3(28, 0, 28);
    }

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
        {
            if (r is ParticleSystemRenderer) continue;
            var b = r.bounds; var cc = b.center; var e = b.extents;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 p = w.transform.InverseTransformPoint(cc + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                        if (first) { lb = new Bounds(p, Vector3.zero); first = false; } else lb.Encapsulate(p);
                    }
        }
        if (first) return;
        var bc = w.AddComponent<BoxCollider>();
        bc.center = lb.center; bc.size = lb.size;
        var ob = w.AddComponent<NavMeshObstacle>();
        ob.shape = NavMeshObstacleShape.Box;
        ob.center = lb.center; ob.size = lb.size;
        ob.carving = true;              // 静态件只挖一次
    }

    static void SetLayer0(GameObject go) { go.layer = 0; foreach (Transform t in go.transform) SetLayer0(t.gameObject); }
    static Bounds Union(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
    static void Dump(StringBuilder sb)
    {
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "coverv1_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-16c] DONE");
    }
}