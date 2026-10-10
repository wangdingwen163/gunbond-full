// P2.5-48 A+B 方案效果图（墙 1.6m + 深色虚空）——含「玩家站在南墙根」实拍
// ★ 只在内存里改（临时墙/材质/fog/玩家位置），**绝不 SaveScene**
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_ABConcept
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float WALL_H = 1.2f;          // 用户拍板：四面都 1.2m
    const float SOUTH_LIMIT = -38.6f;   // PlayerMovement 的硬限位

    static readonly List<GameObject> Temp = new List<GameObject>();
    static readonly List<GameObject> Hidden = new List<GameObject>();
    static Renderer fbR; static Material fbOrig, darkMat;
    static bool fogOn; static FogMode fogMode; static Color fogColor; static float fogStart, fogEnd, fogDensity;

    static Camera cam; static GameObject player; static Vector3 camHome, camRotEuler, playerHome, offset;
    static float camFov, camFar; static CameraClearFlags camClear; static Color camBg;
    static float ringR = 40f;

    [MenuItem("Tools/GUNBOND/边界-出AB方案效果图(含南墙玩家)", false, 51)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 不保存

        var sb = new StringBuilder();
        cam = Camera.main;
        player = GameObject.FindGameObjectWithTag("Player");
        if (cam == null || player == null) { Debug.LogError("[AB] 缺 Camera.main 或 Player"); return; }

        camHome = cam.transform.position; camRotEuler = cam.transform.eulerAngles; camFov = cam.fieldOfView;
        camFar = cam.farClipPlane; camClear = cam.clearFlags; camBg = cam.backgroundColor;
        playerHome = player.transform.position;
        offset = camHome - playerHome;                 // CameraFollow 的固定偏移 = 相机 - 玩家

        sb.AppendLine("== P2.5-49 A+B 方案（墙 1.2m 四面 + 虚空） ==");
        sb.AppendLine("墙高 = " + WALL_H.ToString("F2") + "m   南墙不外移   外面 = 深色虚空");
        sb.AppendLine();
        sb.AppendLine("主相机 pos=" + camHome.ToString("F2") + " euler=" + camRotEuler.ToString("F1")
            + " fov=" + camFov.ToString("F0") + " far=" + camFar.ToString("F0") + " clear=" + camClear);
        sb.AppendLine("玩家初始 pos=" + playerHome.ToString("F2") + "   相机固定偏移 = " + offset.ToString("F2")
            + "  （后方 " + Mathf.Abs(offset.z).ToString("F1") + "m / 上方 " + offset.y.ToString("F1") + "m）");
        float slope = Mathf.Abs(offset.z) / Mathf.Max(0.01f, offset.y);
        sb.AppendLine("遮挡带系数 = 22/15 = " + slope.ToString("F3") + "   ⇒ 墙 " + WALL_H.ToString("F2")
            + "m 的遮挡带 = " + (WALL_H * slope).ToString("F2") + "m");
        sb.AppendLine("南墙(内面约 z=-39.8) 挡住的地面到 z = " + (-39.8f + WALL_H * slope).ToString("F2")
            + "  （玩家硬限位 " + SOUTH_LIMIT.ToString("F1") + "）");
        sb.AppendLine();

        // 边界装饰件环半径
        float sumR = 0f; int cnt = 0;
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t == null) continue;
            string n = t.name;
            if (!(n.StartsWith("barrier") || n == "column")) continue;
            float d = Mathf.Max(Mathf.Abs(t.position.x), Mathf.Abs(t.position.z));
            if (d > 36f) { sumR += d; cnt++; }
        }
        if (cnt > 0) ringR = sumR / cnt;
        sb.AppendLine("边界装饰件 = " + cnt + " 件   环半径 = " + ringR.ToString("F2") + "m");

        var lawn = new List<Transform>();
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t != null && t.name.StartsWith("LawnDeco")) lawn.Add(t);
        var fb = GameObject.Find("FloorBase");
        fbR = fb != null ? fb.GetComponentInChildren<Renderer>() : null;
        if (fbR != null) fbOrig = fbR.sharedMaterial;

        // ================= 00 现状（对照，含南墙玩家） =================
        Sb_Fog(false, Color.black, 0f, 0f);        // 仅快照
        SetAll("00_现状");
        sb.AppendLine();
        sb.AppendLine("[00 现状] 未改动（对照）");

        // ================= 01 A+B =================
        BuildWallRing(ringR, WALL_H, 2.7f);        // A：1.6m 石墙
        HideAll(lawn);                              // B：撤草坪
        if (fbR != null) fbR.sharedMaterial = NewDark();   // B：深色虚空
        Sb_Fog(true, new Color(0.030f, 0.035f, 0.046f), 30f, 85f);
        SetAll("01_AB墙1.2_虚空");
        sb.AppendLine("[01 A+B] 立 1.2m 石墙（" + Mathf.RoundToInt(ringR * 2f / 2.7f) + " 段/面）· 撤 LawnDeco " + lawn.Count
            + " 件 · FloorBase→深色 · 雾 30→85m");
        Revert();

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "ab12_concept.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[AB]\n" + sb.ToString());
        // ★ 绝不 SaveScene
    }

    // ==================== 一组图 ====================

    static void SetAll(string tag)
    {
        // 1) 玩家在场中央 → 跟随相机
        ShotFollow(tag + "_1_玩家在中央", playerHome);
        // 2) 玩家在南墙根 → 跟随相机
        ShotFollow(tag + "_2_玩家在南墙根", new Vector3(0f, playerHome.y, SOUTH_LIMIT));
        // 2b) 南墙根、把玩家藏起来（用于像素差分 = 玩家到底露出多少）
        MovePlayer(new Vector3(0f, playerHome.y, SOUTH_LIMIT));
        if (player.activeSelf) player.SetActive(false);
        Render(new Vector3(0f, playerHome.y, SOUTH_LIMIT) + offset, camRotEuler, camFov, tag + "_2b_南墙根_藏玩家");
        player.SetActive(true);
        MovePlayer(playerHome);
        // 3) 南墙根 侧视（看挡住关系）
        Render(new Vector3(24f, 7f, -33f), LookAt(new Vector3(24f, 7f, -33f), new Vector3(0f, 0.9f, -39.6f)), 45f, tag + "_3_南墙根_侧视");
        // 4) 贴北墙往外
        Render(new Vector3(0f, 3.2f, 33f), LookAt(new Vector3(0f, 3.2f, 33f), new Vector3(0f, 1.2f, 62f)), 55f, tag + "_4_贴北墙往外");
    }

    static void ShotFollow(string file, Vector3 playerPos)
    {
        MovePlayer(playerPos);
        Render(playerPos + offset, camRotEuler, camFov, file);
    }

    static void MovePlayer(Vector3 p)
    {
        if (player != null) player.transform.position = p;
    }

    static Quaternion LookAt(Vector3 from, Vector3 to) { return Quaternion.LookRotation(to - from); }

    static void Render(Vector3 pos, Vector3 euler, float fov, string file)
    {
        Render(pos, Quaternion.Euler(euler), fov, file);
    }

    static void Render(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("ConceptCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot; c.fieldOfView = fov;
        c.clearFlags = camClear; c.backgroundColor = camBg;
        c.nearClipPlane = 0.05f; c.farClipPlane = Mathf.Max(camFar, 150f);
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

    // ==================== A：石墙环 ====================

    static void BuildWallRing(float half, float height, float segLen)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/wall.obj");
        if (asset == null) { Debug.LogWarning("[AB] 没有 wall.obj"); return; }
        var probe = (GameObject)Object.Instantiate(asset);
        var pb = Bounds(probe);
        float h = Mathf.Max(0.01f, pb.size.y);
        float len = Mathf.Max(pb.size.x, pb.size.z);
        bool alongX = pb.size.x >= pb.size.z;
        Object.DestroyImmediate(probe);

        float xs = segLen / Mathf.Max(0.01f, len);
        float ys = height / h;
        int per = Mathf.Max(2, Mathf.RoundToInt((half * 2f) / segLen));

        for (int side = 0; side < 4; side++)
            for (int i = 0; i < per; i++)
            {
                float t = -1f + 2f * (i + 0.5f) / per;
                float a = t * half;
                Vector3 p; float rotY;
                switch (side)
                {
                    case 0: p = new Vector3(a, 0f, half); rotY = alongX ? 0f : 90f; break;
                    case 1: p = new Vector3(half, 0f, a); rotY = alongX ? 90f : 0f; break;
                    case 2: p = new Vector3(a, 0f, -half); rotY = alongX ? 0f : 90f; break;
                    default: p = new Vector3(-half, 0f, a); rotY = alongX ? 90f : 0f; break;
                }
                var go = (GameObject)Object.Instantiate(asset);
                Temp.Add(go); go.name = "ABWall"; SetLayer0(go);
                go.transform.localScale = new Vector3(xs, ys, xs);
                go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
                go.transform.position = p;
                Snap2Ground(go, 0.20f);
            }
    }

    static void Snap2Ground(GameObject go, float groundY)
    {
        var b = Bounds(go);
        go.transform.position += new Vector3(0f, groundY - b.min.y, 0f);
    }

    static Material NewDark()
    {
        if (darkMat != null) return darkMat;
        var sh = Shader.Find("Standard"); if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        darkMat = new Material(sh);
        if (darkMat.HasProperty("_Color")) darkMat.SetColor("_Color", new Color(0.030f, 0.035f, 0.046f));
        if (darkMat.HasProperty("_Glossiness")) darkMat.SetFloat("_Glossiness", 0.02f);
        if (darkMat.HasProperty("_Metallic")) darkMat.SetFloat("_Metallic", 0f);
        return darkMat;
    }

    // ==================== 状态管理 ====================

    static void HideAll(List<Transform> list)
    {
        foreach (var t in list)
            if (t != null && t.gameObject.activeSelf) { t.gameObject.SetActive(false); Hidden.Add(t.gameObject); }
    }

    static void Sb_Fog(bool on, Color c, float s, float e)
    {
        if (s == 0f && e == 0f)
        {
            fogOn = RenderSettings.fog; fogMode = RenderSettings.fogMode; fogColor = RenderSettings.fogColor;
            fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance; fogDensity = RenderSettings.fogDensity;
            return;
        }
        RenderSettings.fog = on; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = c;
        RenderSettings.fogStartDistance = s; RenderSettings.fogEndDistance = e;
    }

    static void Revert()
    {
        foreach (var g in Hidden) if (g != null) g.SetActive(true);
        Hidden.Clear();
        foreach (var g in Temp) if (g != null) Object.DestroyImmediate(g);
        Temp.Clear();
        if (fbR != null && fbOrig != null) fbR.sharedMaterial = fbOrig;
        if (player != null) { player.SetActive(true); player.transform.position = playerHome; }
        RenderSettings.fog = fogOn; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
        RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd; RenderSettings.fogDensity = fogDensity;
    }

    static void SetLayer0(GameObject go) { go.layer = 0; foreach (Transform t in go.transform) SetLayer0(t.gameObject); }

    static Bounds Bounds(GameObject root)
    {
        bool first = true; Bounds b = default(Bounds);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
}
