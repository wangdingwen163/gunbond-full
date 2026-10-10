// P2.5-54 「墙外黑边」归因实验（只读）：逐个关掉候选，看谁该负责
// 候选：① 墙的阴影 ② FloorBase(虚空) ③ 雾 ④ 天空(skybox)
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_BlackRimDiag
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    static Camera cam; static GameObject player; static Vector3 camRotEuler, playerHome, offset;
    static float camFov, camFar; static CameraClearFlags camClear; static Color camBg;
    static float fogStart, fogEnd; static Color fogColor; static bool fogOn;

    [MenuItem("Tools/GUNBOND/边界-黑边归因实验(只读)", false, 56)]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-54 墙外黑边 归因实验 ==");

        cam = Camera.main; player = GameObject.FindGameObjectWithTag("Player");
        camRotEuler = cam.transform.eulerAngles; camFov = cam.fieldOfView; camFar = cam.farClipPlane;
        camClear = cam.clearFlags; camBg = cam.backgroundColor;
        playerHome = player.transform.position;
        offset = cam.transform.position - playerHome;
        fogOn = RenderSettings.fog; fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance; fogColor = RenderSettings.fogColor;
        sb.AppendLine("游戏视角相机 = " + (playerHome + offset).ToString("F2") + " euler " + camRotEuler.ToString("F1") + " fov " + camFov.ToString("F0"));
        sb.AppendLine("雾 = " + fogOn + " " + fogStart.ToString("F0") + "→" + fogEnd.ToString("F0") + " 色 " + fogColor);

        // 收集墙
        var walls = new List<Renderer>();
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t != null && t.name.StartsWith("Wall_"))
                foreach (var r in t.GetComponentsInChildren<Renderer>(true)) walls.Add(r);
        sb.AppendLine("墙渲染器 = " + walls.Count);

        var fb = GameObject.Find("FloorBase");
        var fbRends = new List<Renderer>();
        if (fb != null) foreach (var r in fb.GetComponentsInChildren<Renderer>(true)) fbRends.Add(r);
        sb.AppendLine("FloorBase 渲染器 = " + fbRends.Count);

        int W = 1200, H = 760;

        // A 现状
        Render(Views(), "A_现状");

        // B 墙不投影
        var prev = new UnityEngine.Rendering.ShadowCastingMode[walls.Count];
        for (int i = 0; i < walls.Count; i++) { prev[i] = walls[i].shadowCastingMode; walls[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
        Render(Views(), "B_墙不投影");
        for (int i = 0; i < walls.Count; i++) walls[i].shadowCastingMode = prev[i];

        // C 隐藏 FloorBase
        var st = new bool[fbRends.Count];
        for (int i = 0; i < fbRends.Count; i++) { st[i] = fbRends[i].enabled; fbRends[i].enabled = false; }
        Render(Views(), "C_隐藏FloorBase");
        for (int i = 0; i < fbRends.Count; i++) fbRends[i].enabled = st[i];

        // D 关雾
        RenderSettings.fog = false;
        Render(Views(), "D_关雾");
        RenderSettings.fog = fogOn;

        // E 相机 clear 改纯黑（判断"黑"是不是天空）
        var cc = cam.clearFlags; var cb = cam.backgroundColor;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        Render(Views(), "E_天空改纯黑");
        cam.clearFlags = cc; cam.backgroundColor = cb;

        File.WriteAllText(Path.Combine(OutDir, "rimdiag.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
    }

    static Vector3[] Views()
    {
        // 三机位：① 游戏跟随视角 ② 场内看北墙 ③ 贴北墙往外
        return new Vector3[] { playerHome + offset, new Vector3(0f, 9f, 6f), new Vector3(0f, 3.2f, 33f) };
    }

    static void Render(Vector3[] views, string tag)
    {
        var rots = new Quaternion[] {
            Quaternion.Euler(camRotEuler),
            Quaternion.LookRotation(new Vector3(0f, 1.0f, 39.5f) - views[1]),
            Quaternion.LookRotation(new Vector3(0f, 1.2f, 62f) - views[2])
        };
        var fovs = new float[] { camFov, 50f, 55f };
        var names = new string[] { "1_游戏视角", "2_场内看北墙", "3_贴北墙往外" };
        for (int i = 0; i < 3; i++) Shot(views[i], rots[i], fovs[i], tag + "_" + names[i]);
    }

    static void Shot(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("DiagCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = cam.clearFlags; c.backgroundColor = cam.backgroundColor;
        c.nearClipPlane = 0.05f; c.farClipPlane = 400f;
        c.cullingMask = -1; c.allowHDR = false;
        int W = 1200, H = 760;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(go);
    }
}
