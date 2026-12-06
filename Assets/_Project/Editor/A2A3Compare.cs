// 【2026-11-14 · A2/A3 选型对比】只在编辑器里跑，不进包。
//   目的：把「玩家角色换哪个」「环境件用哪套」拍成同机位对比图，让鼎文看图拍板。
//   用法（不带 -nographics，必须有显卡）：
//     Unity.exe -batchmode -quit -projectPath <repo> -executeMethod A2A3Compare.Run -logFile <log>
//   输出：E:\openclaw\workspace\study-agent\留学就业参考\Unity Demo扩容\GUNBOND_上架路线图\_记录\A2A3_对比\*.png
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class A2A3Compare
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art";
    const string OutDir = @"E:\openclaw\workspace\study-agent\留学就业参考\Unity Demo扩容\GUNBOND_上架路线图\_记录\A2A3_对比";

    static readonly List<Object> temp = new List<Object>();

    [MenuItem("Tools/GUNBOND/A2A3 对比出图", false, 90)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var log = new System.Text.StringBuilder();
        log.AppendLine("== A2A3 对比 ==");

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        log.AppendLine("场景已开：" + ScenePath);

        // ---- 光照：借场景里的主光，另外补一盏定向光保证可见 ----
        var keyGo = new GameObject("[CMP] KeyLight");
        var key = keyGo.AddComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1.15f;
        key.color = new Color(1f, 0.97f, 0.92f);
        keyGo.transform.rotation = Quaternion.Euler(52f, -34f, 0f);
        temp.Add(keyGo);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.38f, 0.42f, 0.48f);

        var fillGo = new GameObject("[CMP] FillLight");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = 0.55f;
        fill.color = new Color(0.72f, 0.80f, 1f);
        fillGo.transform.rotation = Quaternion.Euler(28f, 150f, 0f);
        temp.Add(fillGo);

        // ---- A3：玩家角色候选 ----
        string[] actors = { "KayKit/Adventurers/Engineer", "KayKit/Adventurers/Knight", "KayKit/Adventurers/Ranger" };
        string[] actorTags = { "A3_1_Engineer", "A3_2_Knight", "A3_3_Ranger" };

        var stage = new Vector3(0f, 3f, 0f);   // 抬高一点，避开地面上的敌人/杂物

        for (int i = 0; i < actors.Length; i++)
        {
            string path = Art + "/" + actors[i] + ".fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) { log.AppendLine("缺失模型：" + path); continue; }
            var go = (GameObject)Object.Instantiate(model, stage + new Vector3(i * 3f, 0f, 0f), Quaternion.Euler(0f, 155f, 0f));
            temp.Add(go);
            NormalizeHeight(go, 1.75f, log, actorTags[i]);
            Shot(go, "A3_" + (i + 1) + "_" + actorTags[i].Split('_')[2], log);
        }

        DumpPlayer(log);

        // 当前玩家（对照）
        var player = GameObject.Find("Player");
        if (player == null)
        {
            var pm = Object.FindObjectOfType<PlayerMovement>();
            if (pm != null) player = pm.gameObject;
        }
        if (player != null)
        {
            ShotObjectOnly(player, "A3_0_CurrentPlayer", log);
        }
        else log.AppendLine("找不到 Player，跳过对照组");

        // ---- A2：环境候选（在真场景地面上摆一排候选道具，同机位）----
        var showcase = new Vector3(60f, 0f, 0f);
        BuildPropShowcase(showcase, log);
        ShotArea(showcase, 0f, "A2_1_KayKitProps", log);

        // 对照：现场景真实一角（把相机放到场地中央上方）
        ShotLiveScene(log);

        foreach (var o in temp) if (o != null) Object.DestroyImmediate(o);

        File.WriteAllText(Path.Combine(OutDir, "对比报告.txt"), log.ToString());
        Debug.Log(log.ToString());
        Debug.Log("[A2A3] 完成 → " + OutDir);
    }


    /// <summary>打印玩家实际用的是哪个模型（判定 R12 是否已经换掉教程角色）。</summary>
    static void DumpPlayer(System.Text.StringBuilder log)
    {
        var pm = Object.FindObjectOfType<PlayerMovement>();
        if (pm == null) { log.AppendLine("[玩家] 找不到 PlayerMovement"); return; }
        var root = pm.gameObject;
        log.AppendLine("[玩家] 根物体 = " + root.name);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            string mesh = "";
            var smr = r as SkinnedMeshRenderer;
            if (smr != null) mesh = smr.sharedMesh != null ? smr.sharedMesh.name : "null";
            else
            {
                var mf = r.GetComponent<MeshFilter>();
                mesh = (mf != null && mf.sharedMesh != null) ? mf.sharedMesh.name : "?";
            }
            var mats = r.sharedMaterials;
            string matNames = "";
            for (int i = 0; i < mats.Length; i++) matNames += (mats[i] != null ? mats[i].name : "null") + ",";
            log.AppendLine("  [" + r.GetType().Name + "] " + r.name + " enabled=" + r.enabled
                           + " active=" + r.gameObject.activeInHierarchy + " mesh=" + mesh + " mat=" + matNames);
        }
        // 场景里还有没有别的地方在用 Player.fbx
        int others = 0;
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t == null || t.IsChildOf(root.transform)) continue;
            if (t.name.ToLowerInvariant().Contains("player")) others++;
        }
        log.AppendLine("[玩家] 场景内其它名字含 player 的物体 = " + others);
    }

    // ---------------- 工具 ----------------

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void NormalizeHeight(GameObject go, float target, System.Text.StringBuilder log, string tag)
    {
        var b = WorldBounds(go);
        if (b.size.y <= 0.001f) return;
        float k = target / b.size.y;
        go.transform.localScale *= k;
        log.AppendLine(tag + " 原始高度 " + b.size.y.ToString("F2") + " → 缩放 ×" + k.ToString("F3"));
    }

    /// <summary>把一个物体单独放在黑色背景上，同机位拍一张（游戏俯视角度）。</summary>
    static void Shot(GameObject target, string name, System.Text.StringBuilder log)
    {
        var b = WorldBounds(target);
        var center = b.center;

        var camGo = new GameObject("[CMP] Cam " + name);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.09f, 0.10f, 0.12f, 1f);
        cam.fieldOfView = 32f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 400f;

        float dist = Mathf.Max(2.2f, b.size.y * 2.4f);
        // 俯视 38°，正对模型（与游戏相机同一"感觉"）
        // 正面 3/4 视角（与游戏享受角度相近，但能看清脸）
        cam.transform.position = center + new Vector3(0.85f * dist * 0.42f, b.size.y * 0.55f, -dist * 0.92f);
        cam.transform.LookAt(center + Vector3.up * (b.size.y * 0.02f));

        Render(cam, name);
        temp.Add(camGo);
        log.AppendLine("拍 " + name + "  包围盒 " + b.size.ToString("F2") + "  距离 " + dist.ToString("F2"));
    }

    /// <summary>玩家本体：只拍它（先把其它渲染物关掉，避免地面/敌人入镜）。</summary>
    static void ShotObjectOnly(GameObject target, string name, System.Text.StringBuilder log)
    {
        var all = Object.FindObjectsOfType<Renderer>();
        var hidden = new List<Renderer>();
        foreach (var r in all)
        {
            if (r.transform.IsChildOf(target.transform)) continue;
            if (r.enabled) { r.enabled = false; hidden.Add(r); }
        }
        Shot(target, name, log);
        foreach (var r in hidden) if (r != null) r.enabled = true;
    }

    static void Render(Camera cam, string name)
    {
        const int W = 1600, H = 900;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt;

        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = null;

        File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
    }

    /// <summary>整片区域（含地面/道具）的俯视图，用来比环境风格。</summary>
    static void ShotRegion(Vector3 center, float yaw, string name, System.Text.StringBuilder log)
    {
        var camGo = new GameObject("[CMP] Cam " + name);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.09f, 0.10f, 0.12f, 1f);
        cam.fieldOfView = 42f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 400f;

        var dir = Quaternion.Euler(48f, yaw + 180f, 0f) * Vector3.forward;
        cam.transform.position = center - dir * 17f;
        cam.transform.LookAt(center);
        Render(cam, name);
        temp.Add(camGo);
        log.AppendLine("拍区域 " + name);
    }

    static void ShotLiveScene(System.Text.StringBuilder log)
    {
        var pm = Object.FindObjectOfType<PlayerMovement>();
        Vector3 c = pm != null ? pm.transform.position : Vector3.zero;
        ShotRegion(c, 0f, "A2_0_CurrentScene", log);

        // 更宽的一层：把整个场地的道具（现在那批“玩具屋”件）看全
        ShotWide(c, "A2_0b_CurrentScene_Wide", log);
    }

    static void ShotWide(Vector3 center, string name, System.Text.StringBuilder log)
    {
        var camGo = new GameObject("[CMP] CamWide " + name);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.13f, 1f);
        cam.fieldOfView = 55f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 600f;
        cam.transform.position = center + new Vector3(0f, 26f, -30f);
        cam.transform.LookAt(center + Vector3.up * 1f);
        Render(cam, name);
        temp.Add(camGo);
        log.AppendLine("拍广角 " + name);
    }

    // ---------------- 环境样板 ----------------

    static GameObject LoadObj(string rel)
    {
        var p = Art + "/" + rel;
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
        if (go == null) Debug.LogWarning("[A2A3] 缺：" + p);
        return go;
    }

    static void Place(GameObject src, Vector3 pos, Quaternion rot, float scale)
    {
        if (src == null) return;
        var go = (GameObject)Object.Instantiate(src, pos, rot);
        go.transform.localScale = Vector3.one * scale;
        temp.Add(go);
    }

    static void BuildPropShowcase(Vector3 o, System.Text.StringBuilder log)
    {
        // 逐件按“合理高度”归一，并记录真实尺寸（避免出现巨剑那种比例失真）
        string[] names = { "barrel_large", "crates_stacked", "chest", "candle_triple", "keg", "banner_blue", "column", "bed_frame" };
        float[]  wantH = { 0.95f,          0.75f,             0.55f,   0.45f,          0.85f, 2.20f,           2.20f,   0.55f };
        int shown = 0;
        for (int i = 0; i < names.Length; i++)
        {
            var src = LoadObj("KayKit/Dungeon/" + names[i] + ".obj");
            if (src == null) { log.AppendLine("  缺：" + names[i]); continue; }
            var go = (GameObject)Object.Instantiate(src, o + new Vector3((i % 4) * 3.6f - 5f, 0f, (i / 4) * 3.6f), Quaternion.Euler(0f, 20f * i, 0f));
            temp.Add(go);
            var b0 = WorldBounds(go);
            if (b0.size.y > 0.001f) go.transform.localScale *= wantH[i] / b0.size.y;
            var b1 = WorldBounds(go);
            // 落到地面（pivot 可能不在底部）
            go.transform.position += Vector3.up * (0f - b1.min.y);
            log.AppendLine("  " + names[i] + " 原尺寸 " + b0.size.ToString("F2") + " → 目标高 " + wantH[i]);
            shown++;
        }
        log.AppendLine("KayKit 道具陈列：" + shown + "/" + names.Length + " 件成功");
    }

    /// <summary>拍一块区域（普通 42° 俯视）。</summary>
    static void ShotArea(Vector3 center, float yaw, string name, System.Text.StringBuilder log)
    {
        var camGo = new GameObject("[CMP] CamArea " + name);
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.13f, 1f);
        cam.fieldOfView = 46f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 400f;
        cam.transform.position = center + new Vector3(6f, 9.5f, 11f);
        cam.transform.LookAt(center + Vector3.up * 0.8f);
        Render(cam, name);
        temp.Add(camGo);
        log.AppendLine("拍区域 " + name);
    }
}
