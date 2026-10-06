// P2.5-20b 真实截图取证（不开 -nographics，用 RenderTexture 抓图）
using System.IO; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_Shot19
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/P2.5-20b 截图", false, 65)]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        var cam = Camera.main;
        Directory.CreateDirectory(OutDir);
        // 1) 游戏视角
        Shade(cam.transform.position, cam.transform.rotation, cam.fieldOfView, "view19_game.png");
        // 2) 玩家近景 3/4（看枪 / 看脚）
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null)
        {
            var p = pl.transform.position;
            Shade(p + new Vector3(2.2f, 2.4f, -3.2f), Quaternion.LookRotation((p + Vector3.up * 0.6f) - (p + new Vector3(2.2f, 2.4f, -3.2f))), 45f, "view19_player_34.png");
            // 3) 正后方（相机真实朝向）
            Shade(p + new Vector3(0f, 3.2f, -5.5f), Quaternion.LookRotation((p + Vector3.up * 0.5f) - (p + new Vector3(0f, 3.2f, -5.5f))), 40f, "view19_player_back.png");
            // 4) 正前方（看枪口前侧）
            Shade(p + new Vector3(0f, 3.2f, 5.5f), Quaternion.LookRotation((p + Vector3.up * 0.5f) - (p + new Vector3(0f, 3.2f, 5.5f))), 40f, "view19_player_front.png");
        }
        Debug.Log("[P2.5-20b] SHOT DONE");
        EditorApplication.Exit(0);
    }

    static void Shade(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("ShotCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.06f, 0.06f, 0.07f, 1f);
        c.cullingMask = -1; c.nearClipPlane = 0.05f; c.farClipPlane = 300f;
        int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt;
        c.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(go);
        Debug.Log("[shot] " + file);
    }
}