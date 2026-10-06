// P2.5-⑩b 环境 V2：100x100 竞技场 -> 石砖大平面(贴图平铺) + 稀疏道具 + 沿边界墙段
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EnvDungeon
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string ArtDir = "Assets/_Project/Art/KayKit/Dungeon";
    const float ARENA = 100f;
    const float PROP_STEP = 10f;   // 道具网格间距
    const float WALL_STEP = 6.25f; // 墙段间距

    [MenuItem("Tools/GUNBOND/环境-地牢 V2（P2.5-⑩b）", false, 36)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("================ P2.5-10b EnvDungeon V2 ================");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        GameObject ground = GameObject.Find("ground");
        Bounds gb = UnionBounds(ground);
        sb.AppendLine("ground size=" + gb.size.ToString("F1"));
        float ax = ARENA, az = ARENA;
        Vector3 c = Vector3.zero;
        float top = 0.02f;

        var old = GameObject.Find("ENV_Dungeon");
        if (old != null) Object.DestroyImmediate(old);
        var root = new GameObject("ENV_Dungeon");

        // 1) 石砖大平面（用 dungeon_texture 平铺）
        var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.name = "DungeonFloor";
        plane.transform.SetParent(root.transform, false);
        plane.transform.position = new Vector3(c.x, top, c.z);
        plane.transform.localScale = new Vector3(ax / 10f, 1f, az / 10f);
        plane.layer = 3;
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtDir + "/dungeon_texture.png");
        var mat = new Material(Shader.Find("Standard"));
        // 【P2.5-10c】dungeon_texture.png 是 KayKit 的调色板图集，不是可平铺地面贴图 -> 直接铺会成"彩条"，改纯色石砖
        mat.mainTexture = null;
        sb.AppendLine("floor: 纯色石砖 (不用 atlas)");
        sb.AppendLine("atlas=" + (tex != null ? tex.name : "none"));
        mat.color = new Color(0.62f, 0.62f, 0.66f);
        plane.GetComponent<Renderer>().sharedMaterial = mat;

        // 2) 稀疏道具（10x10 网格随机挑，跳过中心出生区）
        string[] props = { "column", "barrel_large", "crates_stacked", "barrel_small_stack", "table_long" };
        var rnd = new System.Random(20261006);
        int madeP = 0;
        for (float x = -ax * 0.5f + PROP_STEP * 0.5f; x < ax * 0.5f; x += PROP_STEP)
            for (float z = -az * 0.5f + PROP_STEP * 0.5f; z < az * 0.5f; z += PROP_STEP)
            {
                if (Mathf.Abs(x) < 8f && Mathf.Abs(z) < 8f) continue;      // 中心留空
                if (rnd.NextDouble() < 0.45) continue;                      // 稀疏
                string pr = props[rnd.Next(props.Length)];
                float jx = (float)(rnd.NextDouble() * 4 - 2), jz = (float)(rnd.NextDouble() * 4 - 2);
                var g = Spawn(pr, root.transform, new Vector3(x + jx, top, z + jz), 1.5f, 0, sb, true, (float)(rnd.NextDouble() * 360));
                if (g != null) madeP++;
            }
        sb.AppendLine("props=" + madeP);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            sb.AppendLine("  mat " + r.name + " shader=" + (m == null || m.shader == null ? "NULL" : m.shader.name) + " tex=" + (m != null && m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null ? m.GetTexture("_MainTex").name : "none") + " color=" + (m != null && m.HasProperty("_Color") ? m.color.ToString("F2") : "-"));
            break;
        }

        // 3) 沿边界铺墙段（视觉；碰撞沿用场景原有 4 面隐形墙）
        int madeW = 0;
        for (int s = 0; s < 4; s++)
        {
            float len = (s < 2) ? ax : az;
            int n = Mathf.RoundToInt(len / WALL_STEP);
            for (int k = 0; k < n; k++)
            {
                float u = -len * 0.5f + (len / n) * (k + 0.5f);
                Vector3 pos; float ry;
                if (s == 0) { pos = new Vector3(u, top, az * 0.5f); ry = 180f; }
                else if (s == 1) { pos = new Vector3(u, top, -az * 0.5f); ry = 0f; }
                else if (s == 2) { pos = new Vector3(ax * 0.5f, top, u); ry = 90f; }
                else { pos = new Vector3(-ax * 0.5f, top, u); ry = 270f; }
                var w = Spawn("wall", root.transform, pos, 2.2f, 0, sb, true, ry);
                if (w != null) madeW++;
            }
        }
        sb.AppendLine("walls=" + madeW);

        // 【P2.5-10c】道具/墙的 OBJ 材质没拿到图集 -> 统一挂上 dungeon_texture（OBJ 的 UV 已指向它）
        if (tex != null)
        {
            int fixedM = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "DungeonFloor") continue;
                var m = r.sharedMaterial;
                if (m == null || m.shader == null || m.shader.name.Contains("InternalError")) { m = new Material(Shader.Find("Standard")); }
                if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white); }
                r.sharedMaterial = m; fixedM++;
            }
            sb.AppendLine("prop materials fixed=" + fixedM);
        }

        // 隐藏旧地面外观（旧碰撞保留）
        int hid = 0;
        if (ground != null) foreach (var r in ground.GetComponentsInChildren<Renderer>(true)) { r.enabled = false; hid++; }
        sb.AppendLine("oldGroundHidden=" + hid);

        UnityEditor.AI.NavMeshBuilder.BuildNavMesh();
        sb.AppendLine("navmesh rebuilt");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        if (Camera.main != null) Shot(Camera.main, "env_dungeon_v2_wide.png", sb);
        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "envdungeon_v2_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[P2.5-10b] DONE");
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
        if (root == null) return new Bounds(Vector3.zero, Vector3.one * 100f);
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        if (first) b = new Bounds(Vector3.zero, Vector3.one * 100f);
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