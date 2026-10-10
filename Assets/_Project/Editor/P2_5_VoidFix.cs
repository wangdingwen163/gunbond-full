// P2.5-53 「墙外黑边」四个解法预演（只读·不保存场景）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_VoidFix
{
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    static readonly List<GameObject> Temp = new List<GameObject>();
    static Renderer fbR; static Material fbOrig;
    static bool fogOn; static FogMode fogMode; static Color fogColor; static float fogStart, fogEnd, fogDensity;
    static Camera cam; static CameraClearFlags camClear; static Color camBg;

    [MenuItem("Tools/GUNBOND/边界-黑边四解法预演(只读)", false, 55)]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-53 墙外黑边 四解法预演 ==");

        var fb = GameObject.Find("FloorBase");
        fbR = fb != null ? fb.GetComponentInChildren<Renderer>() : null;
        if (fbR != null) fbOrig = fbR.sharedMaterial;
        cam = Camera.main;
        Snapshot();

        var pit = new Color(0.030f, 0.035f, 0.046f);
        var haze = new Color(0.085f, 0.095f, 0.115f);

        Shot("V0_现状");                                                   // 现状（已落地的虚空）

        SetVoid(new Color(0.075f, 0.082f, 0.098f));                        // V1 提亮
        Sb_Fog(true, haze, 30f, 85f);
        Shot("V1_提亮_虚空+雾色");
        Revert(false);

        SetVoid(new Color(0.060f, 0.066f, 0.080f));                        // V2 雾提前
        Sb_Fog(true, new Color(0.090f, 0.100f, 0.120f), 16f, 64f);
        Shot("V2_雾提前16-64");
        Revert(false);

        SetVoid(pit);                                                      // V3 墙外过渡地砖
        Sb_Fog(true, haze, 40f, 95f);
        BuildDirtRing(40f, 48f);
        Shot("V3_墙外过渡地砖");
        Revert(true);

        SetVoid(pit);                                                      // V4 天空也变暗
        Sb_Fog(true, haze, 30f, 85f);
        camClear = cam.clearFlags; camBg = cam.backgroundColor;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.055f, 0.062f, 0.078f);
        Shot("V4_天空也变暗");
        cam.clearFlags = camClear; cam.backgroundColor = camBg;
        Revert(false);

        File.WriteAllText(Path.Combine(OutDir, "voidfix.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        // ★ 不 SaveScene
    }

    static void Shot(string tag)
    {
        var a = new Vector3(0f, 3.2f, 33f);
        Render(a, Quaternion.LookRotation(new Vector3(0f, 1.2f, 62f) - a), 55f, tag + "_贴北墙往外");
        var b = new Vector3(0f, 9f, 6f);
        Render(b, Quaternion.LookRotation(new Vector3(0f, 1.0f, 39.5f) - b), 50f, tag + "_场内看北墙");
    }

    // ---------- 墙外过渡地砖环 ----------
    static void BuildDirtRing(float r0, float r1)
    {
        var names = new string[] { "floor_dirt_large_rocky", "floor_dirt_large" };
        var probe = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + names[1] + ".obj"));
        var pb = Bounds(probe);
        float tile = Mathf.Max(pb.size.x, pb.size.z);
        Object.DestroyImmediate(probe);
        if (tile <= 0.1f) tile = 4f;

        var root = new GameObject("TempDirtRing");
        Temp.Add(root);
        int rows = Mathf.Max(1, Mathf.CeilToInt((r1 - r0) / tile));
        int total = 0;

        for (int side = 0; side < 4; side++)
            for (int rr = 0; rr < rows; rr++)
            {
                float ring = r0 + tile * (rr + 0.5f);
                if (ring > r1) break;
                int per = Mathf.Max(2, Mathf.RoundToInt(ring * 2f / tile));
                for (int i = 0; i < per; i++)
                {
                    float t = -1f + 2f * (i + 0.5f) / per;
                    float a = t * ring;
                    Vector3 p;
                    switch (side)
                    {
                        case 0: p = new Vector3(a, 0f, ring); break;
                        case 1: p = new Vector3(ring, 0f, a); break;
                        case 2: p = new Vector3(a, 0f, -ring); break;
                        default: p = new Vector3(-ring, 0f, a); break;
                    }
                    var nm = names[(i + rr + side) % names.Length];
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + nm + ".obj");
                    if (asset == null) continue;
                    var go = (GameObject)Object.Instantiate(asset, root.transform);
                    go.name = "TempDirt";
                    SetLayer0(go);
                    var b0 = Bounds(go);
                    go.transform.localScale = Vector3.one * (tile / Mathf.Max(0.01f, Mathf.Max(b0.size.x, b0.size.z)));
                    go.transform.rotation = Quaternion.Euler(0f, 90f * side, 0f);
                    go.transform.position = p;
                    var b = Bounds(go);
                    go.transform.position += new Vector3(0f, 0.20f - b.min.y, 0f);
                    total++;
                }
            }
        Debug.Log("[V3] 过渡地砖 = " + total + " 件，tile=" + tile.ToString("F2") + "m");
    }

    // ---------- 状态 ----------
    static void SetVoid(Color c)
    {
        if (fbR == null) return;
        var sh = Shader.Find("Standard"); if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        var m = new Material(sh);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.02f);
        fbR.sharedMaterial = m;
    }

    static void Snapshot()
    {
        fogOn = RenderSettings.fog; fogMode = RenderSettings.fogMode; fogColor = RenderSettings.fogColor;
        fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance; fogDensity = RenderSettings.fogDensity;
    }

    static void Sb_Fog(bool on, Color c, float s, float e)
    {
        RenderSettings.fog = on; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = c;
        RenderSettings.fogStartDistance = s; RenderSettings.fogEndDistance = e;
    }

    static void Revert(bool clearTemp)
    {
        if (fbR != null && fbOrig != null) fbR.sharedMaterial = fbOrig;
        RenderSettings.fog = fogOn; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogDensity = fogDensity;
        if (clearTemp)
        {
            foreach (var g in Temp) if (g != null) Object.DestroyImmediate(g);
            Temp.Clear();
        }
    }

    static void Render(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("FixCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = cam != null ? cam.clearFlags : CameraClearFlags.Skybox;
        c.backgroundColor = cam != null ? cam.backgroundColor : Color.black;
        c.nearClipPlane = 0.05f; c.farClipPlane = 300f;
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
