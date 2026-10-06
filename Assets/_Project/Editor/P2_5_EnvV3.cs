// P2.5-15b 环境 v3：地板铺饰（零遮挡）+ 贴栏一圈放大实体件（有碰撞，全部 <=0.9m）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EnvV3
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string ArtDir = "Assets/_Project/Art/KayKit/Dungeon";
    const float TOP_FLAT = 0.02f;
    const float TOP = 0.03f;

    // 实体件：名字 + 缩放（缩放后高度全部 <= 0.90m，见 envv3 报告）
    static readonly string[] SOLID_N = { "chest", "plate_stack", "trunk_small_A", "stool", "coin_stack_small", "bed_floor", "candle_triple", "trunk_small_B" };
    static readonly float[]  SOLID_S = { 1.5f,   1.5f,        1.8f,           1.8f,  1.8f,             1.0f,       1.0f,           1.8f };
    // 已量准的"真扁平"地板件（1.25 缩放后 <= 0.30m）
    static readonly string[] FLAT = { "floor_tile_large", "floor_dirt_large", "floor_wood_large_dark", "floor_wood_large",
        "floor_dirt_small_A", "floor_dirt_small_B", "floor_dirt_small_C", "floor_dirt_small_D",
        "floor_tile_small_broken_A", "floor_tile_small_broken_B", "floor_tile_small_corner",
        "floor_dirt_small_corner", "floor_tile_small", "floor_wood_small", "floor_wood_small_dark" };
    static readonly string[] OLD_IN = { "bed_floor", "chest", "plate_stack", "trunk_small_A", "trunk_small_B", "trunk_small_C", "stool", "coin_stack_small" };

    [MenuItem("Tools/GUNBOND/环境 v3 场内装饰 (P2.5-15b)", false, 51)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-15b EnvV3 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { sb.AppendLine("!! 没有 ENV_Dungeon"); Dump(sb); return; }
        var rail = env.transform.Find("Railing");
        if (rail == null) { sb.AppendLine("!! 没有 Railing（先跑 13a）"); Dump(sb); return; }

        int removed = 0;
        var toKill = new List<GameObject>();
        foreach (Transform c in rail)
        {
            if (c.name == "Inside" || c.name == "Scatter") toKill.Add(c.gameObject);
            else if (System.Array.IndexOf(OLD_IN, c.name) >= 0) toKill.Add(c.gameObject);
        }
        foreach (var g in toKill) { Object.DestroyImmediate(g); removed++; }
        sb.AppendLine("removed old inside pieces = " + removed);

        var inside = new GameObject("Inside"); inside.transform.SetParent(rail, false);
        var scatter = new GameObject("Scatter"); scatter.transform.SetParent(rail, false);

        // 1) 实体件：贴矮栏内侧一圈（|coord|=37.2，每边 8 件）+ 四角
        int madeS = 0;
        for (int s = 0; s < 4; s++)
        {
            bool zSide = (s == 0 || s == 1);
            float c1 = (s == 0 || s == 2) ? 1f : -1f;
            for (int i = 0; i < 8; i++)
            {
                float u = -31.5f + i * 9f;
                Vector3 pos = zSide ? new Vector3(u, TOP, c1 * 37.2f) : new Vector3(c1 * 37.2f, TOP, u);
                float ry = zSide ? (c1 > 0 ? 180f : 0f) : (c1 > 0 ? 270f : 90f);
                int k = (s * 8 + i) % SOLID_N.Length;
                if (SpawnScaled(SOLID_N[k], inside.transform, pos, ry + (i % 2) * 25f, Vector3.one * SOLID_S[k], true, sb) != null) madeS++;
            }
        }
        for (int i = 0; i < 4; i++)
        {
            float sx = (i % 2 == 0) ? 1f : -1f, sz = (i < 2) ? 1f : -1f;
            int k = (i + 2) % SOLID_N.Length;
            if (SpawnScaled(SOLID_N[k], inside.transform, new Vector3(sx * 33.5f, TOP, sz * 33.5f), i * 90f, Vector3.one * SOLID_S[k], true, sb) != null) madeS++;
        }
        sb.AppendLine("inside solid props = " + madeS + " (贴栏一圈 x8/边 + 四角)");

        // 2) 地板铺饰：确定性散布（无碰撞、真扁平）
        int madeF = 0;
        for (int i = 0; i < 56; i++)
        {
            float x = (((i * 137) % 71) - 35) + 0.5f;
            float z = (((i * 211) % 71) - 35) + 0.5f;
            if (Mathf.Abs(x) > 37f || Mathf.Abs(z) > 37f) continue;
            float sc = 1.25f * (i % 3 == 0 ? 1.0f : 0.62f);
            if (SpawnScaled(FLAT[i % FLAT.Length], scatter.transform, new Vector3(x, TOP_FLAT, z), (i * 47f) % 360f, Vector3.one * sc, false, sb) != null) madeF++;
        }
        sb.AppendLine("floor scatter = " + madeF + " (无碰撞, 真扁平件)");

        float maxH = 0f; string maxName = "-";
        foreach (var r in inside.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds;
            if (Mathf.Abs(b.center.x) <= 39.5f && Mathf.Abs(b.center.z) <= 39.5f && b.max.y > maxH) { maxH = b.max.y; maxName = r.transform.parent.name; }
        }
        sb.AppendLine(string.Format("场内实体件最高 = {0} @ {1:F3}m (目标 <=0.92)", maxName, maxH));
        sb.AppendLine("NavMesh / Boundary / 刷怪点：未动");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        Dump(sb);
    }

    static GameObject SpawnScaled(string name, Transform parent, Vector3 pos, float rotY, Vector3 scale, bool withCollider, StringBuilder sb)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ArtDir + "/" + name + ".obj");
        if (asset == null) { sb.AppendLine("  X missing " + name); return null; }
        var inst = (GameObject)Object.Instantiate(asset, parent);
        inst.name = name;
        foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
        SetLayer0(inst);
        inst.transform.localScale = scale;
        inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        var b = Union(inst);
        inst.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z) + new Vector3(pos.x, 0f, pos.z);
        if (withCollider) AddLocalAABBCollider(inst);
        return inst;
    }
    static void AddLocalAABBCollider(GameObject w)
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
        File.WriteAllText(Path.Combine(OutDir, "envv3_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-15b] DONE");
    }
}