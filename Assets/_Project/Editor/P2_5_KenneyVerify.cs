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
    static PostFxCamera tempPostFx;
    static bool hasSavedPostFx;
    static float s_threshold, s_bloom, s_exposure, s_sat, s_vig, s_shStart, s_shWidth, s_shDesat, s_shDark;

    // 渲染期间要临时关掉的东西（完事原样恢复）
    static readonly System.Collections.Generic.List<Light> mutedLights = new System.Collections.Generic.List<Light>();
    static UnityEngine.Rendering.AmbientMode savedAmbMode;
    static Color savedAmbLight;
    static float savedAmbIntensity;

    // ============================================================ 自动执行

    // ★ 2026-11-15 停用自动执行 —— 2026-09-30 的一次性「Kenney 验证」工具。会建临时场、切 RenderSettings、出 11 张图。
    //   实测 2026-11-15 17:24 复发并跑完整套（约 2 分钟）。虽会还原 RenderSettings、不存主场景，但属于无谓复发。

    //   需要时仍可用 Tools/GUNBOND 菜单手动跑（方法体保留）。

    // [InitializeOnLoadMethod]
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
        // ---- 阶段 1：Kenney 综合场（素材/材质/尺寸）----
        var root = BuildTempScene();
        if (root == null) { Debug.LogError("[P2.5] 临时场建不起来，中止"); return; }
        try
        {
            Report();
            // ① 素材体检图（无后处理，纯粹看素材）
            if (tempPostFx != null) tempPostFx.effectOn = false;
            Shot(1600, 900, "kenney_native_1600x900.png", 0, 0);
            // ② 接近最终观感：开游戏真正的后处理
            if (tempPostFx != null) tempPostFx.effectOn = true;
            Shot(1600, 900, "look_withPostFx_1600x900.png", 0, 0);
            // ③ 后处理 + 像素化
            Shot(480, 270, "look_withPostFx_pixel_480x270.png", 1600, 900);
            if (tempPostFx != null) tempPostFx.effectOn = false;
        }
        finally
        {
            Object.DestroyImmediate(root);
            RestoreScene();
            Debug.Log("[P2.5] 阶段 1 完成（Kenney 综合场）");
        }

        // ---- 阶段 2：六元素 VFX 可读性 ----
        var root2 = BuildElementScene();
        try
        {
            Shot(1600, 900, "elements_native_1600x900.png", 0, 0);
            Shot(480, 270, "elements_pixel_480x270.png", 1600, 900);
        }
        finally
        {
            Object.DestroyImmediate(root2);
            RestoreScene();
            Debug.Log("[P2.5] 阶段 2 完成（六元素 VFX）");
        }

        // ---- 阶段 3：敌人 Plan-A 三态演示 ----
        var root3 = BuildPlanAScene();
        try
        {
            Shot(1600, 900, "enemy_planA_native_1600x900.png", 0, 0);
            Shot(480, 270, "enemy_planA_pixel_480x270.png", 1600, 900);
        }
        finally
        {
            Object.DestroyImmediate(root3);
            RestoreScene();
            Debug.Log("[P2.5] 阶段 3 完成（敌人 Plan-A）");
        }

        Debug.Log("[P2.5] ✅ 全部完成，图在：" + OutDir);

        // 阶段 0（最后跑）：拍当前场景的真实游戏画面（若场景里有 Main Camera）
        ShotRealGame();

        // 最后：后处理死因诊断
        DiagnosePostFx();
    }

    // ============================================================ 后处理死因诊断
    // 两组图哈希完全相同 => PostFxCamera 没在工作。到底是：
    //   (a) Shader.Find 找不到 / isSupported=false  → shader 问题
    //   (b) OnRenderImage 根本没被调用               → 管线问题
    // 做法：把后处理 shader **单独拿出来**手动 blit 一次，对比输入/输出。
    [MenuItem("Tools/GUNBOND/P2.5-Kenney/⑦ 诊断后处理（为何开关无效）", false, 7)]
    public static void DiagnosePostFx()
    {
        System.IO.Directory.CreateDirectory(OutDir);
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=============== 后处理诊断 ===============");

        var sh = Shader.Find("GUNBOND/PostFx");
        sb.AppendLine("Shader.Find(\"GUNBOND/PostFx\") = " + (sh == null ? "❌ null" : "✅ " + sh.name));
        if (sh != null) sb.AppendLine("  isSupported = " + sh.isSupported);

        var postScripts = Object.FindObjectsOfType<PostFxCamera>(true);
        sb.AppendLine("场景里 PostFxCamera 数量 = " + postScripts.Length);
        foreach (var p in postScripts)
            sb.AppendLine("  · " + p.gameObject.name + "  enabled=" + p.enabled + "  effectOn=" + p.effectOn +
                          "  曝光=" + p.exposure + "  isActiveAndEnabled=" + p.isActiveAndEnabled);

        // ---- 手动 blit 测试：shader 本身有没有效果 ----
        var cam = Camera.main;
        if (cam != null && sh != null && sh.isSupported)
        {
            int w = 800, h = 450;
            var rtSrc = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var rtDst = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var prevT = cam.targetTexture;
            cam.targetTexture = rtSrc;
            cam.Render();

            var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            if (postScripts.Length > 0)
            {
                var p = postScripts[0];
                mat.SetFloat("_Threshold", p.threshold); mat.SetFloat("_BloomStrength", p.bloomStrength);
                mat.SetFloat("_Exposure", p.exposure); mat.SetFloat("_Saturation", p.saturation);
                mat.SetFloat("_Vignette", p.vignette); mat.SetFloat("_ShadowStart", p.shadowStart);
                mat.SetFloat("_ShadowWidth", p.shadowWidth); mat.SetFloat("_ShadowDesat", p.shadowDesat);
                mat.SetFloat("_ShadowDarken", p.shadowDarken);
            }
            // 先做亮部提取→模糊→合成（复刻 OnRenderImage）
            int bw = Mathf.Max(2, w / 2), bh = Mathf.Max(2, h / 2);
            var a = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.DefaultHDR);
            var b = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.DefaultHDR);
            Graphics.Blit(rtSrc, a, mat, 0);
            mat.SetVector("_BlurDir", new Vector4(1f, 0f, 0f, 0f)); Graphics.Blit(a, b, mat, 1);
            mat.SetVector("_BlurDir", new Vector4(0f, 1f, 0f, 0f)); Graphics.Blit(b, a, mat, 2);
            mat.SetTexture("_BloomTex", a);
            Graphics.Blit(rtSrc, rtDst, mat, 3);   // 合成

            DumpRT(rtSrc, "diag_postSRC_800x450.png");
            DumpRT(rtDst, "diag_postDST_800x450.png");
            sb.AppendLine("手动 blit 已出图：diag_postSRC（原）+ diag_postDST（过后处理）");

            cam.targetTexture = prevT;
            RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b);
            RenderTexture.ReleaseTemporary(rtSrc); RenderTexture.ReleaseTemporary(rtDst);
            Object.DestroyImmediate(mat);
        }
        else
        {
            sb.AppendLine("跳过 blit 测试（无相机 / shader 缺失 / 不支持）");
        }

        sb.AppendLine("\n【判读】");
        sb.AppendLine("  若 diag_postSRC 与 diag_postDST 不同 → shader 本身有效 → 问题在 OnRenderImage 没被调用");
        sb.AppendLine("  若两张相同 → shader 无效（编译失败/isSupported=false）");
        sb.AppendLine("  （也可自己比哈希，两个文件就在同目录）");

        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "postfx_diag.txt"), sb.ToString(), new UTF8Encoding(false));
    }

    static void DumpRT(RenderTexture rt, string file)
    {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = prev;
        Object.DestroyImmediate(tex);
        Debug.Log("[P2.5] 诊断图：" + Path.Combine(OutDir, file));
    }

    // ============================================================ 准备灯光/环境（共用）

    static void PrepareLighting()
    {
        mutedLights.Clear();
        foreach (var l in Object.FindObjectsOfType<Light>(true))
            if (l.enabled) { mutedLights.Add(l); l.enabled = false; }
        savedAmbMode = RenderSettings.ambientMode;
        savedAmbLight = RenderSettings.ambientLight;
        savedAmbIntensity = RenderSettings.ambientIntensity;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.22f, 0.24f, 0.30f);
        RenderSettings.ambientIntensity = 1f;
    }

    static void MakeCamAndLight(GameObject root, out Camera cam)
    {
        // 先把场景里现成的 PostFxCamera（游戏真正的后处理）参数抄下来
        if (!hasSavedPostFx)
        {
            var src = Object.FindObjectOfType<PostFxCamera>(true);
            if (src != null)
            {
                s_threshold = src.threshold; s_bloom = src.bloomStrength; s_exposure = src.exposure;
                s_sat = src.saturation; s_vig = src.vignette;
                s_shStart = src.shadowStart; s_shWidth = src.shadowWidth;
                s_shDesat = src.shadowDesat; s_shDark = src.shadowDarken;
                hasSavedPostFx = true;
                Debug.Log("[P2.5] 已抄下游戏后处理参数（Bloom " + s_bloom + " / 曝光 " + s_exposure + " / 暗角 " + s_vig + "）");
            }
            else Debug.LogWarning("[P2.5] 当前场景里没找到 PostFxCamera —— 对比图不会有后处理");
        }

        var lightGo = new GameObject("TempLight");
        lightGo.transform.SetParent(root.transform, false);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.05f;
        light.color = new Color(1f, 0.97f, 0.92f);
        light.shadows = LightShadows.Soft;          // 开阴影
        light.shadowStrength = 0.62f;
        light.cullingMask = 1 << TempLayer;
        lightGo.transform.rotation = Quaternion.Euler(52f, -28f, 0f);

        var camGo = new GameObject("TempCam");
        camGo.transform.SetParent(root.transform, false);
        cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = CamOrthoSize;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 1000f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.13f, 0.16f, 0.22f);
        cam.cullingMask = 1 << TempLayer;
        cam.allowHDR = true;                         // 开 HDR（后处理需要）
        camGo.transform.position = CamPos;
        camGo.transform.rotation = Quaternion.Euler(CamRot);

        // 把游戏的后处理挂到临时相机上
        tempPostFx = camGo.AddComponent<PostFxCamera>();
        if (hasSavedPostFx)
        {
            tempPostFx.threshold = s_threshold; tempPostFx.bloomStrength = s_bloom;
            tempPostFx.exposure = s_exposure; tempPostFx.saturation = s_sat; tempPostFx.vignette = s_vig;
            tempPostFx.shadowStart = s_shStart; tempPostFx.shadowWidth = s_shWidth;
            tempPostFx.shadowDesat = s_shDesat; tempPostFx.shadowDarken = s_shDark;
        }
        tempPostFx.hotkeyEnabled = false;
        tempPostFx.effectOn = false;                 // 默认关，由 RunAll 控制

        tempCam = cam;
    }

    static Material MakeEmissive(Color baseCol, Color emis, float emisStr)
    {
        var sh = Shader.Find("Standard");
        var m = new Material(sh);
        m.SetColor("_Color", baseCol);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emis * emisStr);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        return m;
    }

    static GameObject SpawnPrim(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, GameObject root)
    {
        var go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(root.transform, true);
        go.transform.position = pos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (r != null && mat != null) r.sharedMaterial = mat;
        SetLayerRecursive(go, TempLayer);
        return go;
    }

    // ============================================================ 阶段 2：六元素 VFX

    // 游戏真实的 6 元素（与代码/数据表一致）
    static readonly string[] ElemNames = { "灼烧 BURN", "穿透 PIERCE", "爆裂 BLAST", "破片 FRAG", "冰冻 FROST", "吸血 SIPHON" };
    static readonly Color[] ElemColors = {
        new Color(1.00f, 0.45f, 0.05f),  // 灼烧 = 橙
        new Color(1.00f, 0.90f, 0.10f),  // 穿透 = 黄
        new Color(1.00f, 0.15f, 0.10f),  // 爆裂 = 红
        new Color(0.70f, 0.25f, 0.95f),  // 破片 = 紫
        new Color(0.20f, 0.85f, 1.00f),  // 冰冻 = 青
        new Color(0.25f, 0.95f, 0.35f),  // 吸血 = 绿
    };

    static GameObject BuildElementScene()
    {
        PrepareLighting();
        var root = new GameObject("__P2_5_ELEM__");
        SetLayerRecursive(root, TempLayer);
        MakeCamAndLight(root, out Camera cam);

        // 地面：一排草地网格
        for (int x = -6; x <= 6; x++)
            for (int z = -4; z <= 4; z++)
                Spawn("mini-forest/patch-grass", ArenaCenter + new Vector3(x, 0f, z), root);

        // 6 个元素：每个 = 一个发光球 + 地面光晕 + 几粒飞散粒子（用小球代替）
        for (int i = 0; i < 6; i++)
        {
            float px = ArenaCenter.x + (i - 2.5f) * 1.9f;
            float pz = ArenaCenter.z + 0.2f;
            var col = ElemColors[i];

            // 主球（发光）
            var mat = MakeEmissive(col, col, 2.2f);
            var ball = SpawnPrim(PrimitiveType.Sphere, new Vector3(px, 0.75f, pz), Vector3.one * 0.95f, mat, root);
            ball.name = "elem_" + i;

            // 地面投影光晕
            var mat2 = MakeEmissive(col * 0.35f, col, 1.1f);
            SpawnPrim(PrimitiveType.Cylinder, new Vector3(px, 0.19f, pz), new Vector3(1.5f, 0.02f, 1.5f), mat2, root).name = "glow_" + i;

            // 四散粒子（小球）
            for (int k = 0; k < 4; k++)
            {
                float a = k * 90f * Mathf.Deg2Rad + i * 0.6f;
                float rr = 0.9f + 0.15f * k;
                var pm = MakeEmissive(col, col, 2.6f);
                SpawnPrim(PrimitiveType.Sphere,
                    new Vector3(px + Mathf.Cos(a) * rr, 0.45f + 0.25f * ((k % 2) + 1), pz + Mathf.Sin(a) * rr),
                    Vector3.one * 0.22f, pm, root);
            }
        }

        Debug.Log("[P2.5] 六元素场搭好：灼烧/穿透/爆裂/破片/冰冻/吸血");
        return root;
    }

    // ============================================================ 阶段 3：敌人 Plan-A 三态

    static GameObject BuildPlanAScene()
    {
        PrepareLighting();
        var root = new GameObject("__P2_5_PLANA__");
        SetLayerRecursive(root, TempLayer);
        MakeCamAndLight(root, out Camera cam);

        string[] packs = { "cube-pets/animal-polar", "cube-pets/animal-bunny", "cube-pets/animal-elephant" };

        // 3 行（状态） × 3 列（敌人）
        // 行 0 = 正常　行 1 = 受击闪白　行 2 = 死亡碎块
        for (int col = 0; col < 3; col++)
        {
            for (int row = 0; row < 3; row++)
            {
                var pos = ArenaCenter + new Vector3((col - 1) * 2.6f, 0f, (row - 1) * 2.6f);
                var go = Spawn(packs[col], pos, root);
                if (go == null) continue;
                go.name = string.Format("p{0}_r{1}", col, row);

                if (row == 1)
                {
                    // 受击态：全身推白 + 高自发光（模拟闪白）
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var m = r.material;
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_Color", Color.white);
                        m.SetColor("_EmissionColor", new Color(1.4f, 1.4f, 1.4f));
                    }
                }
                else if (row == 2)
                {
                    // 死亡态：把所有子块按随机方向抛散 + 旋转（模拟「积木散落」）
                    var children = new System.Collections.Generic.List<Transform>();
                    foreach (Transform t in go.transform) children.Add(t);
                    var rng = new System.Random(1234 + col);
                    foreach (var t in children)
                    {
                        float ang = (float)(rng.NextDouble() * Mathf.PI * 2f);
                        float dist = 0.25f + (float)rng.NextDouble() * 0.75f;
                        float up = 0.10f + (float)rng.NextDouble() * 0.75f;
                        t.localPosition += new Vector3(Mathf.Cos(ang) * dist, up, Mathf.Sin(ang) * dist);
                        t.localRotation *= Quaternion.Euler(
                            (float)(rng.NextDouble() * 180 - 90),
                            (float)(rng.NextDouble() * 360),
                            (float)(rng.NextDouble() * 180 - 90));
                    }
                    // 碎块稍微变暗（失去生命力）
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    {
                        var m = r.material;
                        m.SetColor("_Color", new Color(0.55f, 0.55f, 0.60f, 1f));
                    }
                }
            }
        }

        Debug.Log("[P2.5] Plan-A 演示场搭好：3 敌人 × 3 态（正常 / 受击闪白 / 死亡碎块）");
        return root;
    }

    // ============================================================ 出图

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

    // 新增：指定相机的出图（用于「真实游戏画面」对比，不破坏 tempCam）
    public static void ShotCam(Camera cam, int rw, int rh, string file, int upW, int upH)
    {
        var prev = tempCam;
        tempCam = cam;
        try { Shot(rw, rh, file, upW, upH); }
        finally { tempCam = prev; }
    }

    // 新增：直接拍**当前场景的真实游戏画面**（用场景自己的主相机）
    //   ① 开后处理（= 现在玩家看到的样子）② 关后处理（看后处理到底贡献/破坏了什么）
    [MenuItem("Tools/GUNBOND/P2.5-Kenney/⑥ 拍「真实游戏画面」对比（当前场景主相机 开/关后处理）", false, 6)]
    public static void ShotRealGame()
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("[P2.5] 当前场景里没有 Main Camera（请先打开 Gunbond_Main 场景）"); return; }
        var fx = cam.GetComponent<PostFxCamera>();
        bool prevOn = fx != null && fx.effectOn;

        if (fx != null) fx.effectOn = true;
        ShotCam(cam, 1600, 900, "game_postON_1600x900.png", 0, 0);

        if (fx != null) fx.effectOn = false;
        ShotCam(cam, 1600, 900, "game_postOFF_1600x900.png", 0, 0);

        if (fx != null) fx.effectOn = prevOn;
        Debug.Log("[P2.5] 真实游戏画面对比已出（postON / postOFF）。后处理参数：曝光 " +
            (fx != null ? fx.exposure.ToString("F2") : "无") + " / Bloom " + (fx != null ? fx.bloomStrength.ToString("F2") : "无"));
    }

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
            string up = Path.Combine(OutDir, Path.GetFileNameWithoutExtension(file) + "_UPSCALED_" + upW + "x" + upH + ".png");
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
