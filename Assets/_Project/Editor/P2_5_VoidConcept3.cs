// P2.5-58 追加两个候选方向（★ 只读·绝不 SaveScene）
//  B = 撤砖 + 保留暗色地台(±44) + 天空压暗
//  E = 撤砖 + 关外地面 + y=-30 深渊板(浮空平台感) + 天空压暗   ← 推荐
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_VoidConcept3
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\边界v2";

    static readonly List<GameObject> Temp = new List<GameObject>();
    static GameObject player, dirt, abyss; static Vector3 offset, camRotEuler;
    static float camFov, camFar; static CameraClearFlags camClear; static Color camBg; static Camera cam;
    static Renderer fbR; static Material fbOrig; static Material skyOrig, skyTmp;
    static bool fogOn; static FogMode fogMode; static Color fogColor; static float fogStart, fogEnd, fogDensity;

    [MenuItem("Tools/GUNBOND/边界-追加B与E方案(只读)", false, 61)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }
        Directory.CreateDirectory(OutDir);

        cam = Camera.main; player = GameObject.FindGameObjectWithTag("Player");
        if (cam == null || player == null) { Debug.LogError("[VC3] 缺相机/玩家"); return; }
        offset = cam.transform.position - player.transform.position;
        camRotEuler = cam.transform.eulerAngles; camFov = cam.fieldOfView; camFar = cam.farClipPlane;
        camClear = cam.clearFlags; camBg = cam.backgroundColor;
        skyOrig = RenderSettings.skybox;
        fogOn = RenderSettings.fog; fogMode = RenderSettings.fogMode; fogColor = RenderSettings.fogColor;
        fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance; fogDensity = RenderSettings.fogDensity;
        var fb = GameObject.Find("FloorBase"); fbR = fb != null ? fb.GetComponent<Renderer>() : null; if (fbR != null) fbOrig = fbR.sharedMaterial;
        dirt = GameObject.Find("VoidDirtRing");

        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-58 追加方向 B / E ==");

        // ---------- B：撤砖 + 暗地台 + 天空压暗 ----------
        if (dirt != null) dirt.SetActive(false);
        if (fbR != null) fbR.sharedMaterial = MkMat(new Color(0.022f, 0.026f, 0.034f));
        SetSky(new Color(0.055f, 0.063f, 0.078f), 1.00f);
        SetFog(new Color(0.040f, 0.046f, 0.058f), 24f, 72f);
        ShotAll("B_暗地台_天空压暗");
        sb.AppendLine("[B] 撤地砖 + M_Void 0.022 + sky(0.055,0.063,0.078) expo1.0 + 雾(0.040,0.046,0.058) 24→72");
        RevertMat();

        // ---------- E：撤砖 + 关外地面 + 深渊板 ----------
        if (dirt != null) dirt.SetActive(false);
        if (fbR != null) fbR.enabled = false;
        abyss = GameObject.CreatePrimitive(PrimitiveType.Plane);
        abyss.name = "TmpAbyss"; Temp.Add(abyss);
        Object.DestroyImmediate(abyss.GetComponent<Collider>());
        abyss.transform.position = new Vector3(0f, -30f, 0f);
        abyss.transform.localScale = new Vector3(60f, 1f, 60f);      // 600m x 600m
        abyss.GetComponent<Renderer>().sharedMaterial = MkMat(new Color(0.010f, 0.012f, 0.017f));
        SetSky(new Color(0.030f, 0.036f, 0.046f), 1.00f);
        SetFog(new Color(0.030f, 0.036f, 0.046f), 24f, 72f);
        ShotAll("E_浮空平台_深渊板");
        sb.AppendLine("[E] 撤地砖 + 关 FloorBase 可见 + 深渊板 y=-30 (±300m, 色0.010) + sky=雾色(0.030,0.036,0.046) + 雾 24→72");
        RevertAll();

        File.WriteAllText(Path.Combine(OutDir, "void_concept3.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[VC3]\n" + sb.ToString());
    }

    static void ShotAll(string tag)
    {
        Follow(new Vector3(0f, player.transform.position.y, -38.6f)); Render("_1_南墙根", tag);
        Follow(new Vector3(0f, player.transform.position.y, 0f));      Render("_2_中央", tag);
        Follow(new Vector3(-38.6f, player.transform.position.y, 0f));  Render("_3_西墙根", tag);
        Follow(new Vector3(0f, player.transform.position.y, 38.6f));   Render("_4_北墙根", tag);
    }

    static void Follow(Vector3 p) { player.transform.position = p; cam.transform.position = p + offset; cam.transform.rotation = Quaternion.Euler(camRotEuler); }

    static void Render(string view, string tag)
    {
        var go = new GameObject("VC3Cam");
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

    static void SetSky(Color ground, float expo)
    {
        if (skyOrig == null) return;
        skyTmp = new Material(skyOrig);
        if (skyTmp.HasProperty("_GroundColor")) skyTmp.SetColor("_GroundColor", ground);
        if (skyTmp.HasProperty("_SkyTint")) skyTmp.SetColor("_SkyTint", new Color(0.42f, 0.45f, 0.52f));
        if (skyTmp.HasProperty("_Exposure")) skyTmp.SetFloat("_Exposure", expo);
        RenderSettings.skybox = skyTmp;
    }
    static Material MkMat(Color c)
    {
        var sh = Shader.Find("Standard"); if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        var m = new Material(sh);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.02f);
        return m;
    }
    static void RevertMat() { if (fbR != null) fbR.sharedMaterial = fbOrig; }
    static void SetFog(Color c, float s, float e)
    { RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = c; RenderSettings.fogStartDistance = s; RenderSettings.fogEndDistance = e; }

    static void RevertAll()
    {
        foreach (var g in Temp) if (g != null) Object.DestroyImmediate(g);
        Temp.Clear();
        if (skyTmp != null) { RenderSettings.skybox = skyOrig; Object.DestroyImmediate(skyTmp); skyTmp = null; }
        RevertMat();
        if (fbR != null) fbR.enabled = true;
        if (dirt != null) dirt.SetActive(true);
        RenderSettings.fog = fogOn; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogDensity = fogDensity;
        if (player != null) player.transform.position = new Vector3(0f, player.transform.position.y, 0f);
    }
}
