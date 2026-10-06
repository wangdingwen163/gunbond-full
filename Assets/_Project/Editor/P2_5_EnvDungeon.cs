// P2.5-⑩d 环境 V4：墙加碰撞 + 地面铺真地砖（不再是一块平板）+ 列出场景里所有渲染物（找旧遮挡物）
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EnvDungeon
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string ArtDir = @"Assets/_Project/Art/KayKit/Dungeon";
    const float ARENA = 60f;
    const float TILE = 4f;       // 每块地砖 4 单位 -> 15x15
    const float WALL_STEP = 5f;

    [MenuItem("Tools/GUNBOND/环境-地牢 V4（P2.5-⑩d）", false, 38)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-10d EnvDungeon V4 ==");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        var old = GameObject.Find("ENV_Dungeon");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("ENV_Dungeon");
        float top = 0.03f;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/dungeon_texture.png");

        // 0) 摊开场景里所有渲染物（找"旧地上的遮挡物"）
        sb.AppendLine("---- 场景现有渲染物（排除 ENV_Dungeon）----");
        var seen = new HashSet<GameObject>();
        foreach (var r in Object.FindObjectsOfType<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            var t = r.transform; bool mine = false;
            while (t != null) { if (t.name == "ENV_Dungeon") { mine = true; break; } t = t.parent; }
            if (mine) continue;
            var rootGo = r.transform.root.gameObject;
            if (!seen.Add(rootGo)) continue;
            sb.AppendLine("   [" + rootGo.name + "] layer=" + rootGo.layer + " enabled=" + r.enabled + " bounds=" + r.bounds.ToString("F1"));
        }

        // 1) 地砖（4 单位一块，15x15）
        int n = Mathf.RoundToInt(ARENA / TILE);
        var tiles = new GameObject("Tiles");
        tiles.transform.SetParent(root.transform, false);
        int madeT = 0;
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float x = -ARENA * 0.5f + TILE * (i + 0.5f);
                float z = -ARENA * 0.5f + TILE * (j + 0.5f);
                float jx = ((i * 37 + j * 91) % 7 - 3) * 0.02f, jz = ((i * 53 + j * 29) % 7 - 3) * 0.02f;
                var t = Spawn("floor_tile_large", tiles.transform, new Vector3(x + jx, top, z + jz), TILE, 1, sb, true, ((i + j) % 4) * 90f);
                if (t != null) madeT++;
            }
        sb.AppendLine("tiles=" + madeT + " (" + n + "x" + n + " @ " + TILE + ")");

        // 2) 兜底大平面（防缝，深色）+ 碰撞层
        var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.name = "FloorBase";
        plane.transform.SetParent(root.transform, false);
        plane.transform.position = new Vector3(0f, -0.02f, 0f);
        plane.transform.localScale = new Vector3(ARENA / 10f + 0.6f, 1f, ARENA / 10f + 0.6f);
        plane.layer = 3;
        var fm = new Material(Shader.Find("Standard"));
        fm.color = new Color(0.22f, 0.22f, 0.24f);
        plane.GetComponent<Renderer>().sharedMaterial = fm;

        // 3) 墙 + 每段加碰撞
        int madeW = 0;
        for (int s = 0; s < 4; s++)
        {
            int cnt = Mathf.RoundToInt(ARENA / WALL_STEP);
            for (int k = 0; k < cnt; k++)
            {
                float u = -ARENA * 0.5f + (ARENA / cnt) * (k + 0.5f);
                Vector3 pos; float ry;
                if (s == 0) { pos = new Vector3(u, top, ARENA * 0.5f); ry = 180f; }
                else if (s == 1) { pos = new Vector3(u, top, -ARENA * 0.5f); ry = 0f; }
                else if (s == 2) { pos = new Vector3(ARENA * 0.5f, top, u); ry = 90f; }
                else { pos = new Vector3(-ARENA * 0.5f, top, u); ry = 270f; }
                var w = Spawn("wall", root.transform, pos, 2.4f, 0, sb, true, ry);
                if (w == null) continue;
                var b = UnionBounds(w);
                var bc = w.AddComponent<BoxCollider>();
                bc.center = w.transform.InverseTransformPoint(b.center);
                Vector3 ls = w.transform.lossyScale;
                bc.size = new Vector3(b.size.x / Mathf.Max(1e-4f, ls.x), b.size.y / Mathf.Max(1e-4f, ls.y), b.size.z / Mathf.Max(1e-4f, ls.z));
                madeW++;
            }
        }
        sb.AppendLine("walls=" + madeW + " (with colliders)");

        // 4) 图集
        if (tex != null)
        {
            int fx = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "FloorBase") continue;
                var m = r.sharedMaterial;
                if (m == null || m.shader == null || m.shader.name.Contains("InternalError")) m = new Material(Shader.Find("Standard"));
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white); }
                r.sharedMaterial = m; fx++;
            }
            sb.AppendLine("materials fixed=" + fx);
        }

        UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        if (Camera.main != null) Shot(Camera.main, "env_v4_wide.png", sb);
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "env_v4_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[P2.5-10d] DONE");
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
    static void Shot(Camera c, string file, StringBuilder sb)
    {
        const int W = 1600, H = 900;
        var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
        var prev = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = prev;
        var pa = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = pa; Object.DestroyImmediate(tex); RenderTexture.ReleaseTemporary(rt);
        sb.AppendLine("  img " + file);
    }
}