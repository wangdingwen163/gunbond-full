// P2.5-40 布局「点名图」：编号一律从 layout.csv 读（不再用 1..N 顺序号）
using System.Collections.Generic; using System.Globalization; using System.IO; using System.Text;
using UnityEditor; using UnityEngine;

public static class P2_5_NameTag
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const float CAM_Y = 70f; const float ORTHO = 44f; const int W = 2400, H = 2400;

    [MenuItem("Tools/GUNBOND/布局 - 点名图", false, 43)]
    public static void Run()
    {
        P2_5_LayoutTool.Build();
        try { var ls = Lightmapping.lightingSettings; if (ls != null) ls.autoGenerate = false; } catch {}
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch {}

        Directory.CreateDirectory(OutDir);
        string root = Directory.GetParent(Application.dataPath).FullName;
        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { Debug.LogError("[tag] 没有 ENV_Dungeon"); EditorApplication.Exit(1); return; }
        var cover = env.transform.Find("Cover");
        if (cover == null) { Debug.LogError("[tag] 没有 Cover"); EditorApplication.Exit(1); return; }

        // ★ 编号表：从 layout.csv 按名字取（同一个名字出现多次就按顺序取）
        var numByName = new Dictionary<string, Queue<int>>();
        foreach (var line in File.ReadAllLines(Path.Combine(root, "layout.csv")))
        {
            var s = line.Trim();
            if (s.Length == 0 || s.StartsWith("#")) continue;
            var p = s.Split(',');
            int no;
            if (p.Length < 7 || !int.TryParse(p[0].Trim(), out no)) continue;
            string key = p[1].Trim();
            if (!numByName.ContainsKey(key)) numByName[key] = new Queue<int>();
            numByName[key].Enqueue(no);
        }

        var items = new List<Transform>();
        foreach (Transform c in cover) items.Add(c);
        Debug.Log("[tag] Cover 子件 = " + items.Count + "  csv 编号条目 = " + numByName.Count);

        Shot(new Vector3(0f, CAM_Y, 0f), Quaternion.Euler(90f, 0f, 0f), 60f, ORTHO, true, W, H, "nametag_base.png");
        var mc = GameObject.Find("Main Camera");
        if (mc != null && mc.GetComponent<Camera>() != null)
        {
            var c = mc.GetComponent<Camera>();
            Shot(c.transform.position, c.transform.rotation, c.fieldOfView, 0f, false, 1600, 900, "nametag_game.png");
        }
        var p3 = new Vector3(0f, 40f, -54f);
        Shot(p3, Quaternion.LookRotation(new Vector3(0f, 0f, 0f) - p3), 55f, 0f, false, 1600, 900, "nametag_iso.png");

        var rows = new List<string>();
        foreach (var t in items)
        {
            int shown = -1;
            Queue<int> q;
            if (numByName.TryGetValue(t.name, out q) && q.Count > 0) shown = q.Dequeue();
            else Debug.LogError("[tag] 名字在 layout.csv 里找不到: " + t.name);

            bool solid = t.GetComponent<Collider>() != null;
            Bounds b = default(Bounds); bool first = true;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            }
            if (first) b = new Bounds(t.position, Vector3.one);
            rows.Add(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2:F2},{3:F2},{4:F0},{5:F2},{6},{7:F2},{8:F2},{9:F2}",
                shown, t.name, t.position.x, t.position.z, t.eulerAngles.y, t.localScale.x,
                solid ? 1 : 0, b.size.x, b.size.y, b.size.z));
            if (b.size.y > 6f) Debug.LogWarning("[tag] 体型告警: " + t.name + " 高=" + b.size.y.ToString("F1") + "m");
        }
        rows.Sort(delegate (string a, string b) {
            int ia = int.Parse(a.Substring(0, a.IndexOf(',')));
            int ib = int.Parse(b.Substring(0, b.IndexOf(',')));
            return ia.CompareTo(ib);
        });

        var sb = new StringBuilder();
        sb.AppendLine("# idx = layout.csv 第一列的编号（同一套）");
        sb.AppendLine("# 相机: ortho pos=(0,70,0) size=" + ORTHO.ToString("F1", CultureInfo.InvariantCulture) + " 图 " + W + "x" + H);
        sb.AppendLine("idx,name,worldX,worldZ,rotY,scale,solid,sizeX,sizeY,sizeZ");
        foreach (var r in rows) sb.AppendLine(r);
        File.WriteAllText(Path.Combine(OutDir, "nametag.csv"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[tag] DONE 行数=" + rows.Count);
        EditorApplication.Exit(0);
    }

    static void Shot(Vector3 pos, Quaternion rot, float fov, float ortho, bool isOrtho, int w, int h, string file)
    {
        var go = new GameObject("TAG_CAM"); var cam = go.AddComponent<Camera>();
        cam.orthographic = isOrtho; cam.orthographicSize = ortho; cam.fieldOfView = fov;
        cam.transform.position = pos; cam.transform.rotation = rot;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.11f, 0.13f, 1f);
        cam.cullingMask = -1; cam.nearClipPlane = 0.1f; cam.farClipPlane = 400f;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(go);
        Debug.Log("[tag] " + file);
    }
}
