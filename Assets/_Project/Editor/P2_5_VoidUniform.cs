// P2.5-60 边界「墙外」统一色 —— 预演 4 档 + 落地  —— 预演只读；Land 会 SaveScene
// 思路：干脆让墙外「没有几何体」，全靠 相机 clear=SolidColor（=雾色）填充
//       => 近处/远处/天空全是同一个颜色，物理上不可能出现接缝
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_VoidUniform
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutRoot = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\边界v2\uniform";

    // K 档位（gamma 值 ≈ 最终像素值）：偏蓝灰
    static readonly Color[] KS = new Color[] {
        new Color(0.040f, 0.048f, 0.062f),   // L≈12  极暗
        new Color(0.070f, 0.082f, 0.104f),   // L≈20  暗
        new Color(0.110f, 0.126f, 0.156f),   // L≈30  中暗
        new Color(0.165f, 0.186f, 0.225f),   // L≈45  中
    };
    static readonly string[] KNAME = { "K1_极暗_L12", "K2_暗_L20", "K3_中暗_L30", "K4_中_L45" };

    static GameObject player, abyss; static Vector3 offset, camRotEuler;
    static float camFov, camFar; static Camera cam; static CameraClearFlags camClear; static Color camBg;
    static bool fogOn; static FogMode fogMode; static Color fogColor; static float fogStart, fogEnd, fogDensity;

    [MenuItem("Tools/GUNBOND/边界-统一色预演(只读)", false, 66)]
    public static void Preview()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }
        Directory.CreateDirectory(OutRoot);

        cam = Camera.main; player = GameObject.FindGameObjectWithTag("Player");
        if (cam == null || player == null) { Debug.LogError("[UNI] 缺相机/玩家"); return; }
        offset = cam.transform.position - player.transform.position;
        camRotEuler = cam.transform.eulerAngles; camFov = cam.fieldOfView; camFar = cam.farClipPlane;
        camClear = cam.clearFlags; camBg = cam.backgroundColor;
        fogOn = RenderSettings.fog; fogMode = RenderSettings.fogMode; fogColor = RenderSettings.fogColor;
        fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance; fogDensity = RenderSettings.fogDensity;

        abyss = GameObject.Find("AbyssFloor");
        bool abyssWasActive = abyss != null && abyss.activeSelf;
        if (abyss != null) abyss.SetActive(false);          // 预演：先拿掉深渊板

        var sb = new StringBuilder(); sb.AppendLine("== P2.5-60 墙外统一色 预演 ==");
        sb.AppendLine("相机偏移=" + offset.ToString("F2") + " euler=" + camRotEuler.ToString("F1") + " 原clear=" + camClear);
        sb.AppendLine("深渊板 AbyssFloor 存在=" + (abyss != null) + " 预演时隐藏=True");

        for (int i = 0; i < KS.Length; i++)
        {
            var K = KS[i];
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = K;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = K; RenderSettings.fogStartDistance = 22f; RenderSettings.fogEndDistance = 70f;

            Shot("西墙根", new Vector3(-38.6f, player.transform.position.y, 0f), KNAME[i] + "_西墙根");
            Shot("南墙根", new Vector3(0f, player.transform.position.y, -38.6f), KNAME[i] + "_南墙根");
            Shot("东墙根", new Vector3(38.6f, player.transform.position.y, 0f), KNAME[i] + "_东墙根");
            Shot("中央",   new Vector3(0f, player.transform.position.y, 0f),     KNAME[i] + "_中央");
            sb.AppendLine("  " + KNAME[i] + "  K(gamma)=" + K.ToString("F3"));
        }

        // 还原
        cam.clearFlags = camClear; cam.backgroundColor = camBg;
        RenderSettings.fog = fogOn; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogDensity = fogDensity;
        if (abyss != null) abyss.SetActive(abyssWasActive);
        if (player != null) player.transform.position = new Vector3(0f, player.transform.position.y, 0f);

        File.WriteAllText(Path.Combine(OutRoot, "uniform_preview.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[UNI]\n" + sb.ToString());
    }

    // ==================== 落地 ====================
    const int PICK = 3;   // ← 选中的档位（0-based）：K4 中 L46（用户 2026-10-11 17:23 选定）

    [MenuItem("Tools/GUNBOND/边界-统一色落地", false, 67)]
    public static void Land()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }
        var sb = new StringBuilder(); sb.AppendLine("== P2.5-60 墙外统一色 落地 ==");
        var K = KS[PICK];
        sb.AppendLine("统一色 K = " + KNAME[PICK] + "  " + K.ToString("F3") + "（相机背景 = 雾色）");

        // ① 删深渊板（外面不再需要任何几何体）
        var ab = GameObject.Find("AbyssFloor");
        if (ab != null) { Object.DestroyImmediate(ab); sb.AppendLine("① 删除 AbyssFloor ✓"); }
        else sb.AppendLine("① AbyssFloor 本就不存在");

        // ② 相机 clear = SolidColor
        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = K;
            EditorUtility.SetDirty(cam);
            sb.AppendLine("② 主相机 clear=SolidColor  bg=" + K);
        }
        else sb.AppendLine("② !! 找不到 Camera.main");

        // ③ 雾 = 同色
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = K; RenderSettings.fogStartDistance = 22f; RenderSettings.fogEndDistance = 70f;
        sb.AppendLine("③ 雾 = Linear 同色 22→70");

        // ④ 兜底确认：墙外不该还有可见几何
        int outN = 0;
        foreach (var r in Object.FindObjectsOfType<Renderer>())
        {
            if (r == null || !r.enabled || r is ParticleSystemRenderer) continue;
            float d = Mathf.Max(Mathf.Abs(r.bounds.center.x), Mathf.Abs(r.bounds.center.z));
            if (d > 41f) outN++;
        }
        sb.AppendLine("④ 墙外(>41) 仍可见的渲染器 = " + outN);
        var dirt = GameObject.Find("VoidDirtRing");
        sb.AppendLine("   VoidDirtRing = " + (dirt == null ? "已删 ✓" : "!! 仍在"));
        var fb = GameObject.Find("FloorBase");
        var fbR = fb != null ? fb.GetComponent<Renderer>() : null;
        sb.AppendLine("   FloorBase 可见 = " + (fbR != null && fbR.enabled));

        EditorSceneManager.MarkSceneDirty(scene);
        sb.AppendLine("场景保存 = " + EditorSceneManager.SaveScene(scene));
        File.WriteAllText(Path.Combine(OutRoot, "uniform_land.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[UNI-Land]\n" + sb.ToString());
    }

    static void Shot(string tag, Vector3 p, string file)
    {
        player.transform.position = p;
        cam.transform.position = p + offset; cam.transform.rotation = Quaternion.Euler(camRotEuler);
        var go = new GameObject("UCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = cam.transform.position; c.transform.rotation = cam.transform.rotation;
        c.fieldOfView = camFov; c.clearFlags = cam.clearFlags; c.backgroundColor = cam.backgroundColor;
        c.nearClipPlane = 0.05f; c.farClipPlane = Mathf.Max(camFar, 200f); c.cullingMask = -1; c.allowHDR = false;
        int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutRoot, file + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
    }
}
