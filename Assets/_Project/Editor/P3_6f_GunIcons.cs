using UnityEditor;
using UnityEngine;
using System.IO;

/// <summary>【R5 2026-10-22】把 5 把基础枪渲染成卡片图标。
///
/// 规格（与待改清单 R5 一致）：
///   3/4 微俯（仰角 ~15°、方位 ~30°）· 统一机位 · 透明底 · 按最长边归一化
///   512×256 PNG，卡片内按 200×90 显示
/// 注意：必须在**有显卡**的情况下跑（不要加 -nographics），否则 RenderTexture 读不回来。
/// </summary>
public static class P3_6f_GunIcons
{
    const string OutDir = "Assets/_Project/Resources/GUNBOND/GunIcons";
    static readonly string[] Ids = { "AR", "SR", "GL", "FT", "SG" };
    const int W = 512, H = 256;

    [MenuItem("Tools/GUNBOND/R5 渲染枪械图标")]
    public static void Run()
    {
        if (!Directory.Exists(OutDir)) Directory.CreateDirectory(OutDir);

        var mat = Resources.Load<Material>("GUNBOND/M_Hero");
        if (mat == null) { Debug.LogError("[R5] 找不到 GUNBOND/M_Hero 材质"); return; }

        var camGO = new GameObject("IconCam", typeof(Camera));
        var cam = camGO.GetComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 0.36f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 20f;
        // 【修正】枪管朝 -Z：从「右侧偏前一点」看 → 拿到完整的侧影，而不是正面/俯视
        cam.transform.position = new Vector3(1.55f, 0.55f, -0.32f);
        cam.transform.LookAt(new Vector3(0f, 0f, -0.10f));

        var lightGO = new GameObject("KeyLight", typeof(Light));
        var light = lightGO.GetComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.Euler(38f, -35f, 0f);
        light.intensity = 1.3f;

        var fillGO = new GameObject("FillLight", typeof(Light));
        var fill = fillGO.GetComponent<Light>();
        fill.type = LightType.Directional;
        fill.transform.rotation = Quaternion.Euler(20f, 145f, 0f);
        fill.intensity = 0.45f;

        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;

        int ok = 0;
        foreach (var id in Ids)
        {
            var mesh = Resources.Load<Mesh>("GUNBOND/GUNBOND_Gun_" + id);
            if (mesh == null) { Debug.LogWarning("[R5] 缺网格 " + id); continue; }

            var go = new GameObject("M_" + id);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;

            // 按最长边归一化 → 5 张图视觉重量一致
            Bounds b = mesh.bounds;
            float maxDim = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            float s = 1.15f / Mathf.Max(0.001f, maxDim);
            go.transform.localScale = Vector3.one * s;
            go.transform.position = -b.center * s;

            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            tex.Apply();
            RenderTexture.active = null;

            string path = OutDir + "/" + id + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(go);
            ok++;
        }

        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(camGO);
        Object.DestroyImmediate(lightGO);
        Object.DestroyImmediate(fillGO);
        AssetDatabase.Refresh();

        foreach (var id in Ids)
        {
            string p = OutDir + "/" + id + ".png";
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) { Debug.LogWarning("[R5] 图未导入 " + p); continue; }
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            imp.maxTextureSize = 512;
            imp.SaveAndReimport();
        }

        AssetDatabase.Refresh();
        Debug.Log("[R5] 图标渲染完成 " + ok + "/5 -> " + OutDir);
    }
}
