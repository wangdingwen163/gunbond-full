// GUNBOND · P2.5 Kenney 素材验证工具（Editor Only · 临时工具，验证完可删）
//
// 目的：一次性回答四个问题
//   ① 洋红检测 —— Kenney 的 FBX 进 Built-in 工程后，材质有没有丢 shader
//   ② 动画名   —— cube-pets 每只动物到底有哪几个动画片段（决定能不能当敌人）
//   ③ 尺寸     —— 各模型的包围盒（决定导入缩放）
//   ④ 实机出图 —— 用**游戏本来的相机参数**出图，含「原生」与「像素化」两张对比
//
// 菜单：Tools ▸ GUNBOND ▸ P2.5-Kenney
// 注意：所有导出写到工程外（study-agent 工作区），不污染仓库

using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_KenneyVerify
{
    const string KenneyRoot = "Assets/_Project/Art/Kenney";
    const string ScenePath   = "Assets/_Project/Scenes/KenneyVerify.unity";
    const string OutDir      = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    // 游戏真机相机（从 Gunbond_Main.unity 抄出的实测值）
    static readonly Vector3 CamPos = new Vector3(1f, 15f, -22f);
    static readonly Vector3 CamRot = new Vector3(30f, 0f, 0f);
    const float CamOrthoSize = 6.75f;

    // ---------------------------------------------------------------- ① 建场

    [MenuItem("Tools/GUNBOND/P2.5-Kenney/① 建验证场（游戏相机 + Kenney 素材）", false, 1)]
    public static void BuildScene()
    {
        // 复刻相机：新建空场景（不复制主场景，避免拖进教程资产）
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 光照
        var lightGo = new GameObject("DirLight");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.15f;
        light.color = new Color(1f, 0.96f, 0.9f);
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // 主相机（照抄真机）
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = CamOrthoSize;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 1000f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.19f, 0.25f);
        camGo.transform.position = CamPos;
        camGo.transform.rotation = Quaternion.Euler(CamRot);

        // 地面：mini-forest 的 patch-grass（实测 1.0 x 0.17 x 1.0 → 1 单位网格）
        var grass = Load("mini-forest/patch-grass");
        if (grass != null)
        {
            for (int x = -6; x <= 6; x++)
                for (int z = -4; z <= 4; z++)
                {
                    var g = (GameObject)Object.Instantiate(grass);
                    g.name = "grass";
                    g.transform.position = new Vector3(x, 0f, z);
                }
        }

        // 敌人：cube-pets 三只（熊 / 兔 / 象）
        Spawn("cube-pets/animal-polar",    new Vector3(-2f, 0.1f, 1.5f));
        Spawn("cube-pets/animal-bunny",    new Vector3( 0f, 0.1f, -1.5f));
        Spawn("cube-pets/animal-elephant", new Vector3( 2.5f, 0.1f, 1.5f));

        // 玩家：mini-forest 的 archer + blaster-kit 的枪
        var hero = Spawn("mini-forest/character-archer", new Vector3(0f, 0.1f, 2.2f));
        if (hero != null)
        {
            hero.transform.localScale = Vector3.one * 1.6f; // archer 实测仅 0.8 单位高 → 放大到与动物同量级
            var gun = Load("blaster-kit/blaster-a");
            if (gun != null)
            {
                var g = (GameObject)Object.Instantiate(gun);
                g.name = "gun";
                g.transform.SetParent(hero.transform, false);
                g.transform.localPosition = new Vector3(0.15f, 0.55f, 0.35f);
                g.transform.localScale = Vector3.one * 1.2f;
            }
        }

        // 一点道具（让画面不空）
        Spawn("mini-forest/tree",   new Vector3(-5f, 0f, -3f));
        Spawn("mini-forest/rocks-low", new Vector3(5f, 0f, -3f));
        Spawn("mini-dungeon/barrel", new Vector3(4.5f, 0f, 2.5f));
        Spawn("mini-dungeon/wood-structure", new Vector3(-4.5f, 0f, 2.5f));

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[P2.5] 验证场已建：" + ScenePath);
    }

    static GameObject Load(string rel)
    {
        string p = KenneyRoot + "/" + rel + ".fbx";
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
        if (go == null) Debug.LogWarning("[P2.5] 找不到模型：" + p);
        return go;
    }

    static GameObject Spawn(string rel, Vector3 pos)
    {
        var go = Load(rel);
        if (go == null) return null;
        var inst = (GameObject)Object.Instantiate(go);
        inst.name = Path.GetFileNameWithoutExtension(rel);
        inst.transform.position = pos;
        return inst;
    }

    // ---------------------------------------------------------------- ② 报告

    [MenuItem("Tools/GUNBOND/P2.5-Kenney/② 打印报告（洋红 / 动画名 / 尺寸）", false, 2)]
    public static void Report()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=================== P2.5 Kenney 验证报告 ===================");

        // ---- 洋红检测 + 动画名 + 尺寸 ----
        string[] dirs = { "cube-pets", "blaster-kit", "mini-forest", "mini-dungeon" };
        int magenta = 0, totalMat = 0;

        foreach (var d in dirs)
        {
            string abs = KenneyRoot + "/" + d;
            if (!AssetDatabase.IsValidFolder(abs)) continue;
            sb.AppendLine("");
            sb.AppendLine("### " + d);

            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { abs }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!p.EndsWith(".fbx")) continue;

                // 动画片段名
                var clips = new List<string>();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
                {
                    var c = o as AnimationClip;
                    if (c != null && !c.name.StartsWith("__preview__")) clips.Add(c.name);
                }

                // 材质 shader 检测（洋红 = shader 为 null 或 InternalErrorShader）
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                var badShaders = new List<string>();
                if (root != null)
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        foreach (var m in r.sharedMaterials)
                        {
                            totalMat++;
                            string sn = (m == null || m.shader == null) ? "<NULL>" : m.shader.name;
                            if (m == null || m.shader == null || sn == "Hidden/InternalErrorShader")
                            { magenta++; badShaders.Add(Path.GetFileName(p)); }
                        }
                    }
                }

                // 尺寸
                string dim = "-";
                if (root != null)
                {
                    foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        var b = r.bounds;
                        dim = string.Format("H={0:F2} W={1:F2} D={2:F2}", b.size.y, b.size.x, b.size.z);
                        break;
                    }
                }

                sb.AppendLine(string.Format("  {0,-26} clips={1,-2} {2}   {3}{4}",
                    Path.GetFileNameWithoutExtension(p), clips.Count, dim,
                    clips.Count > 0 ? "[" + string.Join(", ", clips.ToArray()) + "]" : "",
                    badShaders.Count > 0 ? "  <<< 洋红!" : ""));
            }
        }

        sb.AppendLine("");
        sb.AppendLine("=================== 汇总 ===================");
        sb.AppendLine("材质总数 = " + totalMat + "  洋红/丢shader = " + magenta);
        sb.AppendLine(magenta == 0
            ? "✅ 结论：Kenney 素材在 Built-in RP 下 **无洋红**，可直接使用"
            : "🔴 结论：存在洋红材质，需要转换");

        string txt = sb.ToString();
        Debug.Log(txt);
        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "kenney_report.txt"), txt, new UTF8Encoding(false));
        Debug.Log("[P2.5] 报告已写：" + Path.Combine(OutDir, "kenney_report.txt"));
    }

    // ---------------------------------------------------------------- ③ 出图

    [MenuItem("Tools/GUNBOND/P2.5-Kenney/③ 出图（原生 1600x900）", false, 3)]
    public static void ShotNative()
    {
        Shoot(1600, 900, "kenney_native_1600x900.png", 0, 0);
    }

    [MenuItem("Tools/GUNBOND/P2.5-Kenney/④ 出图（像素化 480x270 → 放大）", false, 4)]
    public static void ShotPixel()
    {
        Shoot(480, 270, "kenney_pixel_raw_480x270.png", 1600, 900);
    }

    static void Shoot(int rw, int rh, string file, int upW, int upH)
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("[P2.5] 场景里没有 Main Camera"); return; }
        Directory.CreateDirectory(OutDir);

        var rt = new RenderTexture(rw, rh, 24, RenderTextureFormat.ARGB32);
        rt.filterMode = FilterMode.Point;
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();

        var prevActive = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rw, rh, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rw, rh), 0, 0);
        tex.Apply();

        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        Debug.Log("[P2.5] 出图：" + Path.Combine(OutDir, file) + "  (" + rw + "x" + rh + ")");

        // 最近邻放大（这就是"像素化"的观感）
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

        cam.targetTexture = prev;
        RenderTexture.active = prevActive;
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
    }

    // ---------------------------------------------------------------- ⑤ 一键

    [MenuItem("Tools/GUNBOND/P2.5-Kenney/★ 一键：建场 → 报告 → 出两张图", false, 20)]
    public static void AllInOne()
    {
        BuildScene();
        Report();
        ShotNative();
        ShotPixel();
        Debug.Log("[P2.5] ✅ 全部完成，图在：" + OutDir);
    }
}
