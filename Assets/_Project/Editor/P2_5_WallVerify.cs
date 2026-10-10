// P2.5-51 落地后验证（只读）：复核墙环真实尺寸 + 用真场景渲染 4 张验收图
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI;

public static class P2_5_WallVerify
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float SOUTH_LIMIT = -38.6f;

    static Camera cam; static GameObject player; static Vector3 camRotEuler, playerHome, offset;
    static float camFov, camFar; static CameraClearFlags camClear; static Color camBg;

    [MenuItem("Tools/GUNBOND/边界-落地后验证(只读)", false, 53)]
    public static void Verify()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 不保存

        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-51 边界落地后验证 ==");

        // ---- 墙环统计 ----
        var walls = new List<Transform>();
        foreach (var t in Object.FindObjectsOfType<Transform>())
            if (t != null && t.name.StartsWith("Wall_")) walls.Add(t);
        float rmin = 999f, rmax = -999f, hmin = 999f, hmax = -999f;
        int withBox = 0, withObs = 0;
        foreach (var t in walls)
        {
            float r = Mathf.Max(Mathf.Abs(t.position.x), Mathf.Abs(t.position.z));
            if (r < rmin) rmin = r; if (r > rmax) rmax = r;
            var b = Bounds(t.gameObject);
            if (b.min.y < hmin) hmin = b.min.y;
            if (b.max.y > hmax) hmax = b.max.y;
            if (t.GetComponent<BoxCollider>() != null) withBox++;
            if (t.GetComponent<NavMeshObstacle>() != null) withObs++;
        }
        sb.AppendLine("墙段 = " + walls.Count + " 件   环半径 " + rmin.ToString("F2") + " ~ " + rmax.ToString("F2") + "m"
            + "   墙高(底面~顶面) " + hmin.ToString("F2") + " ~ " + hmax.ToString("F2") + "m   ⇒ 实际高度 " + (hmax - hmin).ToString("F2") + "m");
        sb.AppendLine("带 BoxCollider = " + withBox + "   带 NavMeshObstacle = " + withObs);

        // 抽查一段北墙的碰撞盒
        foreach (var t in walls)
        {
            if (!t.name.StartsWith("Wall_0_")) continue;
            var bc = t.GetComponent<BoxCollider>();
            if (bc == null) continue;
            var s = t.lossyScale;
            var cb = bc.bounds;
            sb.AppendLine("抽查 " + t.name + "：碰撞盒(世界AABB) " + cb.size.ToString("F2") + "  中心 " + cb.center.ToString("F2")
                + "  位置 " + t.position.ToString("F2"));
            break;
        }

        // ---- 旧装饰是否清干净 ----
        int oldPerim = 0;
        foreach (var t in Object.FindObjectsOfType<Transform>())
        {
            if (t == null) continue;
            string n = t.name;
            if (!(n.StartsWith("barrier") || n == "column")) continue;
            float d = Mathf.Max(Mathf.Abs(t.position.x), Mathf.Abs(t.position.z));
            if (d > 36f) oldPerim++;
        }
        int lawn = 0;
        foreach (var t in Object.FindObjectsOfType<Transform>()) if (t != null && t.name.StartsWith("LawnDeco")) lawn++;
        sb.AppendLine("旧边界装饰残留 = " + oldPerim + "（应为 0）   LawnDeco 残留 = " + lawn + "（应为 0）");

        var fb = GameObject.Find("FloorBase");
        string fbMat = "-";
        if (fb != null) { var r = fb.GetComponentInChildren<Renderer>(); if (r != null && r.sharedMaterial != null) fbMat = r.sharedMaterial.name; }
        sb.AppendLine("FloorBase 材质 = " + fbMat + "（应为 M_Void）");
        sb.AppendLine("雾 = " + RenderSettings.fog + "  " + RenderSettings.fogMode + "  " + RenderSettings.fogStartDistance.ToString("F0")
            + "→" + RenderSettings.fogEndDistance.ToString("F0") + "m  颜色 " + RenderSettings.fogColor);

        int bnd = 0;
        foreach (var t in Object.FindObjectsOfType<Transform>()) if (t != null && t.name.StartsWith("Boundary")) bnd++;
        sb.AppendLine("隐形边界 Boundary* = " + bnd + " 件");

        // ---- 渲染验收图（真场景，不改任何东西；只为"南墙根"临时挪玩家）----
        cam = Camera.main; player = GameObject.FindGameObjectWithTag("Player");
        if (cam != null && player != null)
        {
            camRotEuler = cam.transform.eulerAngles; camFov = cam.fieldOfView;
            camFar = cam.farClipPlane; camClear = cam.clearFlags; camBg = cam.backgroundColor;
            playerHome = player.transform.position;
            offset = cam.transform.position - playerHome;

            Shot(playerHome + offset, "真_1_玩家在中央");
            player.transform.position = new Vector3(0f, playerHome.y, SOUTH_LIMIT);
            Shot(new Vector3(0f, playerHome.y, SOUTH_LIMIT) + offset, "真_2_玩家在南墙根");
            player.transform.position = playerHome;

            Shot(new Vector3(0f, 3.2f, 33f), "真_4_贴北墙往外");
            var p = new Vector3(0f, 9f, 6f);
            Render(p, Quaternion.LookRotation(new Vector3(0f, 1.0f, 39.5f) - p), 50f, "真_5_场内看北墙");
            var q = new Vector3(24f, 7f, -33f);
            Render(q, Quaternion.LookRotation(new Vector3(0f, 0.9f, -39.6f) - q), 45f, "真_3_南墙根_侧视");
        }
        else sb.AppendLine("!! 缺 Camera.main 或 Player，跳过渲染");

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "wall_verify.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        // ★ 不 SaveScene
    }

    static void Shot(Vector3 camPos, string file) { Render(camPos, Quaternion.Euler(camRotEuler), camFov, file); }

    static void Render(Vector3 pos, Quaternion rot, float fov, string file)
    {
        var go = new GameObject("VerifyCam");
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
