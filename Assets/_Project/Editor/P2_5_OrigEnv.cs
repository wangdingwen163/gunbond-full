// P2.5-33 还原「环境替换前」的原始终局布局并出全场图（临时实例化官方 Environment.prefab，不保存）
using System.IO;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_OrigEnv
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Pf = "Assets/_Imported/Prefabs/Environment/Environment.prefab";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/原始环境布局出图", false, 93)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Directory.CreateDirectory(OutDir);
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Pf);
        if (asset == null) { Debug.LogError("[orig] 找不到 " + Pf); EditorApplication.Exit(1); return; }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        inst.transform.position = Vector3.zero; inst.transform.rotation = Quaternion.identity; inst.transform.localScale = Vector3.one;
        // 把我们的 KayKit 环境临时关掉，只看原始布局
        var env = GameObject.Find("ENV_Dungeon");
        if (env != null) env.SetActive(false);
        Bounds b = default(Bounds); bool f = true;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true)) { if (f) { b = r.bounds; f = false; } else b.Encapsulate(r.bounds); }
        Debug.Log("[orig] Environment 渲染包围盒 center=" + b.center.ToString("F1") + " size=" + b.size.ToString("F1"));
        int n = 0; foreach (var t in inst.GetComponentsInChildren<Transform>(true)) n++;
        Debug.Log("[orig] 节点数=" + n);

        Shot(new Vector3(b.center.x, 60f, b.center.z), Quaternion.Euler(90f, 0f, 0f), 0f, 52f, true, "orig_plan.png");
        Shot(new Vector3(b.center.x, 22f, b.center.z - 30f), Quaternion.LookRotation(new Vector3(b.center.x, 0f, b.center.z) - new Vector3(b.center.x, 22f, b.center.z - 30f)), 60f, 0f, false, "orig_34.png");
        Shot(new Vector3(b.center.x + 1f, 15f, b.center.z - 22f), Quaternion.Euler(30f, 0f, 0f), 60f, 0f, false, "orig_game.png");
        Object.DestroyImmediate(inst);
        Debug.Log("[orig] DONE (未保存)");
        EditorApplication.Exit(0);
    }
    static void Shot(Vector3 pos, Quaternion rot, float fov, float ortho, bool isOrtho, string file)
    {
        var go = new GameObject("C"); var c = go.AddComponent<Camera>();
        c.orthographic = isOrtho; c.orthographicSize = ortho; c.fieldOfView = fov;
        c.transform.position = pos; c.transform.rotation = rot;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.05f, 0.05f, 0.06f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.1f; c.farClipPlane = 400f;
        int W = 1200, H = isOrtho ? 1200 : 675;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
        Debug.Log("[orig] " + file);
    }
}