using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 【P2.5-S1】素材对比测试场工具。
///
/// 为什么要有它：素材包"看着好看"和"在本作相机下好看"是两回事 ——
///   本作是**俯角 30° 的正交相机**（size 6.75），很多 Q 版模型在这个角度会
///   剪影糊成一团、或者比例失真。所以定包必须**在真机视角下 1:1 出图**再决定。
///
/// 两个菜单项：
///   ① 建 ArtTest 测试场 —— **复制主场景**后删掉玩法对象，只留 相机/光照/环境，
///      所以视角、光照、色调与本作**逐项一致**（相机参数是抄的，不是重设的）。
///   ② 出对比图 —— 4 张：真机 1:1 / 特写 / 白底黑剪影 / 放大 6 倍。
///
/// 用法：菜单 Tools ▸ GUNBOND ▸ P2.5
/// </summary>
public static class ArtTestTools
{
    const string MainScene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ArtScene  = "Assets/_Project/Scenes/ArtTest.unity";
    const string ShotDir   = @"C:\Users\liyaj\.openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    const int ShotW = 1600, ShotH = 900;

    /// <summary>真机相机参数 —— 从 Gunbond_Main.unity 逐个抄出（位置/旋转/正交 size）。</summary>
    static readonly Vector3 RealCamPos = new Vector3(1f, 15f, -22f);
    static readonly Quaternion RealCamRot = Quaternion.Euler(30f, 0f, 0f);
    const float RealOrthoSize = 6.75f;

    /// <summary>5 个待替换槽位（x 坐标 → 名字）。模型直接拖进去即可，出图工具按位置取景。</summary>
    static readonly (float x, string label)[] Slots =
    {
        (-6f, "1_玩家"), (-3f, "2_兔子"), (0f, "3_熊"), (3f, "4_大象"), (6f, "5_武器")
    };

    // ============================================================
    // ① 建测试场
    // ============================================================

    [MenuItem("Tools/GUNBOND/P2.5/① 建 ArtTest 测试场（复制主场景）", false, 300)]
    public static void BuildArtTestScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (File.Exists(ArtScene))
        {
            if (!EditorUtility.DisplayDialog("ArtTest 已存在",
                    ArtScene + "\n\n要被覆盖吗？（旧文件不会备份）", "覆盖", "取消"))
                return;
            AssetDatabase.DeleteAsset(ArtScene);
        }

        if (!AssetDatabase.CopyAsset(MainScene, ArtScene))
        {
            Debug.LogError("[ArtTest] 复制主场景失败：" + MainScene);
            return;
        }
        AssetDatabase.Refresh();

        Scene sc = EditorSceneManager.OpenScene(ArtScene, OpenSceneMode.Single);

        // ---- 剪枝：只留 相机 / 光照 / 环境，删掉一切玩法对象 ----
        int killed = 0;
        foreach (GameObject go in sc.GetRootGameObjects())
        {
            if (Keep(go.name))
                continue;
            UnityEngine.Object.DestroyImmediate(go);
            killed++;
        }

        // ---- 相机：摘掉跟随脚本，钉死在真机参数上 ----
        Camera cam = null;
        foreach (Camera c in UnityEngine.Object.FindObjectsOfType<Camera>())
        {
            if (cam == null || c.CompareTag("MainCamera"))
                cam = c;
        }
        if (cam != null)
        {
            foreach (MonoBehaviour mb in cam.GetComponents<MonoBehaviour>())
                if (mb != null && mb.GetType().Name == "CameraFollow")
                    UnityEngine.Object.DestroyImmediate(mb);

            cam.transform.position = RealCamPos;
            cam.transform.rotation = RealCamRot;
            cam.orthographic = true;
            cam.orthographicSize = RealOrthoSize;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 1000f;
            cam.gameObject.name = "Main Camera  (真机参数，勿动)";
        }
        else
        {
            Debug.LogWarning("[ArtTest] 场景里没找到相机 —— 请手动核对");
        }

        // ---- 地面：没有就补一块 30x30，方便看比例 ----
        bool hasGround = false;
        foreach (Renderer r in UnityEngine.Object.FindObjectsOfType<Renderer>())
            if (r.name.ToLowerInvariant().Contains("ground") || r.name.ToLowerInvariant().Contains("floor"))
                hasGround = true;

