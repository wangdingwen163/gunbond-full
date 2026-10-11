// P2.5-57 边界「墙外观感」四方案预演（★ 只读·绝不 SaveScene）
// 相机 = 真实 CameraFollow 位置（玩家 + (1,15,-22), euler(30,0,0), fov60）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_VoidConcept2
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\边界v2";

    static readonly List<GameObject> Temp = new List<GameObject>();
    static GameObject player; static Vector3 offset, camRotEuler; static float camFov, camFar;
    static CameraClearFlags camClear; static Color camBg; static Camera cam;
    static Renderer fbR;
    static Material skyOrig; static Material skyTmp;
    static bool fogOn; static FogMode fogMode; static Color fogColor; static float fogStart, fogEnd, fogDensity;

    [MenuItem("Tools/GUNBOND/边界-墙外观感四方案(只读)", false, 60)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }
        Directory.CreateDirectory(OutDir);

        var sb = new StringBuilder();
        cam = Camera.main;
        player = GameObject.FindGameObjectWithTag("Player");
        if (cam == null || player == null) { Debug.LogError("[VC2] 缺相机/玩家"); return; }
        offset = cam.transform.position - player.transform.position;
        camRotEuler = cam.transform.eulerAngles; camFov = cam.fieldOfView; camFar = cam.farClipPlane;
        camClear = cam.clearFlags; camBg = cam.backgroundColor;
        skyOrig = RenderSettings.skybox;
        fogOn = RenderSettings.fog; fogMode = RenderSettings.fogMode; fogColor = RenderSettings.fogColor;
        fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance; fogDensity = RenderSettings.fogDensity;
        var fb = GameObject.Find("FloorBase"); fbR = fb != null ? fb.GetComponent<Renderer>() : null;

        sb.AppendLine("== P2.5-57 墙外观感 四方案 ==");
        sb.AppendLine("相机偏移=" + offset.ToString("F2") + "  euler=" + camRotEuler.ToString("F1") + "  fov=" + camFov.ToString("F0"));
        sb.AppendLine("Skybox(原)=" + (skyOrig != null ? skyOrig.name + " shader=" + skyOrig.shader.name : "null"));
        if (skyOrig != null && skyOrig.HasProperty("_GroundColor"))
            sb.AppendLine("  原 _GroundColor=" + skyOrig.GetColor("_GroundColor") + "  _SkyTint=" + skyOrig.GetColor("_SkyTint")
                + "  _Exposure=" + skyOrig.GetFloat("_Exposure").ToString("F2"));
        sb.AppendLine("FloorBase renderer=" + (fbR != null ? ("enabled=" + fbR.enabled) : "无"));

        // 大件 enabled 快照（排查是否有巨大房间在渲染）
        sb.AppendLine();
        sb.AppendLine("---- 体积 top 12 的 renderer：enabled / activeInHierarchy ----");
        var all = new List<Renderer>();
        foreach (var r in Object.FindObjectsOfType<Renderer>()) { if (r == null || r is ParticleSystemRenderer) continue; all.Add(r); }
        all.Sort((a, b) => (b.bounds.size.x * b.bounds.size.y * b.bounds.size.z).CompareTo(a.bounds.size.x * a.bounds.size.y * a.bounds.size.z));
        for (int i = 0; i < Mathf.Min(12, all.Count); i++)
        {
            var r = all[i];
            sb.AppendLine("  " + Root(r.transform).PadRight(22) + " size=" + r.bounds.size.ToString("F1")
                + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null")
                + " enabled=" + r.enabled + " active=" + r.gameObject.activeInHierarchy);
        }

        // ================== C0 现状 ==================
        ShotAll("C0_现状");

        // ================== C1 撤砖 + 虚空压暗 ==================
        KillDirtRing();
        if (fbR != null) fbR.sharedMaterial = MkMat(new Color(0.020f, 0.024f, 0.032f));
        SetFog(new Color(0.020f, 0.024f, 0.032f), 25f, 75f);
        ShotAll("C1_撤砖_压暗");
        RevertMat();

        // ================== C2 撤砖 + 无外地面 + 天空压暗 ==================
        KillDirtRing();
        if (fbR != null) fbR.enabled = false;
        SetSky(new Color(0.014f, 0.017f, 0.024f));
        SetFog(new Color(0.024f, 0.029f, 0.038f), 24f, 72f);
        ShotAll("C2_无外地面_天空压暗");
        RevertSky(); if (fbR != null) fbR.enabled = true;

        // ================== C3 C2 + 墙外间隔石柱 ==================
        KillDirtRing();
        if (fbR != null) fbR.enabled = false;
        SetSky(new Color(0.014f, 0.017f, 0.024f));
        SetFog(new Color(0.024f, 0.029f, 0.038f), 24f, 72f);
        int pc = BuildOuterPillars();
        sb.AppendLine();
        sb.AppendLine("[C3] 墙外间隔石柱 = " + pc + " 件");
        ShotAll("C3_无外地面_石柱");
        RevertAll();

        File.WriteAllText(Path.Combine(OutDir, "void_concept2.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[VC2]\n" + sb.ToString());
    }

    // ---------------- 拍摄 ----------------
    static void ShotAll(string tag)
    {
        // ① 玩家在南墙根（真实跟随相机 = 最难看的角度）
        Follow(new Vector3(0f, player.transform.position.y, -38.6f));
        Render("_1_南墙根", tag);
        // ② 玩家在中央
        Follow(player.transform.position);
        Render("_2_中央", tag);
        // ③ 玩家在西墙根
        Follow(new Vector3(-38.6f, player.transform.position.y, 0f));
        Render("_3_西墙根", tag);
        // ④ 玩家在北墙根
        Follow(new Vector3(0f, player.transform.position.y, 38.6f));
        Render("_4_北墙根", tag);
    }

    static void Follow(Vector3 p) { player.transform.position = p; cam.transform.position = p + offset; cam.transform.rotation = Quaternion.Euler(camRotEuler); }

    static void Render(string view, string tag)
    {
        var go = new GameObject("VC2Cam");
        var c = go.AddComponent<Camera>();
        c.transform.position = cam.transform.position; c.transform.rotation = cam.transform.rotation;
        c.fieldOfView = camFov; c.clearFlags = cam.clearFlags; c.backgroundColor = cam.backgroundColor;
        c.nearClipPlane = 0.05f; c.farClipPlane = Mathf.Max(camFar, 200f); c.cullingMask = -1; c.allowHDR = false;
        int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, tag + view + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
    }

    // ---------------- 施工 ----------------
    static void KillDirtRing()
    {
        var g = GameObject.Find("VoidDirtRing");
        if (g != null) { g.SetActive(false); Temp.Add(g); }
    }

    static int BuildOuterPillars()
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/wall.obj");
        if (asset == null) return 0;
        var probe = (GameObject)Object.Instantiate(asset);
        var pb = B(probe); float h = Mathf.Max(0.01f, pb.size.y); float len = Mathf.Max(pb.size.x, pb.size.z);
        bool alongX = pb.size.x >= pb.size.z; Object.DestroyImmediate(probe);

        var root = new GameObject("TmpPillarRing"); Temp.Add(root);
        float R = 41.6f, segLen = 2.7f; int per = Mathf.RoundToInt(R * 2f / segLen);
        int n = 0;
        for (int side = 0; side < 4; side++)
            for (int i = 0; i < per; i += 8)
            {
                float t = -1f + 2f * (i + 0.5f) / per; float a = t * R; Vector3 p; float rotY;
                switch (side)
                {
                    case 0: p = new Vector3(a, 0f, R); rotY = alongX ? 0f : 90f; break;
                    case 1: p = new Vector3(R, 0f, a); rotY = alongX ? 90f : 0f; break;
                    case 2: p = new Vector3(a, 0f, -R); rotY = alongX ? 0f : 90f; break;
                    default: p = new Vector3(-R, 0f, a); rotY = alongX ? 90f : 0f; break;
                }
                var go = (GameObject)Object.Instantiate(asset, root.transform);
                go.name = "TmpPil"; SetL0(go);
                float xs = segLen / Mathf.Max(0.01f, len), ys = 1.2f / h;
                go.transform.localScale = new Vector3(xs, ys, xs * 1.15f);
                go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                go.transform.position = p;
                var b = B(go); go.transform.position += new Vector3(0f, 0.20f - b.min.y, 0f);
                n++;
            }
        return n;
    }

    // ---------------- 状态 ----------------
    static void SetSky(Color ground)
    {
        if (skyOrig == null) return;
        skyTmp = new Material(skyOrig);
        if (skyTmp.HasProperty("_GroundColor")) skyTmp.SetColor("_GroundColor", ground);
        if (skyTmp.HasProperty("_Exposure")) skyTmp.SetFloat("_Exposure", skyTmp.GetFloat("_Exposure") * 0.85f);
        RenderSettings.skybox = skyTmp;
    }
    static void RevertSky() { RenderSettings.skybox = skyOrig; if (skyTmp != null) Object.DestroyImmediate(skyTmp); skyTmp = null; }

    static Material MkMat(Color c)
    {
        var sh = Shader.Find("Standard"); if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        var m = new Material(sh);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.02f);
        return m;
    }
    static void RevertMat() { if (fbR != null) fbR.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Generated/Materials/M_Void.mat"); }

    static void SetFog(Color c, float s, float e)
    { RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = c; RenderSettings.fogStartDistance = s; RenderSettings.fogEndDistance = e; }

    static void RevertAll()
    {
        foreach (var g in Temp) if (g != null) { g.SetActive(true); Object.DestroyImmediate(g); }
        Temp.Clear();
        RevertSky(); RevertMat();
        RenderSettings.fog = fogOn; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogDensity = fogDensity;
        if (player != null) player.transform.position = new Vector3(0f, player.transform.position.y, 0f);
    }

    static string Root(Transform t) { while (t.parent != null) t = t.parent; return t.name; }
    static void SetL0(GameObject g) { g.layer = 0; foreach (Transform t in g.transform) SetL0(t.gameObject); }
    static Bounds B(GameObject root)
    {
        bool first = true; Bounds b = default(Bounds);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        { if (r == null || r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
}
