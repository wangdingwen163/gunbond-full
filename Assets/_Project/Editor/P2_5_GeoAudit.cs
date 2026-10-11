// P2.5-56 边界几何审计（只读 · 不保存场景）+ 现状实拍
// 目的：查清「墙外」到底有哪些几何体、FloorBase 铺到多远、材质/雾/相机真值
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_GeoAudit
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string P2Dir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5";

    static Camera cam; static Vector3 offset, camRotEuler; static float camFov, camFar;
    static CameraClearFlags camClear; static Color camBg; static GameObject player;

    [MenuItem("Tools/GUNBOND/边界-几何审计(只读)", false, 58)]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }

        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-56 边界几何审计（只读）==");

        cam = Camera.main;
        player = GameObject.FindGameObjectWithTag("Player");
        if (cam != null)
        {
            camFov = cam.fieldOfView; camFar = cam.farClipPlane; camClear = cam.clearFlags; camBg = cam.backgroundColor;
            camRotEuler = cam.transform.eulerAngles;
            if (player != null) offset = cam.transform.position - player.transform.position;
            sb.AppendLine("[相机] pos=" + cam.transform.position.ToString("F2") + " euler=" + camRotEuler.ToString("F1")
                + " fov=" + camFov.ToString("F0") + " far=" + camFar.ToString("F0") + " clear=" + camClear + " bg=" + camBg);
            if (player != null)
                sb.AppendLine("[玩家] pos=" + player.transform.position.ToString("F2") + "  相机偏移=" + offset.ToString("F2")
                    + "   遮挡带系数=" + (Mathf.Abs(offset.z) / Mathf.Max(0.01f, offset.y)).ToString("F3"));
        }

        sb.AppendLine("[雾] on=" + RenderSettings.fog + " mode=" + RenderSettings.fogMode + " color=" + RenderSettings.fogColor
            + " start=" + RenderSettings.fogStartDistance.ToString("F1") + " end=" + RenderSettings.fogEndDistance.ToString("F1"));
        sb.AppendLine("[环境] ambientMode=" + RenderSettings.ambientMode + " ambientLight=" + RenderSettings.ambientLight
            + " skybox=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")
            + " ambientIntensity=" + RenderSettings.ambientIntensity.ToString("F2"));
        var sun = Object.FindObjectOfType<Light>();
        if (sun != null) sb.AppendLine("[主光] " + sun.name + " type=" + sun.type + " euler=" + sun.transform.eulerAngles.ToString("F1")
            + " color=" + sun.color + " intensity=" + sun.intensity.ToString("F2") + " shadows=" + sun.shadows);
        sb.AppendLine();

        // ---- 大件（体积排序）----
        sb.AppendLine("---- 大件（renderer 组合包围盒体积 top 30）----");
        var all = new List<Renderer>();
        foreach (var r in Object.FindObjectsOfType<Renderer>()) { if (r == null || r is ParticleSystemRenderer) continue; all.Add(r); }
        all.Sort((a, b) => (b.bounds.size.x * b.bounds.size.y * b.bounds.size.z).CompareTo(a.bounds.size.x * a.bounds.size.y * a.bounds.size.z));
        int lim = Mathf.Min(30, all.Count);
        for (int i = 0; i < lim; i++)
        {
            var r = all[i]; var b = r.bounds;
            sb.AppendLine(("  " + i + "  " + RootName(r.transform)).PadRight(46)
                + " size=" + b.size.ToString("F2") + "  center=" + b.center.ToString("F2")
                + "  y=" + b.min.y.ToString("F2") + "~" + b.max.y.ToString("F2")
                + "  mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null"));
        }
        sb.AppendLine();

        // ---- 关键命名对象 ----
        sb.AppendLine("---- 关键命名对象 ----");
        foreach (var nm in new string[] { "FloorBase", "WallRing", "VoidDirtRing", "LawnDeco", "Boundary", "Boundary_N", "Boundary_S", "Boundary_E", "Boundary_W", "Ground", "Floor", "Tiles" })
        {
            var g = GameObject.Find(nm);
            if (g == null) { sb.AppendLine("  " + nm + " : 不存在"); continue; }
            var b = Bounds(g);
            sb.AppendLine("  " + nm + " : active=" + g.activeSelf + " pos=" + g.transform.position.ToString("F2")
                + " children=" + g.transform.childCount + " bounds size=" + b.size.ToString("F2") + " center=" + b.center.ToString("F2")
                + " y=" + b.min.y.ToString("F2") + "~" + b.max.y.ToString("F2"));
            foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                sb.AppendLine("       · " + r.name + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null") + " enabled=" + r.enabled);
        }
        sb.AppendLine();

        // ---- 逐前缀计数 + 外扩范围 ----
        sb.AppendLine("---- 命名前缀统计（|coord| > 41 视为墙外）----");
        var pref = new Dictionary<string, int[]>();  // name -> [total, outside, minY*100, maxY*100]
        foreach (var r in all)
        {
            string rn = RootName(r.transform);
            string key = rn.Split('_')[0];
            if (!pref.ContainsKey(key)) pref[key] = new int[4] { 0, 0, 999999, -999999 };
            var a = pref[key]; a[0]++;
            float d = Mathf.Max(Mathf.Abs(r.bounds.center.x), Mathf.Abs(r.bounds.center.z));
            if (d > 41f) a[1]++;
            a[2] = Mathf.Min(a[2], Mathf.RoundToInt(r.bounds.min.y * 100));
            a[3] = Mathf.Max(a[3], Mathf.RoundToInt(r.bounds.max.y * 100));
        }
        var keys = new List<string>(pref.Keys); keys.Sort();
        foreach (var k in keys)
        {
            var a = pref[k];
            sb.AppendLine("  " + k.PadRight(28) + " 数量=" + a[0].ToString().PadLeft(5) + "  墙外=" + a[1].ToString().PadLeft(5)
                + "  y范围=" + (a[2] / 100f).ToString("F2") + "~" + (a[3] / 100f).ToString("F2"));
        }
        sb.AppendLine();

        // ---- 墙外（|coord|>41）所有件明细（最多 60 条）----
        sb.AppendLine("---- 墙外几何（|center| > 41，最多 60 条）----");
        var outList = new List<Renderer>();
        foreach (var r in all) if (Mathf.Max(Mathf.Abs(r.bounds.center.x), Mathf.Abs(r.bounds.center.z)) > 41f) outList.Add(r);
        sb.AppendLine("  墙外件总数 = " + outList.Count);
        int lim2 = Mathf.Min(60, outList.Count);
        for (int i = 0; i < lim2; i++)
        {
            var r = outList[i]; var b = r.bounds;
            sb.AppendLine("   " + (i + "").PadLeft(3) + " " + RootName(r.transform).PadRight(30)
                + " size=" + b.size.ToString("F2") + " center=" + b.center.ToString("F2") + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null"));
        }

        Directory.CreateDirectory(P2Dir);
        File.WriteAllText(Path.Combine(P2Dir, "geo_audit.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[GeoAudit]\n" + sb.ToString());

        // ---- 现状实拍（真实游戏相机）----
        if (cam != null && player != null)
        {
            Directory.CreateDirectory(OutDir);
            var home = player.transform.position;
            player.transform.position = home;
            Render(home + offset, camRotEuler, camFov, "geo_00_现状_玩家在中央");
            player.transform.position = new Vector3(0f, home.y, -38.6f);
            Render(new Vector3(0f, home.y, -38.6f) + offset, camRotEuler, camFov, "geo_00_现状_玩家在南墙根");
            player.transform.position = home;
        }
        // ★ 不 SaveScene
    }

    static string RootName(Transform t)
    {
        if (t == null) return "?";
        while (t.parent != null) t = t.parent;
        return t.name;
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

    static void Render(Vector3 pos, Vector3 euler, float fov, string file)
    {
        var go = new GameObject("GeoCam");
        var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = Quaternion.Euler(euler); c.fieldOfView = fov;
        c.clearFlags = camClear; c.backgroundColor = camBg;
        c.nearClipPlane = 0.05f; c.farClipPlane = Mathf.Max(camFar, 150f);
        c.cullingMask = -1; c.allowHDR = false;
        int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(go);
    }
}
