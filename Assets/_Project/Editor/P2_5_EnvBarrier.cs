// P2.5-13a 环境边界改「甲」v2：矮栏 + 立柱 + 外侧装饰（按高度算安全距离）+ 场内矮件（带碰撞）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EnvBarrier
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string ArtDir = "Assets/_Project/Art/KayKit/Dungeon";
    const float ARENA = 80f;
    const float TOP = 0.03f;
    const float RAIL_H = 0.66f;
    const float POST_H = 0.84f;

    // 外侧：按 "h - d*tan(34.3) <= 0.7" 反算安全距离（tan=0.682），从玩家极限 39.5 起算
    //  barrel_large 2.50 -> d>=2.64 -> coord >= 42.2 ; crates_stacked 2.68 -> 42.4 ; keg 2.56 -> 42.3 ; barrel_small_stack 2.21 -> 41.7
    static readonly string[] OUT_TALL = { "barrel_large", "crates_stacked", "keg", "barrel_small_stack" };
    static readonly string[] OUT_LITE = { "torch_mounted", "candle_triple" };
    // banner 原始 3.20 -> 按 0.8 缩放 = 2.56 -> 需 coord >= 42.3
    static readonly string[] OUT_BANNER = { "banner_red", "banner_blue", "banner_green" };
    // 场内矮件：全部 <= 0.75m（加碰撞后玩家最近 0.5m，被遮最高 = h - 0.34 <= 0.41 < 0.60 胸部）
    static readonly string[] IN_LOW = { "chest", "trunk_small_A", "trunk_small_B", "stool", "plate_stack", "coin_stack_small", "bed_floor" };
    static readonly Vector2[] IN_POS = {
        new Vector2(34,34), new Vector2(34,26), new Vector2(34,-26), new Vector2(34,-34),
        new Vector2(-34,34), new Vector2(-34,26), new Vector2(-34,-26), new Vector2(-34,-34),
        new Vector2(26,34), new Vector2(26,-34), new Vector2(-26,34), new Vector2(-26,-34)
    };

    [MenuItem("Tools/GUNBOND/环境边界改甲 v2 (P2.5-13a)", false, 45)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-13a EnvBarrier v2 (方案甲) ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { sb.AppendLine("!! 没有 ENV_Dungeon"); Dump(sb); return; }

        var kill = new List<GameObject>();
        foreach (var t in env.GetComponentsInChildren<Transform>(true)) if (t.name == "wall") kill.Add(t.gameObject);
        foreach (var g in kill) Object.DestroyImmediate(g);
        sb.AppendLine("removed old wall segments = " + kill.Count);

        var oldRail = env.transform.Find("Railing");
        if (oldRail != null) Object.DestroyImmediate(oldRail.gameObject);
        var rail = new GameObject("Railing");
        rail.transform.SetParent(env.transform, false);

        // 1) 64 段矮栏
        float step = ARENA / Mathf.RoundToInt(ARENA / 5f);
        int cnt = Mathf.RoundToInt(ARENA / step);
        int madeRail = 0;
        for (int s = 0; s < 4; s++)
            for (int k = 0; k < cnt; k++)
            {
                float u = -ARENA * 0.5f + step * (k + 0.5f);
                Vector3 pos; float ry;
                if (s == 0) { pos = new Vector3(u, TOP, ARENA * 0.5f); ry = 180f; }
                else if (s == 1) { pos = new Vector3(u, TOP, -ARENA * 0.5f); ry = 0f; }
                else if (s == 2) { pos = new Vector3(ARENA * 0.5f, TOP, u); ry = 90f; }
                else { pos = new Vector3(-ARENA * 0.5f, TOP, u); ry = 270f; }
                if (SpawnScaled("barrier", rail.transform, pos, ry, new Vector3(step / 4f, RAIL_H / 1.10f, 1f), false, sb) != null) madeRail++;
            }
        sb.AppendLine("railings = " + madeRail + " (h=" + RAIL_H + ")");

        // 2) 立柱
        int madePost = 0;
        float pStep = ARENA / Mathf.RoundToInt(ARENA / 10f);
        int pCnt = Mathf.RoundToInt(ARENA / pStep);
        float scPost = POST_H / 1.40f;
        for (int s = 0; s < 4; s++)
            for (int k = 0; k <= pCnt; k++)
            {
                float u = -ARENA * 0.5f + pStep * k;
                Vector3 pos;
                if (s == 0) pos = new Vector3(u, TOP, ARENA * 0.5f);
                else if (s == 1) pos = new Vector3(u, TOP, -ARENA * 0.5f);
                else if (s == 2) pos = new Vector3(ARENA * 0.5f, TOP, u);
                else pos = new Vector3(-ARENA * 0.5f, TOP, u);
                if (SpawnScaled("column", rail.transform, pos, 0f, new Vector3(scPost, scPost, scPost), false, sb) != null) madePost++;
            }
        sb.AppendLine("posts = " + madePost + " (h=" + POST_H + ")");

        // 3) 外侧装饰（不可达区，按高度反算安全距离）
        int madeOut = 0;
        for (int s = 0; s < 4; s++)
        {
            bool zSide = (s == 0 || s == 1);
            float c1 = (s == 0 || s == 2) ? 1f : -1f;
            for (int i = 0; i < 6; i++)
            {
                float u = -30f + i * 12f;
                float cTall = 42.7f + (i % 2) * 0.6f;
                float cLite = 41.3f;
                float cBan = 42.9f;
                Vector3 pT = zSide ? new Vector3(u, TOP, c1 * cTall) : new Vector3(c1 * cTall, TOP, u);
                Vector3 pL = zSide ? new Vector3(u, TOP, c1 * cLite) : new Vector3(c1 * cLite, TOP, u);
                Vector3 pB = zSide ? new Vector3(u, TOP, c1 * cBan) : new Vector3(c1 * cBan, TOP, u);
                if (SpawnScaled(OUT_TALL[i % OUT_TALL.Length], rail.transform, pT, (i * 37f) % 360f, Vector3.one * 1.25f, false, sb) != null) madeOut++;
                if (SpawnScaled(OUT_LITE[i % OUT_LITE.Length], rail.transform, pL, i % 2 == 0 ? 0f : 90f, Vector3.one * 1.25f, false, sb) != null) madeOut++;
                if (SpawnScaled(OUT_BANNER[i % OUT_BANNER.Length], rail.transform, pB, 0f, Vector3.one * 0.8f, false, sb) != null) madeOut++;
            }
        }
        sb.AppendLine("outside props = " + madeOut);

        // 4) 场内矮件（带碰撞，玩家不能站进去）
        int madeIn = 0;
        for (int i = 0; i < IN_POS.Length; i++)
        {
            var p = IN_POS[i];
            if (SpawnScaled(IN_LOW[i % IN_LOW.Length], rail.transform, new Vector3(p.x, TOP, p.y), (i * 53f) % 360f, Vector3.one * 1.25f, true, sb) != null) madeIn++;
        }
        sb.AppendLine("inside low props (with collider) = " + madeIn);

        float maxH = 0f; string maxName = "-";
        foreach (var r in rail.GetComponentsInChildren<Renderer>(true))
        {
            var b = r.bounds;
            if (Mathf.Abs(b.center.x) <= 39.5f && Mathf.Abs(b.center.z) <= 39.5f && b.max.y > maxH) { maxH = b.max.y; maxName = r.gameObject.name; }
        }
        sb.AppendLine(string.Format("reachable-area tallest prop = {0} @ {1:F3}m (目标 <= 0.80)", maxName, maxH));
        sb.AppendLine("NavMesh: NOT rebaked | Boundary: untouched | spawners: untouched");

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
        File.WriteAllText(Path.Combine(OutDir, "envbarrier_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-13a] DONE");
    }
}