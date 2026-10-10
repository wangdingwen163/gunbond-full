// P2.5-47 边界改造「三路线」效果图预演
// ★ 只在内存里改（临时物体 + 临沋材质 + RenderSettings），**绝不 SaveScene**
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_WallConcept
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    static readonly List<GameObject> Temp = new List<GameObject>();
    static readonly List<GameObject> Hidden = new List<GameObject>();
    static Renderer floorBaseR; static Material floorBaseOrig; static Material darkMat;
    static bool fogOn; static FogMode fogMode; static Color fogColor; static float fogStart, fogEnd, fogDensity;

    static Vector3 camPos; static Quaternion camRot; static float camFov, camFar; static CameraClearFlags camClear; static Color camBg;
    static float ringR = 39.5f;

    [MenuItem("Tools/GUNBOND/边界-出三路线效果图", false, 50)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 不保存

        var sb = new StringBuilder();
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("[三路线] 没找到 Camera.main"); return; }
        camPos = cam.transform.position; camRot = cam.transform.rotation; camFov = cam.fieldOfView;
        camFar = cam.farClipPlane; camClear = cam.clearFlags; camBg = cam.backgroundColor;
        sb.AppendLine("主相机 pos=" + camPos.ToString("F2") + "  euler=" + cam.transform.eulerAngles.ToString("F1")
            + "  fov=" + camFov.ToString("F0") + "  near=" + cam.nearClipPlane.ToString("F2")
            + "  far=" + camFar.ToString("F0") + "  clear=" + camClear);

        // ---- 边界装饰件（|coord| > 36） ----
        var perim = new List<Transform>();
        float sumR = 0f;
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t == null) continue;
            string n = t.name;
            if (!(n.StartsWith("barrier") || n == "column")) continue;
            float d = Mathf.Max(Mathf.Abs(t.position.x), Mathf.Abs(t.position.z));
            if (d > 36f) { perim.Add(t); sumR += d; }
        }
        if (perim.Count > 0) ringR = sumR / perim.Count;
        sb.AppendLine("边界装饰件 = " + perim.Count + " 件（barrier* / column，|coord|>36）  平均环半径 = " + ringR.ToString("F2") + "m");

        // ---- 草坪 ----
        var lawn = new List<Transform>();
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t != null && t.name.StartsWith("LawnDeco")) lawn.Add(t);
        var fb = GameObject.Find("FloorBase");
        floorBaseR = fb != null ? fb.GetComponentInChildren<Renderer>() : null;
        if (floorBaseR != null) floorBaseOrig = floorBaseR.sharedMaterial;
        sb.AppendLine("LawnDeco = " + lawn.Count + " 件   FloorBase 材质 = " + (floorBaseOrig != null ? floorBaseOrig.name : "无"));
        sb.AppendLine();

        // ================= 00 现状 =================
        Sb_Fog(false, Color.black, 0f, 0f);
        Snapshot("00_现状");
        sb.AppendLine("[00 现状] 未改动（对照基线）");

        // ================= 01 A + D =================
        HideAll(perim);
        BuildWallRing(ringR, 2.0f, 2.7f);
        Sb_Fog(true, new Color(0.055f, 0.062f, 0.078f), 38f, 84f);
        Snapshot("01_A加高石墙_D雾");
        sb.AppendLine("[01 A+D] 隐藏矮栏/立柱 " + perim.Count + " 件 + 沿环立 2.0m 石墙；雾 38→84m");
        Revert();

        // ================= 02 C + D =================
        BuildScenery();
        Sb_Fog(true, new Color(0.050f, 0.056f, 0.072f), 46f, 96f);
        Snapshot("02_C三层远景_D雾");
        sb.AppendLine("[02 C+D] 近景 24（墙根碎石/杂草）+ 中景 16（断墙/石柱/瓦砾/枯木）+ 雾 46→96m");
        Revert();

        // ================= 03 B 虚空 =================
        HideAll(lawn);
        if (floorBaseR != null) floorBaseR.sharedMaterial = NewDark();
        Sb_Fog(true, new Color(0.032f, 0.038f, 0.050f), 18f, 62f);
        Snapshot("03_B虚空");
        sb.AppendLine("[03 B] 隐藏 LawnDeco " + lawn.Count + " 件 + FloorBase 换深色 + 雾 18→62m");
        Revert();

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "wall_concept.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[三路线]\n" + sb.ToString());
        // ★ 绝不 SaveScene
    }

    // ==================== 渲染 ====================

    static void Snapshot(string tag)
    {
        Render(camPos, camRot, camFov, tag + "_1_游戏视角");
        Render(new Vector3(0f, 9f, 6f), Quaternion.LookRotation(new Vector3(0f, 1.0f, 39.5f) - new Vector3(0f, 9f, 6f)), 50f, tag + "_2_场内看北墙");
        Render(new Vector3(0f, 3.2f, 33f), Quaternion.LookRotation(new Vector3(0f, 1.2f, 62f) - new Vector3(0f, 3.2f, 33f)), 55f, tag + "_3_贴北墙往外");
    }

    static void Render(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("ConceptCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = camClear; c.backgroundColor = camBg;
        c.nearClipPlane = 0.05f; c.farClipPlane = Mathf.Max(camFar, 150f);
        c.cullingMask = -1; c.allowHDR = false;
        int W = 1200, H = 760;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(go);
    }

    // ==================== A：石墙环 ====================

    static void BuildWallRing(float half, float height, float segLen)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/wall.obj");
        if (asset == null) { Debug.LogWarning("[三路线] 没有 wall.obj"); return; }

        // 先量 wall 的自然尺寸
        var probe = (GameObject)Object.Instantiate(asset);
        var pb = Bounds(probe);
        float h = Mathf.Max(0.01f, pb.size.y);
        float len = Mathf.Max(pb.size.x, pb.size.z);
        bool lenAlongX = pb.size.x >= pb.size.z;
        Object.DestroyImmediate(probe);

        float xs = segLen / Mathf.Max(0.01f, len);      // XZ 统一缩放
        float ys = height / h;
        int per = Mathf.Max(2, Mathf.RoundToInt((half * 2f) / segLen));

        for (int side = 0; side < 4; side++)
        {
            for (int i = 0; i < per; i++)
            {
                float t = -1f + 2f * (i + 0.5f) / per;
                Vector3 p; float rotY;
                float a = t * half;
                switch (side)
                {
                    case 0: p = new Vector3(a, 0f, half); rotY = lenAlongX ? 0f : 90f; break;     // 北
                    case 1: p = new Vector3(half, 0f, a); rotY = lenAlongX ? 90f : 0f; break;    // 东
                    case 2: p = new Vector3(a, 0f, -half); rotY = lenAlongX ? 0f : 90f; break;   // 南
                    default: p = new Vector3(-half, 0f, a); rotY = lenAlongX ? 90f : 0f; break;  // 西
                }
                var go = (GameObject)Object.Instantiate(asset);
                Temp.Add(go);
                go.name = "ConceptWall";
                SetLayer0(go);
                go.transform.localScale = new Vector3(xs, ys, xs);
                go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                go.transform.position = p;
                Snap2Ground(go, 0.20f);
            }
        }
    }

    // ==================== C：三层远景 ====================

    static void BuildScenery()
    {
        var rng = new System.Random(20261011);
        var near = new string[] { "rubble_half", "rubble_half", "floor_dirt_small_weeds" };
        var mid = new string[] { "wall", "pillar", "rubble_large", "trunk_medium_A", "barrel_large", "rubble_half" };

        // 近景：贴着墙根
        for (int side = 0; side < 4; side++)
            for (int i = 0; i < 8; i++)
            {
                float t = -1f + 2f * (i + 0.5f) / 8f;
                float off = 0.8f + (float)rng.NextDouble() * 3.2f;
                var p = OnSide(side, t, ringR, off);
                Place(near[rng.Next(near.Length)], p, 0.9f + (float)rng.NextDouble() * 0.9f, (float)rng.NextDouble() * 360f);
            }

        // 中景：稀疏、错落
        for (int side = 0; side < 4; side++)
            for (int i = 0; i < 4; i++)
            {
                float t = -1f + 2f * (i + 0.5f) / 4f;
                float off = 6.5f + (float)rng.NextDouble() * 22f;
                var p = OnSide(side, t, ringR, off);
                Place(mid[rng.Next(mid.Length)], p, 1.5f + (float)rng.NextDouble() * 1.8f, (float)rng.NextDouble() * 360f);
            }
    }

    static Vector3 OnSide(int side, float t, float half, float off)
    {
        float a = t * half;
        switch (side)
        {
            case 0: return new Vector3(a, 0f, half + off);
            case 1: return new Vector3(half + off, 0f, a);
            case 2: return new Vector3(a, 0f, -half - off);
            default: return new Vector3(-half - off, 0f, a);
        }
    }

    static void Place(string nm, Vector3 p, float sc, float rotY)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + nm + ".obj");
        if (asset == null) return;
        var go = (GameObject)Object.Instantiate(asset);
        Temp.Add(go);
        go.name = "ConceptScenery_" + nm;
        SetLayer0(go);
        go.transform.localScale = Vector3.one * Mathf.Max(0.05f, sc);
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        go.transform.position = p;
        Snap2Ground(go, 0.20f);
    }

    static void Snap2Ground(GameObject go, float groundY)
    {
        var b = Bounds(go);
        go.transform.position += new Vector3(0f, groundY - b.min.y, 0f);
    }

    // ==================== B：虚空材质 ====================

    static Material NewDark()
    {
        if (darkMat != null) return darkMat;
        var sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        darkMat = new Material(sh);
        if (darkMat.HasProperty("_Color")) darkMat.SetColor("_Color", new Color(0.035f, 0.040f, 0.052f));
        if (darkMat.HasProperty("_Glossiness")) darkMat.SetFloat("_Glossiness", 0.02f);
        if (darkMat.HasProperty("_Metallic")) darkMat.SetFloat("_Metallic", 0f);
        return darkMat;
    }

    // ==================== 状态管理 ====================

    static void HideAll(List<Transform> list)
    {
        foreach (var t in list)
            if (t != null && t.gameObject.activeSelf) { t.gameObject.SetActive(false); Hidden.Add(t.gameObject); }
    }

    static void Sb_Fog(bool on, Color c, float s, float e)
    {
        if (s == 0f && e == 0f)
        {
            // 只记录快照，不改
            fogOn = RenderSettings.fog; fogMode = RenderSettings.fogMode; fogColor = RenderSettings.fogColor;
            fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance; fogDensity = RenderSettings.fogDensity;
            return;
        }
        RenderSettings.fog = on;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = c;
        RenderSettings.fogStartDistance = s;
        RenderSettings.fogEndDistance = e;
    }

    static void Revert()
    {
        foreach (var g in Hidden) if (g != null) g.SetActive(true);
        Hidden.Clear();
        foreach (var g in Temp) if (g != null) Object.DestroyImmediate(g);
        Temp.Clear();
        if (floorBaseR != null && floorBaseOrig != null) floorBaseR.sharedMaterial = floorBaseOrig;
        RenderSettings.fog = fogOn; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogDensity = fogDensity;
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
