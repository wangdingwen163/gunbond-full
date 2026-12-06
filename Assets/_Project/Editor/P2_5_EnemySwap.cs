// P2.5-② 换敌人（第一只：熊）—— 用现有 ZomBear.prefab 当**模板**克隆，
// 保留全部已调好的玩法组件/数值，只把「外观」换成 Kenney cube-pets 的 animal-polar。
//
// 铁律：先接新资产 → 验证 → 再断旧引用 → 最后才删文件。
//   → 本工具**只禁用**旧渲染器（不删），并生成**新** prefab；旧 prefab 原封不动。
//
// 兼容：根上会打 EnemyKindTag = Bear（否则换名字后动态平衡静默全废）。
//
// 出图：一张"游戏机位"远景 + 一张"特写"，各 raw + final（final = 手动跑真后处理）。
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class P2_5_EnemySwap
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string Marker = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\_enemyswap_done.txt";

    const string TemplatePath = "Assets/_Imported/Prefabs/Enemies/ZomBear.prefab";
    const string KenneyPath   = "Assets/_Project/Art/Kenney/cube-pets/animal-polar.fbx";
    const string OutFolder    = "Assets/_Project/Prefabs/Enemies";
    const string OutPrefab    = "Assets/_Project/Prefabs/Enemies/Enemy_Bear_Kenney.prefab";

    // 朝向修正（Kenney 模型前向若不同，改这里）：单位 = 度
    const float FaceYaw = 0f;

    // ★ 2026-11-15 停用自动执行 —— 2026-09-30 的一次性「换敌人」工具。会 Instantiate + SaveAsPrefabAsset + SaveScene。
    //   实测 2026-11-15 17:24 复发：因 _Imported 已于 11-14 隔离，模板找不到 → 在 SaveScene 前 return（未破坏），
    //   但 Marker 仍被写成 done。它同样靠 tmp 里的 Marker 判重。

    //   需要时仍可用 Tools/GUNBOND 菜单手动跑（方法体保留）。

    // [InitializeOnLoadMethod]
    static void AutoRun()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(Marker)) return;
            if (Camera.main == null)
            {
                Debug.LogWarning("[P2.5-②] 自动换敌人暂缓：当前场景没有 Main Camera（请打开 Gunbond_Main）");
                return;
            }
            try { Run(); File.WriteAllText(Marker, "done\n", new UTF8Encoding(false)); }
            catch (System.Exception e) { Debug.LogError("[P2.5-②] 抛异常：" + e); }
        };
    }

    [MenuItem("Tools/GUNBOND/换敌人-熊（P2.5-②）", false, 30)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("================ P2.5-② 换敌人(熊) ================");

        // ---------- 0. 载入模板 / Kenney 模型 ----------
        var template = AssetDatabase.LoadAssetAtPath<GameObject>(TemplatePath);
        var kenney = AssetDatabase.LoadAssetAtPath<GameObject>(KenneyPath);
        if (template == null) { Debug.LogError("[P2.5-②] 找不到模板 " + TemplatePath); return; }
        if (kenney == null) { Debug.LogError("[P2.5-②] 找不到模型 " + KenneyPath); return; }
        sb.AppendLine("模板: " + TemplatePath + "   Kenney: " + KenneyPath);

        // ---------- 1. 克隆模板 ----------
        var go = (GameObject)Object.Instantiate(template);
        go.name = "Enemy_Bear_Kenney";
        go.transform.position = Vector3.zero;
        go.transform.rotation = Quaternion.identity;

        // ---------- 2. 量旧外观的包围盒，然后禁用旧渲染器 ----------
        bool first = true;
        Bounds ob = default;
        int oldCount = 0;
        foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (first) { ob = r.bounds; first = false; } else ob.Encapsulate(r.bounds);
            r.enabled = false; oldCount++;
        }
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (first) { ob = r.bounds; first = false; } else ob.Encapsulate(r.bounds);
            r.enabled = false; oldCount++;
        }
        sb.AppendLine("旧外观渲染器: " + oldCount + " 个，包围盒 center=" + ob.center + " size=" + ob.size);

        // ---------- 3. 挂 Kenney 外观 ----------
        var kgo = (GameObject)Object.Instantiate(kenney, go.transform);
        kgo.name = "Visual_Kenney";
        kgo.transform.localPosition = Vector3.zero;
        kgo.transform.localRotation = Quaternion.identity;
        kgo.transform.localScale = Vector3.one;
        if (Mathf.Abs(FaceYaw) > 0.01f) kgo.transform.Rotate(0f, FaceYaw, 0f, Space.World);

        // 先量 Kenney 自身包围盒（scale=1）
        Bounds kb = UnionBounds(kgo);
        sb.AppendLine("Kenney 原始包围盒: center=" + kb.center + " size=" + kb.size);

        // 等比缩放到"和旧外观一样高"
        float s = (kb.size.y > 1e-4f) ? (ob.size.y / kb.size.y) : 1f;
        kgo.transform.localScale = Vector3.one * s;

        // 重新量，然后对齐：脚底齐平、水平居中
        Bounds kb2 = UnionBounds(kgo);
        Vector3 delta = new Vector3(ob.center.x - kb2.center.x,
                                    ob.min.y    - kb2.min.y,
                                    ob.center.z - kb2.center.z);
        kgo.transform.position += delta;
        Bounds kb3 = UnionBounds(kgo);
        sb.AppendLine("缩放 s=" + s.ToString("F3") + "  → 最终包围盒 center=" + kb3.center + " size=" + kb3.size);

        // ---------- 4. 打显式种类标记 ----------
        var tag = go.GetComponent<EnemyKindTag>();
        if (tag == null) tag = go.AddComponent<EnemyKindTag>();
        tag.kind = EnemyKind.Bear;
        sb.AppendLine("EnemyKindTag.kind = Bear");

        // ---------- 5. 存成新 prefab（旧 prefab 不动） ----------
        if (!AssetDatabase.IsValidFolder(OutFolder))
            AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Enemies");
        var saved = PrefabUtility.SaveAsPrefabAsset(go, OutPrefab);
        sb.AppendLine("新 prefab: " + OutPrefab + "  (saved=" + (saved != null) + ")");

        // ---------- 6. 出图（把敌人摆到相机注视点，拍完销毁） ----------
        var focus = new Vector3(1f, 0f, 4f);
        go.transform.position = focus;
        Capture(Camera.main, true,  focus, 0f,   "enemyswap_wide",  sb);
        Capture(null,        false, focus, 1.9f, "enemyswap_close", sb);

        Object.DestroyImmediate(go);

        // ---------- 7. 把"熊"那个刷怪器指到新 prefab ----------
        int swapped = 0;
        foreach (var sp in Object.FindObjectsOfType<EnemySpawner>(true))
        {
            if (sp.enemy == null) continue;
            if (!sp.enemy.name.ToLowerInvariant().Contains("bear")) continue;
            sb.AppendLine("刷怪器命中: " + sp.name + "  旧=" + sp.enemy.name + " (间隔 " + sp.spawnInterval + "s)");
            Undo.RecordObject(sp, "P2.5-② swap enemy");
            sp.enemy = saved;
            EditorUtility.SetDirty(sp);
            swapped++;
        }
        sb.AppendLine("已改刷怪器数 = " + swapped);

        // ---------- 8. 保存场景 ----------
        var sc = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc);
        sb.AppendLine("场景已保存: " + sc.path);

        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "enemyswap_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    static Bounds UnionBounds(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static void Capture(Camera cam, bool useRealCam, Vector3 focus, float orthoSize, string tag, StringBuilder sb)
    {
        const int W = 1600, H = 900;
        GameObject tmp = null;
        Camera c = cam;
        bool created = false;

        if (!useRealCam)
        {
            // 特写：临时相机（与游戏机位同角度 30°，只把它拉近）
            tmp = new GameObject("P2_5_CloseCam");
            c = tmp.AddComponent<Camera>();
            c.orthographic = true;
            c.orthographicSize = orthoSize;
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = new Color(0.50f, 0.50f, 0.55f);
            float d = 6f;
            c.transform.position = focus + new Vector3(0f, d * 0.5f, -d * 0.866f);
            c.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
            created = true;
        }

        var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
        var prevT = c.targetTexture;
        c.targetTexture = rt;
        c.Render();
        c.targetTexture = prevT;

        Dump(rt, tag + "_raw.png");
        var fin = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
        ApplyPostFx(c, rt, fin);
        Dump(fin, tag + "_final.png");
        RenderTexture.ReleaseTemporary(fin);
        RenderTexture.ReleaseTemporary(rt);

        if (created) Object.DestroyImmediate(tmp);
        sb.AppendLine("出图: " + tag + "_raw / " + tag + "_final");
    }

    static void ApplyPostFx(Camera cam, RenderTexture src, RenderTexture dst)
    {
        var sh = Shader.Find("GUNBOND/PostFx");
        if (sh == null || !sh.isSupported) { Graphics.Blit(src, dst); return; }
        var mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
        var fx = cam.GetComponent<PostFxCamera>();
        if (fx != null)
        {
            mat.SetFloat("_Threshold", fx.threshold); mat.SetFloat("_BloomStrength", fx.bloomStrength);
            mat.SetFloat("_Exposure", fx.exposure);   mat.SetFloat("_Saturation", fx.saturation);
            mat.SetFloat("_Vignette", fx.vignette);   mat.SetFloat("_ShadowStart", fx.shadowStart);
            mat.SetFloat("_ShadowWidth", fx.shadowWidth); mat.SetFloat("_ShadowDesat", fx.shadowDesat);
            mat.SetFloat("_ShadowDarken", fx.shadowDarken);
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
        RenderTexture.ReleaseTemporary(a); RenderTexture.ReleaseTemporary(b);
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
        Debug.Log("[P2.5-②] 出图：" + Path.Combine(OutDir, file));
    }
}
