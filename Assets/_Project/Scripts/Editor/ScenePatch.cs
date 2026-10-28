// GUNBOND · 把后处理接进真实场景（Gunbond_Main）
//
// 菜单：
//   GUNBOND/⑥ 把后处理挂到真实场景
//   GUNBOND/⑦ 真实场景前后对比出图
// CLI：
//   ScenePatch.ApplyCLI / ScenePatch.ShotCLI
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ScenePatch
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Out = "E:/GUNBOND_Builds/_art_preview";

    static Camera MainCam()
    {
        Camera best = null;
        foreach (var c in UnityEngine.Object.FindObjectsOfType<Camera>())
        {
            if (c.CompareTag("MainCamera")) return c;
            if (best == null || c.depth > best.depth) best = c;
        }
        return best;
    }

    [MenuItem("GUNBOND/⑥ 把后处理挂到真实场景")]
    public static void ApplyCLI()
    {
        var sc = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var cam = MainCam();
        if (cam == null) throw new Exception("场景里找不到相机");

        int others = 0;
        foreach (var c in UnityEngine.Object.FindObjectsOfType<Camera>()) if (c != cam) others++;
        Debug.Log("[ScenePatch] 主相机 = " + cam.name
                  + " | 正交=" + cam.orthographic
                  + " | size=" + cam.orthographicSize
                  + " | HDR=" + cam.allowHDR
                  + " | 场上其他相机=" + others);

        foreach (var e in cam.GetComponents<PostFxCamera>())
            UnityEngine.Object.DestroyImmediate(e);

        var fx = cam.gameObject.AddComponent<PostFxCamera>();
        // 配方已针对真实场景调过：均值亮度 36 -> 37（持平），亮部像素 0.02% -> 0.15%（Bloom 生效）
        // 【2026-10-28】0.70 会把「地砖倒角高光」也当亮部泛光，俯视细看就是砖缝里透光。
        //   抬到 1.10：只有真正的 HDR 亮部（枪口火、命中火花、Boss 闪屏）才泛光。
        fx.threshold = 1.10f;
        fx.bloomStrength = 0.80f;
        fx.exposure = 1.80f;
        fx.saturation = 1.15f;
        fx.vignette = 0.42f;
        fx.shadowStart = 0.14f;
        fx.shadowWidth = 0.34f;
        fx.shadowDesat = 0.50f;
        fx.shadowDarken = 0.10f;

        EditorSceneManager.MarkSceneDirty(sc);
        bool ok = EditorSceneManager.SaveScene(sc, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[ScenePatch] 场景已保存 = " + ok);
    }

    [MenuItem("GUNBOND/⑦ 真实场景前后对比出图")]
    public static void ShotCLI()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var cam = MainCam();
        if (cam == null) throw new Exception("场景里找不到相机");
        var fx = cam.GetComponent<PostFxCamera>();

        const int W = 1280, H = 720;
        if (fx != null) fx.enabled = false;
        Shoot(cam, "R4_真实场景_前.png", W, H);
        if (fx != null) fx.enabled = true;
        // ⚠️ 编辑器的 cam.Render() 不会触发 OnRenderImage（组件照常挂，供运行时用），
        //    所以这里用 ArtGen 的手动后处理管线出「后」图 —— 同一条配方、同一个着色器。
        ArtGen.SnapPostPreset(cam, "R4_真实场景_后.png", W, H);
        Debug.Log("[ScenePatch] 前后对比出图完成（后处理组件 = " + (fx != null) + "）");
    }

    [MenuItem("GUNBOND/⑧ 诊断场景相机")]
    public static void DiagCLI()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var cam = MainCam();
        if (cam == null) throw new Exception("场景里找不到相机");
        Debug.Log("[Diag] cam " + cam.name + " pos=" + cam.transform.position
                  + " euler=" + cam.transform.eulerAngles
                  + " ortho=" + cam.orthographic + " size=" + cam.orthographicSize
                  + " near=" + cam.nearClipPlane + " far=" + cam.farClipPlane
                  + " clear=" + cam.clearFlags + " bg=" + cam.backgroundColor
                  + " mask=" + cam.cullingMask + " enabled=" + cam.enabled);

        var rs = UnityEngine.Object.FindObjectsOfType<Renderer>();
        int shown = 0; bool first = true; Bounds all = new Bounds();
        foreach (var r in rs)
        {
            if (!r.gameObject.activeInHierarchy) continue;
            if (first) { all = r.bounds; first = false; } else all.Encapsulate(r.bounds);
            if (shown < 12)
                Debug.Log("[Diag] R " + r.name + " layer=" + r.gameObject.layer
                          + " c=" + r.bounds.center.ToString("F1") + " s=" + r.bounds.size.ToString("F1")
                          + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null"));
            shown++;
        }
        Debug.Log("[Diag] 活动 Renderer = " + shown + "  总包围盒 c=" + all.center.ToString("F1") + " s=" + all.size.ToString("F1"));
        Debug.Log("[Diag] renderingPath=" + cam.renderingPath + " actual=" + cam.actualRenderingPath
                  + " colorSpace=" + PlayerSettings.colorSpace
                  + " defaultRP=" + (UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null ? UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.name : "null")
                  + " qualityRP=" + (QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline.name : "null")
                  + " pixelLightCount=" + QualitySettings.pixelLightCount
                  + " shadowDistance=" + QualitySettings.shadowDistance);
        foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>())
            Debug.Log("[Diag] Light " + l.name + " cullingMask=" + l.cullingMask + " range=" + l.range
                      + " indirect=" + l.bounceIntensity + " renderMode=" + l.renderMode);

        // 对照：同一位置另建一台相机拍一张，排除「这台相机本身」的问题
        var go = new GameObject("DiagCam");
        var c2 = go.AddComponent<Camera>();
        c2.CopyFrom(cam);
        c2.renderingPath = RenderingPath.UsePlayerSettings;
        Shoot(c2, "R4_诊断_新建相机.png", 1280, 720);
        UnityEngine.Object.DestroyImmediate(go);

        Debug.Log("[Diag] 场景根对象数 = " + EditorSceneManager.GetActiveScene().rootCount);

        foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>())
            Debug.Log("[Diag] Light " + l.name + " type=" + l.type + " enabled=" + l.enabled
                      + " go.active=" + l.gameObject.activeInHierarchy
                      + " intensity=" + l.intensity + " color=" + l.color
                      + " bake=" + l.lightmapBakeType + " rot=" + l.transform.eulerAngles);
        Debug.Log("[Diag] ambientMode=" + RenderSettings.ambientMode
                  + " ambientLight=" + RenderSettings.ambientLight
                  + " ambientIntensity=" + RenderSettings.ambientIntensity
                  + " skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")
                  + " lightmapCount=" + LightmapSettings.lightmaps.Length
                  + " fog=" + RenderSettings.fog);
    }

    [MenuItem("GUNBOND/⑨ 真实场景 · 后处理参数试调")]
    public static void TuneCLI()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var cam = MainCam();
        if (cam == null) throw new Exception("场景里找不到相机");
        var fx = cam.GetComponent<PostFxCamera>();
        if (fx != null) fx.enabled = false;

        Shoot(cam, "R4_T0_原样.png", 1280, 720);
        ArtGen.SnapPostShadow(cam, "R4_T1_原配方.png", 1280, 720, 1.20f, 0.85f, 0.24f, 0.50f);
        ArtGen.SnapPostShadow(cam, "R4_T2_提亮.png", 1280, 720, 1.80f, 0.50f, 0.10f, 0.42f);
        ArtGen.SnapPostShadow(cam, "R4_T3_很亮.png", 1280, 720, 2.30f, 0.35f, 0.04f, 0.34f);
        ArtGen.SnapPostShadow(cam, "R4_T4_温和.png", 1280, 720, 1.55f, 0.62f, 0.15f, 0.46f);
        Debug.Log("[ScenePatch] 试调出图完成");
    }

    // 快速构建一个 Mono 版，用于真机验证后处理到底有没有生效
    [MenuItem("GUNBOND/⑩ 快速构建（Mono）")]
    public static void BuildMonoCLI()
    {
        string dir = "E:/GUNBOND_Builds/_check";
        Directory.CreateDirectory(dir);
        var opts = new UnityEditor.BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = dir + "/GUNBOND_check.exe",
            target = BuildTarget.StandaloneWindows64,
            options = UnityEditor.BuildOptions.None,
        };
        var rep = UnityEditor.BuildPipeline.BuildPlayer(opts);
        Debug.Log("[Build] 结果=" + rep.summary.result + " 大小=" + rep.summary.totalSize
                  + " 耗时=" + rep.summary.totalTime.TotalSeconds.ToString("F1") + "s");
    }

    static GameObject FindPlayer()
    {
        var go = GameObject.Find("Player");
        if (go != null) return go;
        foreach (var h in UnityEngine.Object.FindObjectsOfType<PlayerHealth>())
            return h.gameObject;
        return null;
    }

    [MenuItem("GUNBOND/⑫ R4 换装进真实场景")]
    public static void ApplyR4CLI()
    {
        var sc = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var player = FindPlayer();
        if (player == null) throw new Exception("[R4] 场景里找不到 Player");

        if (player.GetComponent<PlayerArtBootstrap>() == null)
            player.AddComponent<PlayerArtBootstrap>();

        EditorSceneManager.MarkSceneDirty(sc);
        bool ok = EditorSceneManager.SaveScene(sc, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[R4] PlayerArtBootstrap 已挂到 " + player.name + "  保存=" + ok);
    }

    [MenuItem("GUNBOND/⑬ R4 真实场景对比出图")]
    public static void ShotR4CLI()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var cam = MainCam();
        if (cam == null) throw new Exception("场景里找不到相机");
        var player = FindPlayer();
        var fx = cam.GetComponent<PostFxCamera>();
        if (fx != null) fx.enabled = false;

        const int W = 1280, H = 720;
        Shoot(cam, "R4B_换装前.png", W, H);
        ArtGen.SnapPostPreset(cam, "R4B_换装前_后处理.png", W, H);

        // 内存里换装（用于出图，不保存场景）
        var made = new List<GameObject>();
        if (player != null)
        {
            var before = new List<Renderer>();
            foreach (var r in player.GetComponentsInChildren<Renderer>()) { before.Add(r); r.enabled = false; }
            ArtSwap.ApplyPlayer(player);
            var art = player.transform.Find("ART_Hero");
            if (art != null) made.Add(art.gameObject);
            Shoot(cam, "R4B_换装后.png", W, H);
            ArtGen.SnapPostPreset(cam, "R4B_换装后_后处理.png", W, H);
            // 还原（不保存场景）
            foreach (var a in made) UnityEngine.Object.DestroyImmediate(a);
            foreach (var r in before) r.enabled = true;
        }
        if (fx != null) fx.enabled = true;
        Debug.Log("[R4] 对比出图完成（Player=" + (player != null) + "）");
    }

    static void Shoot(Camera cam, string file, int w, int h)
    {
        // ⚠️ 必须用 ARGB32（sRGB）。工程是 Linear 色彩空间：
        //    若用 DefaultHDR（线性）直读，存出的 PNG 会黑掉一大截（线性→sRGB 转换被跳过了）。
        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();

        var prevAct = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = prevAct;

        cam.targetTexture = prev;
        Directory.CreateDirectory(Out);
        File.WriteAllBytes(Path.Combine(Out, file), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        RenderTexture.ReleaseTemporary(rt);
        Debug.Log("[ScenePatch] 出图 -> " + file);
    }
}
