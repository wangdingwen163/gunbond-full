// P2.5-21 修枪材质 + 贴边件改实体/不均匀 + 截图
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI;

public static class P2_5_Fix21
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const float TILE_TOP = 0.1875f;

    [MenuItem("Tools/GUNBOND/P2.5-21 枪材质+贴边件", false, 67)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);

        // ---------- A) 枪材质：换回模型自带材质 ----------
        sb.AppendLine("== A) 枪材质 ==");
        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null;
        if (pl != null) foreach (var t in pl.GetComponentsInChildren<Transform>(true)) if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
        if (rifle != null)
        {
            var mr = rifle.GetComponent<MeshRenderer>();
            var mf = rifle.GetComponent<MeshFilter>();
            sb.AppendLine("  现在材质 = " + (mr != null && mr.sharedMaterial != null ? mr.sharedMaterial.name : "<null>"));
            if (mf != null && mf.sharedMesh != null)
            {
                var path = AssetDatabase.GetAssetPath(mf.sharedMesh);
                sb.AppendLine("  mesh 资产 = " + path);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (model != null)
                    foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        foreach (var m in mats)
                            sb.AppendLine("    模型自带材质: " + (m == null ? "<null>" : m.name + "  shader=" + m.shader.name
                                + "  tex=" + (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null ? m.GetTexture("_MainTex").name : "-")));
                        if (mr != null && mats.Length > 0 && mats[0] != null) { mr.sharedMaterial = mats[0]; sb.AppendLine("  -> 已套用 " + mats[0].name); }
                    }
            }
            sb.AppendLine("  枪世界旋转 = " + rifle.rotation.eulerAngles.ToString("F1") + "  世界位置=" + rifle.position.ToString("F3"));
            if (pl != null) sb.AppendLine("  玩家世界旋转 = " + pl.transform.rotation.eulerAngles.ToString("F1"));
        }
        else sb.AppendLine("  !! 找不到枪");

        // ---------- B) 贴边件：改实体 + 不均匀分簇 ----------
        sb.AppendLine("");
        sb.AppendLine("== B) 贴边件 ==");
        var env = GameObject.Find("ENV_Dungeon");
        var rail = env != null ? env.transform.Find("Railing") : null;
        var cover = env != null ? env.transform.Find("Cover") : null;
        if (cover != null && rail != null)
        {
            int killed = 0;
            var toKill = new List<GameObject>();
            foreach (Transform c in cover) { }
            // 删掉旧的等距贴边件（|coord| >= 34）
            foreach (Transform c in cover)
            {
                float m = Mathf.Max(Mathf.Abs(c.position.x), Mathf.Abs(c.position.z));
                if (m >= 34f) toKill.Add(c.gameObject);
            }
            foreach (var g in toKill) { Object.DestroyImmediate(g); killed++; }
            sb.AppendLine("  删掉旧等距贴边件 = " + killed);

            // 不规则分簇贴边（每边 2 簇，簇内 3~4 件，大小/角度随机但确定性）
            string[] pool = { "barrel_small", "crate_PLACEHOLDER" };
            string[] names = { "barrel_small", "box_small", "trunk_small_A", "crate" };
            string[] use = { "barrel_small", "trunk_small_A", "box_small", "chest", "stool", "trunk_small_B", "trunk_small_C", "plate_stack" };
            int seed = 7, made = 0;
            System.Random rnd = new System.Random(seed);
            for (int side = 0; side < 4; side++)
            {
                bool zSide = side < 2;
                float c = (side % 2 == 0) ? 1f : -1f;
                for (int cl = 0; cl < 2; cl++)
                {
                    float u0 = (cl == 0 ? -1f : 1f) * (12f + (float)rnd.NextDouble() * 8f);
                    int n = 3 + rnd.Next(2);
                    for (int i = 0; i < n; i++)
                    {
                        float u = u0 + (float)(rnd.NextDouble() - 0.5) * 6f;
                        float off = 34.5f + (float)rnd.NextDouble() * 2.5f;
                        Vector3 pos = zSide ? new Vector3(u, 0, c * off) : new Vector3(c * off, 0, u);
                        float ry = (float)rnd.NextDouble() * 360f;
                        float s = 0.9f + (float)rnd.NextDouble() * 0.7f;
                        var nm = use[rnd.Next(use.Length)];
                        var go = Spawn(nm, cover, pos, ry, s, true, sb);
                        if (go != null) made++;
                    }
                }
            }
            sb.AppendLine("  新贴边件（实体, 不均匀分簇）= " + made);
        }
        else sb.AppendLine("  !! 没有 Cover/Railing");

        // ---------- C) 截图 ----------
        sb.AppendLine("");
        var cam = Camera.main;
        var p = pl != null ? pl.transform.position : Vector3.zero;
        Shot(p + new Vector3(2.2f, 2.4f, -3.2f), Look(p + new Vector3(2.2f, 2.4f, -3.2f), p + Vector3.up * 0.6f), 45f, "v21_34.png");
        Shot(p + new Vector3(2.8f, 1.0f, -0.6f), Look(p + new Vector3(2.8f, 1.0f, -0.6f), p + Vector3.up * 0.9f), 35f, "v21_gunclose.png");
        Shot(new Vector3(0f, 26f, -34f), Quaternion.Euler(36f, 0f, 0f), 55f, "v21_wide.png");
        Shot(new Vector3(30f, 8f, -22f), Look(new Vector3(30f, 8f, -22f), new Vector3(36f, 0f, 4f)), 40f, "v21_edge.png");
        // 掉落物实拍
        var drop = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pickups/Drop_Material.prefab");
        if (drop != null)
        {
            var d = (GameObject)Object.Instantiate(drop, new Vector3(4f, 0.4f, 4f), Quaternion.identity);
            Shot(new Vector3(4f, 2.2f, 1.6f), Look(new Vector3(4f, 2.2f, 1.6f), new Vector3(4f, 0.25f, 4f)), 40f, "v21_drop.png");
            Object.DestroyImmediate(d);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");
        File.WriteAllText(Path.Combine(OutDir, "fix21_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[P2.5-21] DONE");
        EditorApplication.Exit(0);
    }

    static Quaternion Look(Vector3 f, Vector3 t) { return Quaternion.LookRotation(t - f); }
    static GameObject Spawn(string name, Transform parent, Vector3 xz, float rotY, float scale, bool solid, StringBuilder sb)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + name + ".obj");
        if (asset == null) { sb.AppendLine("    X 缺 " + name); return null; }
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
            for (int sx = -1; sx <= 1; sx += 2) for (int sy = -1; sy <= 1; sy += 2) for (int sz = -1; sz <= 1; sz += 2)
                { Vector3 q = w.transform.InverseTransformPoint(cc + new Vector3(e.x * sx, e.y * sy, e.z * sz)); if (first) { lb = new Bounds(q, Vector3.zero); first = false; } else lb.Encapsulate(q); }
        }
        if (first) return;
        var bc = w.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size;
        var ob = w.AddComponent<NavMeshObstacle>(); ob.shape = NavMeshObstacleShape.Box; ob.center = lb.center; ob.size = lb.size; ob.carving = true;
    }
    static void SetLayer0(GameObject go) { go.layer = 0; foreach (Transform t in go.transform) SetLayer0(t.gameObject); }
    static Bounds Union(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
    static void Shot(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("ShotCam"); var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.10f, 0.10f, 0.12f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.03f; c.farClipPlane = 300f;
        int W = 1024, H = 640;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        Debug.Log("[shot] " + file);
    }
}