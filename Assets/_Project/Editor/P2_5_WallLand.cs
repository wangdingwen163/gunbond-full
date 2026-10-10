// P2.5-50 边界落地：A(1.2m 石墙环) + B(虚空)  —— ★ 这个工具会 SaveScene
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
using UnityEngine.AI;

public static class P2_5_WallLand
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string MatDir = "Assets/_Project/Art/Generated/Materials";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float WALL_H = 1.2f;
    const float SEG_LEN = 2.7f;
    const float GROUND_Y = 0.20f;

    [MenuItem("Tools/GUNBOND/边界-落地A+B(1.2m墙+虚空)", false, 52)]
    public static void Land()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-50 边界落地：A(1.2m 石墙) + B(深色虚空) ==");

        // ---- 先量旧边界装饰件（拿到环半径），再删 ----
        var perim = new List<GameObject>();
        float sumR = 0f;
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t == null) continue;
            string n = t.name;
            if (!(n.StartsWith("barrier") || n == "column")) continue;
            float d = Mathf.Max(Mathf.Abs(t.position.x), Mathf.Abs(t.position.z));
            if (d > 36f) { perim.Add(t.gameObject); sumR += d; }
        }
        float ringR = perim.Count > 0 ? sumR / perim.Count : 40f;
        sb.AppendLine("旧边界装饰件 = " + perim.Count + " 件   环半径 = " + ringR.ToString("F2") + "m");

        int delN = 0;
        for (int i = 0; i < perim.Count; i++) if (perim[i] != null) { Object.DestroyImmediate(perim[i]); delN++; }
        sb.AppendLine("已删除旧边界装饰 = " + delN + " 件（git 有历史，可回滚）");

        // ---- 立 1.2m 石墙环 ----
        var root = new GameObject("WallRing");
        root.transform.position = Vector3.zero;
        int seg = BuildRing(root.transform, ringR, WALL_H, SEG_LEN, sb);

        // ---- 虚空 ----
        int lawn = 0;
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t == null) continue;
            if (t.name.StartsWith("LawnDeco")) { Object.DestroyImmediate(t.gameObject); lawn++; }
        }
        sb.AppendLine("已删除 LawnDeco = " + lawn + " 件");

        var mat = VoidMat();
        var fb = GameObject.Find("FloorBase");
        int fbN = 0;
        if (fb != null)
            foreach (var r in fb.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = mat; fbN++; }
        sb.AppendLine("FloorBase 换 M_Void 的渲染器 = " + fbN + " 个   材质资产 = " + AssetDatabase.GetAssetPath(mat));

        // ---- 雾 ----
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.030f, 0.035f, 0.046f);
        RenderSettings.fogStartDistance = 30f;
        RenderSettings.fogEndDistance = 85f;
        sb.AppendLine("雾 = Linear 30→85m   颜色 (0.030, 0.035, 0.046)");

        // ---- 复核：隐形边界还在吗 ----
        int bnd = 0;
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t != null && t.name.StartsWith("Boundary")) bnd++;
        sb.AppendLine("隐形边界 Boundary* 保留 = " + bnd + " 件（兜底，不动）");

        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        sb.AppendLine("墙段总数 = " + seg + "   场景保存 = " + ok);

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "wall_land.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
    }

    static int BuildRing(Transform parent, float half, float height, float segLen, StringBuilder sb)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/wall.obj");
        if (asset == null) { sb.AppendLine("!! 没有 wall.obj"); return 0; }

        var probe = (GameObject)Object.Instantiate(asset);
        var pb = Bounds(probe);
        float h = Mathf.Max(0.01f, pb.size.y);
        float len = Mathf.Max(pb.size.x, pb.size.z);
        bool alongX = pb.size.x >= pb.size.z;
        Object.DestroyImmediate(probe);
        sb.AppendLine("wall.obj 自然尺寸 = " + pb.size.ToString("F2") + "  → 目标 高 " + height + "m / 段长 " + segLen + "m");

        float xs = segLen / Mathf.Max(0.01f, len);
        float ys = height / h;
        int per = Mathf.Max(2, Mathf.RoundToInt((half * 2f) / segLen));
        int n = 0;

        for (int side = 0; side < 4; side++)
            for (int i = 0; i < per; i++)
            {
                float t = -1f + 2f * (i + 0.5f) / per;
                float a = t * half;
                Vector3 p; float rotY;
                switch (side)
                {
                    case 0: p = new Vector3(a, 0f, half); rotY = alongX ? 0f : 90f; break;
                    case 1: p = new Vector3(half, 0f, a); rotY = alongX ? 90f : 0f; break;
                    case 2: p = new Vector3(a, 0f, -half); rotY = alongX ? 0f : 90f; break;
                    default: p = new Vector3(-half, 0f, a); rotY = alongX ? 90f : 0f; break;
                }

                var go = (GameObject)Object.Instantiate(asset, parent);
                go.name = "Wall_" + side + "_" + i;
                SetLayer0(go);
                go.transform.localScale = new Vector3(xs, ys, xs);
                go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                go.transform.position = p;
                var b = Bounds(go);
                go.transform.position += new Vector3(0f, GROUND_Y - b.min.y, 0f);

                var lb = P2_5_LayoutTool.LocalBounds(go);
                var bc = go.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size;
                var ob = go.AddComponent<NavMeshObstacle>();
                ob.shape = NavMeshObstacleShape.Box; ob.center = lb.center; ob.size = lb.size; ob.carving = true;
                n++;
            }
        return n;
    }

    static Material VoidMat()
    {
        string path = MatDir + "/M_Void.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            var sh = Shader.Find("Standard"); if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        var sh2 = Shader.Find("Standard"); if (sh2 != null) m.shader = sh2;
        if (m.HasProperty("_Color")) m.SetColor("_Color", new Color(0.030f, 0.035f, 0.046f));
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.02f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }

    static void SetLayer0(GameObject go) { go.layer = 0; foreach (Transform t in go.transform) SetLayer0(t.gameObject); }

    static Bounds Bounds(GameObject root)
    {
        bool first = true; Bounds b = default(Bounds);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
}
