// GUNBOND · P2.5 Kenney 素材验证工具（Editor Only · 临时工具，验证完可删）
//
// ★ v2 改动（2026-10-04 深夜，第一次没跑起来之后）：
//   1) 改为 **全自动**：编译完成后自动执行一次（不依赖点菜单），写完结果就停
//   2) **不再新建/保存场景** → 改为在当前场景里建一个临时根对象，出完图立刻销毁
//      （原版 NewScene 会弹「保存场景?」对话框，是它没跑起来的最可能原因）
//   3) 用**专用 Layer 30** 隔离：临时相机/灯光只照 Layer 30 → **完全不污染你当前场景的画面**
//   4) 相机改为**直接引用**（不用 Camera.main，避免多相机歧义）
//   5) 在 Play 模式下自动**等待**，退出 Play 后自动执行
//
// 菜单（手动重跑用）：Tools ▸ GUNBOND ▸ P2.5-Kenney

using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class P2_5_KenneyVerify
{
    const string KenneyRoot = "Assets/_Project/Art/Kenney";
    const string OutDir      = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const int    TempLayer   = 30;   // 专用隔离层（相机/灯光只照这一层）

    // 游戏真机相机（从 Gunbond_Main.unity 实测抄出）
    static readonly Vector3 CamPos = new Vector3(1f, 15f, -22f);
    static readonly Vector3 CamRot = new Vector3(30f, 0f, 0f);
    const float CamOrthoSize = 6.75f;
    // ★ 真机相机的**注视点**：从 (1,15,-22) 沿 30° 俯角打到 y=0 平面的落点
    //   = (1, 0, 3.98) —— 竞技场必须以它为中心，否则主体会跑出屏幕
    static readonly Vector3 ArenaCenter = new Vector3(1f, 0f, 4f);

    static Camera tempCam;

    // 渲染期间要临时关掉的东西（完事原样恢复）
    static readonly System.Collections.Generic.List<Light> mutedLights = new System.Collections.Generic.List<Light>();
    static UnityEngine.Rendering.AmbientMode savedAmbMode;
    static Color savedAmbLight;
    static float savedAmbIntensity;

    // ============================================================ 自动执行

    [InitializeOnLoadMethod]
    static void AutoRun()
    {
        if (!System.IO.Directory.Exists(OutDir)) System.IO.Directory.CreateDirectory(OutDir);
        string done = Path.Combine(OutDir, "_auto_done.txt");
        if (File.Exists(done)) return;                 // 已经成功跑过，不再打扰

        double t0 = EditorApplication.timeSinceStartup;
        int waited = 0;

        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            // 等 Play 模式结束（建物体/渲染必须在非 Play 下做）
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                waited++;
                if (waited == 1)
                    Debug.Log("[P2.5] 检测到 Play 模式 —— 退出 Play（按 ▶ 停止）后我会自动开始。");
                if (EditorApplication.timeSinceStartup - t0 > 1800) EditorApplication.update -= tick;
                return;
            }
            if (waited > 0)
                Debug.Log("[P2.5] Play 模式已退出 —— 开始自动验证…");
            EditorApplication.update -= tick;
            try
            {
                RunAll();
                File.WriteAllText(done, System.DateTime.Now.ToString("s"), new UTF8Encoding(false));
                Debug.Log("[P2.5] ✅ 自动验证完成，结果在：" + OutDir);
            }
            catch (System.Exception e)
            {
                Debug.LogError("[P2.5] 自动验证失败：" + e);
            }
        };
        EditorApplication.update += tick;
    }

    [MenuItem("Tools/GUNBOND/P2.5-Kenney/★ 手动跑一遍（建临时场 → 报告 → 两张图）", false, 20)]
    public static void RunAll()
    {
        var root = BuildTempScene();
        if (root == null) { Debug.LogError("[P2.5] 临时场建不起来，中止"); return; }
        try
        {
            Report();
            Shot(1600, 900, "kenney_native_1600x900.png", 0, 0);
            Shot(480, 270, "kenney_pixel_480x270.png", 1600, 900);
        }
        finally
        {
            Object.DestroyImmediate(root);     // 用完立刻清掉，不留痕
            RestoreScene();                    // 原样恢复场景灯光/环境光
            Debug.Log("[P2.5] 临时对象已清除，场景光照已恢复");
        }
    }

    // ============================================================ 建临时场

    static GameObject BuildTempScene()
    {
        // ---- 先屏蔽场景原有灯光 + 接管环境光（否则与原灯双重打光 → 全白过曝）----
        mutedLights.Clear();
        foreach (var l in Object.FindObjectsOfType<Light>(true))
        {
            if (l.enabled) { mutedLights.Add(l); l.enabled = false; }
        }
        savedAmbMode = RenderSettings.ambientMode;
        savedAmbLight = RenderSettings.ambientLight;
        savedAmbIntensity = RenderSettings.ambientIntensity;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.30f);
        RenderSettings.ambientIntensity = 1f;

        var root = new GameObject("__P2_5_TEMP__");
        SetLayerRecursive(root, TempLayer);

        // 光（场景灯已被关，这一盏就是唯一光源）
        var lightGo = new GameObject("TempLight");
        lightGo.transform.SetParent(root.transform, false);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 0.92f;
        light.color = new Color(1f, 0.97f, 0.92f);
        light.cullingMask = 1 << TempLayer;
        lightGo.transform.rotation = Quaternion.Euler(52f, -28f, 0f);

        // 相机（照抄真机；只照 Layer 30）
        var camGo = new GameObject("TempCam");
        camGo.transform.SetParent(root.transform, false);
        tempCam = camGo.AddComponent<Camera>();
        tempCam.orthographic = true;
        tempCam.orthographicSize = CamOrthoSize;
        tempCam.nearClipPlane = 0.3f;
        tempCam.farClipPlane = 1000f;
        tempCam.clearFlags = CameraClearFlags.SolidColor;
        tempCam.backgroundColor = new Color(0.16f, 0.19f, 0.25f);
        tempCam.cullingMask = 1 << TempLayer;
        tempCam.allowHDR = false;          // 无 ACES 色调映射 → 关掉 HDR 防溢出
        camGo.transform.position = CamPos;
        camGo.transform.rotation = Quaternion.Euler(CamRot);

        // 地面：mini-forest patch-grass（实测 1.0 x 1.0 网格），以注视点为中心
        for (int x = -6; x <= 6; x++)
            for (int z = -4; z <= 4; z++)
                Spawn("mini-forest/patch-grass", ArenaCenter + new Vector3(x, 0f, z), root);

        // 敌人：cube-pets 三只（熊 / 兔 / 象）—— 摆成一只大（象）、一只中（熊）、一只小（兔）便于看体量差
        Spawn("cube-pets/animal-elephant", ArenaCenter + new Vector3(-2.5f, 0f,  1.5f), root);
        Spawn("cube-pets/animal-polar",    ArenaCenter + new Vector3( 0.5f, 0f,  1.8f), root);
        Spawn("cube-pets/animal-bunny",    ArenaCenter + new Vector3( 3.0f, 0f,  1.2f), root);

        // 玩家：mini-forest archer + blaster-kit 枪
        var hero = Spawn("mini-forest/character-archer", ArenaCenter + new Vector3(0.5f, 0f, -1.6f), root);
        if (hero != null)
        {
            hero.transform.localScale = Vector3.one * 1.6f;   // archer 原始仅 0.82 高
            var gun = Spawn("blaster-kit/blaster-a", Vector3.zero, root);
            if (gun != null)
            {
                gun.transform.SetParent(hero.transform, false);
                gun.transform.localPosition = new Vector3(0f, 0.45f, 0.3f);
                gun.transform.localScale = Vector3.one * 1.2f;
            }
        }

        // 道具
        Spawn("mini-forest/tree",            ArenaCenter + new Vector3(-5f, 0f, -3f), root);
        Spawn("mini-forest/rocks-low",       ArenaCenter + new Vector3( 5f, 0f, -3f), root);
        Spawn("mini-dungeon/barrel",         ArenaCenter + new Vector3( 4.5f, 0f, 2.5f), root);
        Spawn("mini-dungeon/wood-structure", ArenaCenter + new Vector3(-4.5f, 0f, 2.5f), root);

        Debug.Log("[P2.5] 临时场搭好：3 敌人(象/熊/兔) + 玩家(archer+枪) + 13x9 草地 + 道具，中心=" + ArenaCenter);
        return root;
    }

    static void RestoreScene()
    {
        foreach (var l in mutedLights) if (l != null) l.enabled = true;
        mutedLights.Clear();
        RenderSettings.ambientMode = savedAmbMode;
        RenderSettings.ambientLight = savedAmbLight;
        RenderSettings.ambientIntensity = savedAmbIntensity;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
    }

    static GameObject Spawn(string rel, Vector3 pos, GameObject root)
    {
        string p = KenneyRoot + "/" + rel + ".fbx";
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(p);
        if (asset == null) { Debug.LogWarning("[P2.5] 找不到模型：" + p); return null; }
        var inst = (GameObject)Object.Instantiate(asset);
        inst.name = Path.GetFileNameWithoutExtension(rel);
        inst.transform.SetParent(root.transform, true);
        inst.transform.position = pos;
        SetLayerRecursive(inst, TempLayer);
        // 保底：若 FBX 自动挂贴图没生效，手动挂上该包的 colormap.png
        // （用 renderer.material 生成实例，不动资产本体）
        string pack = rel.Substring(0, rel.IndexOf('/'));
        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(KenneyRoot + "/" + pack + "/colormap.png");
        if (atlas != null)
        {
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                var m = r.material;
                if (m != null && m.HasProperty("_MainTex") && m.GetTexture("_MainTex") == null)
                {
                    m.SetTexture("_MainTex", atlas);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
                }
            }
        }
        return inst;
    }

    // ============================================================ 报告

    [MenuItem("Tools/GUNBOND/P2.5-Kenney/① 只打印报告（洋红 / 动画名 / 尺寸）", false, 1)]
    public static void Report()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=============== P2.5 Kenney 验证报告 ===============");
        sb.AppendLine("时间：" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

        string[] dirs = { "cube-pets", "blaster-kit", "mini-forest", "mini-dungeon" };
        int magenta = 0, totalMat = 0;

        foreach (var d in dirs)
        {
            string abs = KenneyRoot + "/" + d;
            if (!AssetDatabase.IsValidFolder(abs)) { sb.AppendLine("\n### " + d + "  (目录不存在)"); continue; }
            sb.AppendLine("\n### " + d);

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { abs }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!p.EndsWith(".fbx")) continue;

                var clips = new List<string>();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                {
                    var c = o as AnimationClip;
                    if (c != null && !c.name.StartsWith("__preview__")) clips.Add(c.name);
                }

                var root = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                int badHere = 0;
                string dim = "-";
                if (root != null)
                {
                    var rends = root.GetComponentsInChildren<Renderer>(true);
                    foreach (var r in rends)
                    {
                        foreach (var m in r.sharedMaterials)
                        {
                            totalMat++;
                            string sn = (m == null || m.shader == null) ? "<NULL>" : m.shader.name;
                            if (m == null || m.shader == null || sn == "Hidden/InternalErrorShader")
                            { magenta++; badHere++; }
                        }
                    }
                    // 全模型合并包围盒（比只取第一个 Renderer 准）
                    if (rends.Length > 0)
                    {
                        var b = rends[0].bounds;
                        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                        dim = string.Format("H={0:F2} W={1:F2} D={2:F2}", b.size.y, b.size.x, b.size.z);
                    }
                }

                sb.AppendLine(string.Format("  {0,-24} clips={1,-2} {2,-26} {3}{4}",
                    Path.GetFileNameWithoutExtension(p), clips.Count, dim,
                    clips.Count > 0 ? "[" + string.Join(", ", clips.ToArray()) + "]" : "",
                    badHere > 0 ? "  <<< 洋红 x" + badHere : ""));
            }
        }

        sb.AppendLine("\n=============== 汇总 ===============");
        sb.AppendLine("材质总数 = " + totalMat + "   洋红/丢shader = " + magenta);
        sb.AppendLine(magenta == 0
            ? "结论：✅ Kenney 素材在 Built-in RP 下 **无洋红**，可直接使用"
            : "结论：🔴 存在洋红材质，需要转换/重设 shader");

        Debug.Log(sb.ToString());
        System.IO.Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "kenney_report.txt"), sb.ToString(), new UTF8Encoding(false));
    }

    // ============================================================ 出图

    static void Shot(int rw, int rh, string file, int upW, int upH)
    {
        if (tempCam == null) { Debug.LogError("[P2.5] 临时相机不存在（要先建场）"); return; }
        System.IO.Directory.CreateDirectory(OutDir);

        var rt = new RenderTexture(rw, rh, 24, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Point;
        var prev = tempCam.targetTexture;
        tempCam.targetTexture = rt;
        tempCam.Render();

        var prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rw, rh, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rw, rh), 0, 0);
        tex.Apply();

        string outPath = Path.Combine(OutDir, file);
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Debug.Log("[P2.5] 出图：" + outPath + "  (" + rw + "x" + rh + ")");

        if (upW > 0 && upH > 0)
        {
            var big = new Texture2D(upW, upH, TextureFormat.RGB24, false);
            var px = tex.GetPixels();
            var outPx = new Color[upW * upH];
            for (int y = 0; y < upH; y++)
            {
                int sy = Mathf.Clamp(y * rh / upH, 0, rh - 1);
                for (int x = 0; x < upW; x++)
                {
                    int sx = Mathf.Clamp(x * rw / upW, 0, rw - 1);
                    outPx[y * upW + x] = px[sy * rw + sx];
                }
            }
            big.SetPixels(outPx);
            big.Apply();
            string up = Path.Combine(OutDir, "kenney_pixel_UPSCALED_" + upW + "x" + upH + ".png");
            File.WriteAllBytes(up, big.EncodeToPNG());
            Debug.Log("[P2.5] 像素化放大图：" + up);
            Object.DestroyImmediate(big);
        }

        tempCam.targetTexture = prev;
        RenderTexture.active = prevActive;
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }
}
