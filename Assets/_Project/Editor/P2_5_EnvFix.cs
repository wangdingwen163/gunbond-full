// P2.5-⑩f 环境 V6：竞技场 80x80（含 z=32 刷怪点）+ 墙做成连续（宽度=间距）+ 不重烘 NavMesh
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EnvFix
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string ArtDir = @"Assets/_Project/Art/KayKit/Dungeon";
    const float ARENA = 80f;     // 含刷怪点 z=32
    const float TILE = 5f;       // 16x16
    const float WALLH = 2.4f;
    const float WALLTHICK = 1.0f;

    [MenuItem("Tools/GUNBOND/环境修复 V6（P2.5-⑩f）", false, 40)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-10f EnvFix V6 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        var env = GameObject.Find("ENV_Dungeon");
        if (env != null) Object.DestroyImmediate(env);
        env = new GameObject("ENV_Dungeon");
        float top = 0.03f;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/dungeon_texture.png");

        // 1) 兜底地板（盖满 80x80，供 floor 层碰撞）
        var basePl = GameObject.CreatePrimitive(PrimitiveType.Plane);
        basePl.name = "FloorBase";
        basePl.transform.SetParent(env.transform, false);
        basePl.transform.position = new Vector3(0f, -0.02f, 0f);
        basePl.transform.localScale = new Vector3((ARENA + 8f) / 10f, 1f, (ARENA + 8f) / 10f);
        basePl.layer = 3;
        var bm = new Material(Shader.Find("Standard")); bm.color = new Color(0.24f, 0.24f, 0.26f);
        basePl.GetComponent<Renderer>().sharedMaterial = bm;

        // 2) 地砖 16x16 @ 5 单位
        int n = Mathf.RoundToInt(ARENA / TILE);
        var tiles = new GameObject("Tiles"); tiles.transform.SetParent(env.transform, false);
        int madeT = 0;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float x = -ARENA * 0.5f + TILE * (i + 0.5f);
                float z = -ARENA * 0.5f + TILE * (j + 0.5f);
                if (Spawn("floor_tile_large", tiles.transform, new Vector3(x, top, z), TILE, 1, sb, true, ((i + j) % 4) * 90f) != null) madeT++;
            }
        sb.AppendLine("tiles=" + madeT + " (" + n + "x" + n + " @ " + TILE + ")");

        // 3) 连续墙：每段宽 = 间距（消除缝隙）
        int madeW = 0;
        float step = ARENA / Mathf.RoundToInt(ARENA / 5f);   // 5 单位一段
        for (int s = 0; s < 4; s++)
        {
            int cnt = Mathf.RoundToInt(ARENA / step);
            for (int k = 0; k < cnt; k++)
            {
                float u = -ARENA * 0.5f + step * (k + 0.5f);
                Vector3 pos; float ry;
                if (s == 0) { pos = new Vector3(u, top, ARENA * 0.5f); ry = 180f; }
                else if (s == 1) { pos = new Vector3(u, top, -ARENA * 0.5f); ry = 0f; }
                else if (s == 2) { pos = new Vector3(ARENA * 0.5f, top, u); ry = 90f; }
                else { pos = new Vector3(-ARENA * 0.5f, top, u); ry = 270f; }
                // 非等比缩放：宽=step、高=WALLH、厚=WALLTHICK（模型原始 4x4x1）
                var w = SpawnRaw("wall", env.transform, pos, ry, new Vector3(step / 4f, WALLH / 4f, WALLTHICK / 1f), sb);
                if (w == null) continue;
                AddLocalAABBCollider(w);
                madeW++;
            }
        }
        sb.AppendLine("walls=" + madeW + " step=" + step + " (连续，无缝)");

        // 4) 图集
        if (tex != null)
        {
            int fx = 0;
            foreach (var r in env.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "FloorBase") continue;
                var m = r.sharedMaterial;
                if (m == null || m.shader == null || m.shader.name.Contains("InternalError")) m = new Material(Shader.Find("Standard"));
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white); }
                r.sharedMaterial = m; fx++;
            }
            sb.AppendLine("materials fixed=" + fx);
        }

        // 5) 保持旧模板 Environment 隐藏
        int hid = 0;
        foreach (var g in scene.GetRootGameObjects())
        {
            if (g.name == "ENV_Dungeon") continue;
            bool isEnv = g.name.ToLowerInvariant().Contains("environment") || g.layer == 9 || g.layer == 8 || g.layer == 10;
            if (!isEnv) continue;
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { if (r.enabled) { r.enabled = false; hid++; } }
        }
        sb.AppendLine("old Environment still hidden=" + hid);

        sb.AppendLine("NavMesh: NOT rebaked");
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "envfix_v6_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[P2.5-10f] DONE");
    }

    static GameObject SpawnRaw(string name, Transform parent, Vector3 pos, float rotY, Vector3 scale, StringBuilder sb)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ArtDir + "/" + name + ".obj");
        if (asset == null) { sb.AppendLine("  X missing " + name); return null; }
        var inst = (GameObject)Object.Instantiate(asset, parent);
        inst.name = name;
        foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
        SetLayer(inst, 0);
        inst.transform.localScale = scale;
        inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        var b = UnionBounds(inst);
        inst.transform.position += new Vector3(-b.center.x, -b.min.y, -b.center.z) + new Vector3(pos.x, 0f, pos.z);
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
    static GameObject Spawn(string name, Transform parent, Vector3 pos, float target, int mode, StringBuilder sb, bool quiet, float rotY = 0f)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(ArtDir + "/" + name + ".obj");
        if (asset == null) { if (!quiet) sb.AppendLine("  X missing " + name); return null; }
        var inst = (GameObject)Object.Instantiate(asset, parent);
        inst.name = name;
        foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(col);
        SetLayer(inst, 0);
        var b = UnionBounds(inst);
        float cur = (mode == 0) ? b.size.y : Mathf.Max(b.size.x, b.size.z);
        float s = (cur > 1e-4f) ? target / cur : 1f;
        inst.transform.localScale = Vector3.one * s;
        var b2 = UnionBounds(inst);
        inst.transform.position += new Vector3(-b2.center.x, -b2.min.y, -b2.center.z) + new Vector3(pos.x, 0f, pos.z);
        inst.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        return inst;
    }
    static void SetLayer(GameObject go, int l) { go.layer = l; foreach (Transform t in go.transform) SetLayer(t.gameObject, l); }
    static Bounds UnionBounds(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
}