        if (!hasGround)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Plane);
            g.name = "Ground (30x30)";
            g.transform.position = Vector3.zero;
            g.transform.localScale = new Vector3(3f, 1f, 3f);   // Plane 原尺寸 10 → 30
        }

        // ---- 5 个槽位：半透明方块 + 地面名字牌（拖模型进来即可）----
        GameObject row = new GameObject("── 候选槽位（把模型拖到对应方块上）──");
        foreach ((float x, string label) in Slots)
        {
            GameObject slot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slot.name = "SLOT_" + label;
            slot.transform.SetParent(row.transform, false);
            slot.transform.position = new Vector3(x, 0.5f, 0f);
            slot.transform.localScale = Vector3.one;

            GameObject labelGo = new GameObject("label");
            labelGo.transform.SetParent(row.transform, false);
            labelGo.transform.position = new Vector3(x, 0.02f, 1.6f);
            var tm = labelGo.AddComponent<TextMesh>();
            tm.text = label;
            tm.characterSize = 0.25f;
            tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = Color.white;
        }

        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc);
        Debug.Log("[ArtTest] 已生成 " + ArtScene + "（删掉 " + killed + " 个玩法对象，保留相机/光照/环境）");
    }

    /// <summary>白名单：只有这些根对象保留（其余全是玩法，删）。</summary>
    static bool Keep(string name)
    {
        string n = name.ToLowerInvariant();
        return n.Contains("camera") || n.Contains("light") || n.Contains("environment")
            || n.Contains("ground") || n.Contains("floor") || n.Contains("post")
            || n.Contains("volume") || n.Contains("音") || n.Contains("槽位");
    }

    // ============================================================
    // ② 出对比图
    // ============================================================

    [MenuItem("Tools/GUNBOND/P2.5/② 出对比图（4 张 · 真机1:1/特写/剪影/放大6x）", false, 301)]
    public static void Shoot()
    {
        Camera cam = null;
        foreach (Camera c in UnityEngine.Object.FindObjectsOfType<Camera>())
            if (cam == null || c.CompareTag("MainCamera"))
                cam = c;
        if (cam == null)
        {
            Debug.LogError("[ArtTest] 找不到相机。请先打开 ArtTest 场景。");
            return;
        }

        Directory.CreateDirectory(ShotDir);

        Vector3 pos = cam.transform.position;
        Quaternion rot = cam.transform.rotation;

        // 1) 真机 1:1（就是主场景的相机参数，不动）
        Shot(cam, pos, rot, RealOrthoSize, false, "1_真机1to1");
        // 2) 特写（压低相机高度、缩到 2.2）
        Shot(cam, new Vector3(0f, 6f, -11f), Quaternion.Euler(22f, 0f, 0f), 2.2f, false, "2_特写");
        // 3) 白底黑剪影 —— 判断"远看能不能认出是谁"，比配色更能暴露造型问题
        Shot(cam, pos, rot, RealOrthoSize, true, "3_白底黑剪影");
        // 4) 放大 6 倍（看贴图与面数糙不糙）
        Shot(cam, new Vector3(0f, 6f, -11f), Quaternion.Euler(22f, 0f, 0f), RealOrthoSize / 6f, false, "4_放大6x");

        Debug.Log("[ArtTest] 4 张对比图已出 → " + ShotDir);
        EditorUtility.RevealInFinder(ShotDir);
    }

    static void Shot(Camera cam, Vector3 pos, Quaternion rot, float orthoSize, bool silhouette, string name)
    {
        var rt = new RenderTexture(ShotW, ShotH, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;

        CameraClearFlags oldFlags = cam.clearFlags;
        Color oldBg = cam.backgroundColor;

        cam.transform.position = pos;
        cam.transform.rotation = rot;
        cam.orthographic = true;
        cam.orthographicSize = orthoSize;
        cam.targetTexture = rt;
        if (silhouette)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.white;   // 白底，便于后面抠成黑剪影
        }

        cam.Render();

        RenderTexture prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(ShotW, ShotH, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, ShotW, ShotH), 0, 0);
        tex.Apply();

        if (silhouette)
        {
            // 白底 → 凡是"不是背景"的像素涂黑。比写 shader 稳，也不依赖 URP 版本。
            Color32[] px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                bool isBg = px[i].r > 240 && px[i].g > 240 && px[i].b > 240;
                px[i] = isBg ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
            }
            tex.SetPixels32(px);
            tex.Apply();
        }

        RenderTexture.active = prev;
        cam.targetTexture = null;
        cam.clearFlags = oldFlags;
        cam.backgroundColor = oldBg;

        byte[] png = tex.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);

        string path = Path.Combine(ShotDir, name + ".png");
        File.WriteAllBytes(path, png);
        Debug.Log("[ArtTest]   ✔ " + path);
    }
}
