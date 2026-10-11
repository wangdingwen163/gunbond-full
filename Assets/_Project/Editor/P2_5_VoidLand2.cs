// P2.5-59 边界「墙外观感」落地  —— ★ 会 SaveScene
//   E = 撤过渡地砖 + 关 FloorBase 可见 + y=-30 深渊板 + 天空盒压暗 + 雾贴合   ← 本次落地
//   B / C 为备选（一键切换）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_VoidLand2
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string MatDir = "Assets/_Project/Art/Generated/Materials";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\边界v2";

    // ---- 参数 ----
    static readonly Color AbyssCol = new Color(0.010f, 0.012f, 0.017f);
    static readonly Color SkyGround = new Color(0.030f, 0.036f, 0.046f);
    static readonly Color SkyTint = new Color(0.42f, 0.45f, 0.52f);
    static readonly Color FogCol = new Color(0.030f, 0.036f, 0.046f);
    const float FogStart = 24f, FogEnd = 72f;
    const float AbyssY = -30f;
    static readonly Color B_Dark = new Color(0.022f, 0.026f, 0.034f);
    static readonly Color B_Sky = new Color(0.055f, 0.063f, 0.078f);
    static readonly Color B_Fog = new Color(0.040f, 0.046f, 0.058f);

    [MenuItem("Tools/GUNBOND/边界-E方案落地(浮空平台+深渊)", false, 62)]
    public static void LandE()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }
        var sb = new StringBuilder(); sb.AppendLine("== P2.5-59 边界落地：E 浮空平台 + 深渊 ==");

        int del = KillDirtRing(); sb.AppendLine("① 删除 VoidDirtRing 过渡地砖 = " + del + " 件");

        var fb = GameObject.Find("FloorBase");
        var fbR = fb != null ? fb.GetComponent<Renderer>() : null;
        if (fbR != null) { fbR.enabled = false; EditorUtility.SetDirty(fbR); sb.AppendLine("② FloorBase 可见 = 关（MeshCollider 保留 = " + (fb.GetComponent<Collider>() != null) + "）"); }
        else sb.AppendLine("② !! 找不到 FloorBase");

        var abyssMat = EnsureMat("M_Abyss.mat", AbyssCol);
        var ab = GameObject.Find("AbyssFloor");
        if (ab == null)
        {
            ab = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ab.name = "AbyssFloor";
        }
        var col = ab.GetComponent<Collider>(); if (col != null) Object.DestroyImmediate(col);
        ab.transform.position = new Vector3(0f, AbyssY, 0f);
        ab.transform.localScale = new Vector3(60f, 1f, 60f);           // 600m x 600m（远超雾尽头）
        ab.transform.rotation = Quaternion.identity;
        ab.layer = 0;
        foreach (var r in ab.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = abyssMat;
        sb.AppendLine("③ 深渊板 AbyssFloor = y " + AbyssY.ToString("F0") + "m, 600x600m, 色 " + AbyssCol + ", 有碰撞体 = " + (ab.GetComponent<Collider>() != null));

        var sky = EnsureSky(); sb.AppendLine("④ 天空盒 = " + AssetDatabase.GetAssetPath(sky) + "  _GroundColor=" + SkyGround + " _Exposure=1.00");

        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = FogCol; RenderSettings.fogStartDistance = FogStart; RenderSettings.fogEndDistance = FogEnd;
        sb.AppendLine("⑤ 雾 = Linear " + FogStart.ToString("F0") + "→" + FogEnd.ToString("F0") + "  色 " + FogCol);

        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        sb.AppendLine("场景保存 = " + ok);

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "land_E.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[LandE]\n" + sb.ToString());
    }

    // ================= 备选：B（暗地台）=================
    [MenuItem("Tools/GUNBOND/边界-B方案落地(暗地台)", false, 63)]
    public static void LandB()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }
        var sb = new StringBuilder(); sb.AppendLine("== 边界落地：B 暗地台 ==");
        sb.AppendLine("① 删除过渡地砖 = " + KillDirtRing() + " 件");
        var fb = GameObject.Find("FloorBase");
        var fbR = fb != null ? fb.GetComponent<Renderer>() : null;
        if (fbR != null) { fbR.enabled = true; fbR.sharedMaterial = EnsureMat("M_Void.mat", B_Dark); EditorUtility.SetDirty(fbR); sb.AppendLine("② FloorBase 可见 = 开，M_Void 色 = " + B_Dark); }
        var ab = GameObject.Find("AbyssFloor"); if (ab != null) { Object.DestroyImmediate(ab); sb.AppendLine("③ 删除 AbyssFloor"); }
        var sky = EnsureSky(B_Sky, 1.00f); sb.AppendLine("④ 天空盒 ground = " + B_Sky);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = B_Fog; RenderSettings.fogStartDistance = 24f; RenderSettings.fogEndDistance = 72f;
        sb.AppendLine("⑤ 雾 24→72 色 " + B_Fog);
        EditorSceneManager.MarkSceneDirty(scene);
        sb.AppendLine("场景保存 = " + EditorSceneManager.SaveScene(scene));
        File.WriteAllText(Path.Combine(OutDir, "land_B.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[LandB]\n" + sb.ToString());
    }

    // ================= 备选：C（纯虚空）=================
    [MenuItem("Tools/GUNBOND/边界-C方案落地(纯虚空)", false, 64)]
    public static void LandC()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }
        var sb = new StringBuilder(); sb.AppendLine("== 边界落地：C 纯虚空 ==");
        sb.AppendLine("① 删除过渡地砖 = " + KillDirtRing() + " 件");
        var fb = GameObject.Find("FloorBase");
        var fbR = fb != null ? fb.GetComponent<Renderer>() : null;
        if (fbR != null) { fbR.enabled = false; EditorUtility.SetDirty(fbR); sb.AppendLine("② FloorBase 可见 = 关（碰撞保留）"); }
        var ab = GameObject.Find("AbyssFloor"); if (ab != null) { Object.DestroyImmediate(ab); sb.AppendLine("③ 删除 AbyssFloor"); }
        var sky = EnsureSky(new Color(0.012f, 0.015f, 0.020f), 0.85f); sb.AppendLine("④ 天空盒 ground = (0.012,0.015,0.020) expo 0.85");
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.020f, 0.024f, 0.031f); RenderSettings.fogStartDistance = 22f; RenderSettings.fogEndDistance = 70f;
        sb.AppendLine("⑤ 雾 22→70");
        EditorSceneManager.MarkSceneDirty(scene);
        sb.AppendLine("场景保存 = " + EditorSceneManager.SaveScene(scene));
        File.WriteAllText(Path.Combine(OutDir, "land_C.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[LandC]\n" + sb.ToString());
    }

    // ---------------- 工具 ----------------
    static int KillDirtRing()
    {
        var g = GameObject.Find("VoidDirtRing");
        if (g == null) return 0;
        int n = g.transform.childCount;
        Object.DestroyImmediate(g);
        return n;
    }

    static Material EnsureMat(string file, Color c)
    {
        string path = MatDir + "/" + file;
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            var sh = Shader.Find("Standard"); if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
            m = new Material(sh); AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.02f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
        return m;
    }

    static Material EnsureSky() { return EnsureSky(SkyGround, 1.00f); }

    static Material EnsureSky(Color ground, float expo)
    {
        string path = MatDir + "/M_Skybox.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var sh = Shader.Find("Skybox/Procedural");
        if (m == null)
        {
            m = new Material(sh); AssetDatabase.CreateAsset(m, path);
        }
        else if (sh != null && m.shader != sh) m.shader = sh;
        if (m.HasProperty("_GroundColor")) m.SetColor("_GroundColor", ground);
        if (m.HasProperty("_SkyTint")) m.SetColor("_SkyTint", SkyTint);
        if (m.HasProperty("_Exposure")) m.SetFloat("_Exposure", expo);
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
        RenderSettings.skybox = m;
        return m;
    }
}
