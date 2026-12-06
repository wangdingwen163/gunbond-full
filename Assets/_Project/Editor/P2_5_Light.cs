// P2.5-① 修光：给 Gunbond_Main 补一盏主光 + 一盏补光，并把环境光从「冷灰蓝 Skybox」
// 改成中性三色；出「修光前 / 修光后」各两张（raw + 手动跑一遍真后处理）。
//
// ★ 为什么要手动跑后处理：
//   编辑器里 Camera.Render() 抓到 RenderTexture 这条路 **不执行 OnRenderImage**，
//   所以 PostFxCamera 在抓图里完全看不到。要拍「最终效果」必须在抓图后手动 blit 一遍，
//   流程与 PostFxCamera.OnRenderImage 完全一致。
//
// 可逆：菜单「修光-还原」把两盏灯删掉、环境光还原成原值。
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class P2_5_Light
{
    const string OutDir   = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string KeyName  = "GUNBOND_KeyLight";
    const string FillName = "GUNBOND_FillLight";
    const int W = 1600, H = 900;

    const string Marker = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\_light_done.txt";

    // ★ 菜单时机不稳（实测：用户点的时候菜单项还没出现）→ 改为**自动跑**：
    //   域重载后延迟一帧执行；已跑过则看 Marker 跳过。Play 模式不跑。
    // ★ 2026-11-15 停用自动执行 —— 2026-09-30 的一次性「修光」工具。会无条件覆盖环境光并 SaveScene。
    //   实测 2026-11-15 17:24 Unity 打开工程即触发：环境光 0.19/0.23/0.30 → 0.45/0.46/0.50（变亮），
    //   破坏了后来视觉定稿的暗调。它靠 tmp 里的 Marker 判重，tmp 一被清理就复发。
    //   需要时仍可用 Tools/GUNBOND 菜单手动跑（方法体保留）。
    // [InitializeOnLoadMethod]
    static void AutoRun()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(Marker)) return;
            var cam = Camera.main;
            if (cam == null)
            {
                Debug.LogWarning("[P2.5-①] 自动修光暂缓：当前场景没有 Main Camera（请打开 Gunbond_Main 场景后任意重编译/切回 Unity 会重试）");
                return;
            }
            try
            {
                Fix();
                File.WriteAllText(Marker, "done\n", new UTF8Encoding(false));
            }
            catch (System.Exception e)
            {
                Debug.LogError("[P2.5-①] 自动修光抛异常：" + e);
            }
        };
    }

    [MenuItem("Tools/GUNBOND/修光（P2.5-①）", false, 20)]
    public static void Fix()
    {
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("[P2.5-①] 当前场景没有 Main Camera —— 请先打开 Gunbond_Main 场景"); return; }
        Directory.CreateDirectory(OutDir);

        var sb = new StringBuilder();
        sb.AppendLine("================ P2.5-① 修光 ================");

        // ---------- 修光前 ----------
        Capture(cam, "light_before", sb);

        // ---------- 打光 ----------
        UpsertLight(KeyName, new Vector3(50f, -32f, 0f), new Color(1.00f, 0.95f, 0.88f),
                    1.15f, LightShadows.Soft, 0.65f, sb);
        UpsertLight(FillName, new Vector3(-12f, 148f, 0f), new Color(0.55f, 0.62f, 0.80f),
                    0.32f, LightShadows.None, 0f, sb);

        sb.AppendLine("环境光(旧): mode=" + RenderSettings.ambientMode +
                      " sky=" + RenderSettings.ambientSkyColor +
                      " equator=" + RenderSettings.ambientEquatorColor +
                      " ground=" + RenderSettings.ambientGroundColor);
        RenderSettings.ambientMode        = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor    = new Color(0.45f, 0.46f, 0.50f);
        RenderSettings.ambientEquatorColor = new Color(0.36f, 0.36f, 0.40f);
        RenderSettings.ambientGroundColor  = new Color(0.20f, 0.19f, 0.18f);
        RenderSettings.ambientIntensity   = 1.0f;
        sb.AppendLine("环境光(新): mode=" + RenderSettings.ambientMode +
                      " sky=" + RenderSettings.ambientSkyColor);

        // ---------- 修光后 ----------
        Capture(cam, "light_after", sb);

        // ---------- 保存场景 ----------
        var sc = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc);
        sb.AppendLine("场景已保存: " + sc.path);
        sb.AppendLine("还原方法: 菜单 Tools/GUNBOND/修光-还原（P2.5-①）");

        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "light_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.Refresh();
    }

    [MenuItem("Tools/GUNBOND/修光-还原（P2.5-①）", false, 21)]
    public static void Revert()
    {
        var k = GameObject.Find(KeyName);
        if (k != null) Undo.DestroyObjectImmediate(k);
        var f = GameObject.Find(FillName);
        if (f != null) Undo.DestroyObjectImmediate(f);

        RenderSettings.ambientMode         = AmbientMode.Skybox;
        RenderSettings.ambientSkyColor     = new Color(0.212f, 0.227f, 0.259f);
        RenderSettings.ambientEquatorColor = new Color(0.114f, 0.125f, 0.133f);
        RenderSettings.ambientGroundColor  = new Color(0.047f, 0.043f, 0.035f);
        RenderSettings.ambientIntensity    = 1.0f;

        var sc = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc);
        Debug.Log("[P2.5-①] 已还原修光（两盏灯删除、环境光复原）");
    }

    // ------------------------------------------------------------------ 灯
    static void UpsertLight(string name, Vector3 euler, Color color, float intensity,
                            LightShadows shadows, float shadowStrength, StringBuilder sb)
    {
        var go = GameObject.Find(name);
        if (go == null)
        {
            go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "P2.5 light " + name);
            sb.AppendLine("新建灯: " + name);
        }
        else sb.AppendLine("更新灯: " + name);

        var l = go.GetComponent<Light>();
        if (l == null) l = go.AddComponent<Light>();
        l.type           = LightType.Directional;
        l.color          = color;
        l.intensity      = intensity;
        l.shadows        = shadows;
        l.shadowStrength = shadowStrength;
        l.shadowBias     = 0.05f;
        go.transform.position = new Vector3(0f, 12f, 0f);
        go.transform.rotation = Quaternion.Euler(euler);
        sb.AppendLine("    euler=" + euler + "  color=" + color + "  intensity=" + intensity + "  shadows=" + shadows);
    }

    // ------------------------------------------------------------------ 抓图
    static void Capture(Camera cam, string tag, StringBuilder sb)
    {
        var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
        var prevT = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prevT;

        Dump(rt, tag + "_raw.png");

        var fin = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
        ApplyPostFx(cam, rt, fin);
        Dump(fin, tag + "_final.png");
        RenderTexture.ReleaseTemporary(fin);

        RenderTexture.ReleaseTemporary(rt);
        sb.AppendLine("出图: " + tag + "_raw.png / " + tag + "_final.png");
    }

    // 复刻 PostFxCamera.OnRenderImage 的完整流程（因为抓图路径不跑它）
    static void ApplyPostFx(Camera cam, RenderTexture src, RenderTexture dst)
    {
        var sh = Shader.Find("GUNBOND/PostFx");
        if (sh == null || !sh.isSupported) { Graphics.Blit(src, dst); return; }

        var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        var fx = cam.GetComponent<PostFxCamera>();
        if (fx != null)
        {
            mat.SetFloat("_Threshold",     fx.threshold);
            mat.SetFloat("_BloomStrength", fx.bloomStrength);
            mat.SetFloat("_Exposure",      fx.exposure);
            mat.SetFloat("_Saturation",    fx.saturation);
            mat.SetFloat("_Vignette",      fx.vignette);
            mat.SetFloat("_ShadowStart",   fx.shadowStart);
            mat.SetFloat("_ShadowWidth",   fx.shadowWidth);
            mat.SetFloat("_ShadowDesat",   fx.shadowDesat);
            mat.SetFloat("_ShadowDarken",  fx.shadowDarken);
        }

        int w = src.width, h = src.height;
        int bw = Mathf.Max(2, w / 2), bh = Mathf.Max(2, h / 2);
        var a = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.DefaultHDR);
        var b = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.DefaultHDR);

        Graphics.Blit(src, a, mat, 0);
        for (int i = 0; i < 2; i++)
        {
            mat.SetVector("_BlurDir", new Vector4(1f, 0f, 0f, 0f)); Graphics.Blit(a, b, mat, 1);
            mat.SetVector("_BlurDir", new Vector4(0f, 1f, 0f, 0f)); Graphics.Blit(b, a, mat, 2);
        }
        mat.SetTexture("_BloomTex", a);
        Graphics.Blit(src, dst, mat, 3);

        RenderTexture.ReleaseTemporary(a);
        RenderTexture.ReleaseTemporary(b);
        UnityEngine.Object.DestroyImmediate(mat);
    }

    static void Dump(RenderTexture rt, string file)
    {
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = prev;
        UnityEngine.Object.DestroyImmediate(tex);
        Debug.Log("[P2.5-①] 出图：" + Path.Combine(OutDir, file));
    }
}
