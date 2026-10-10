// GUNBOND 布局工具：从 CSV 重建 / 导出 CSV
// 坐标约定：x,z = 道具 Transform 的位置（米）；高度 y 由工具自动贴到地砖面(TILE_TOP)
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.AI;

public static class P2_5_LayoutTool
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";
    const float TILE_TOP = 0.1875f;
    static readonly Vector2[] SPAWNS = { new Vector2(-20.5f, 12.5f), new Vector2(22.5f, 15f), new Vector2(0f, 32f) };

    static string Root { get { return Directory.GetParent(Application.dataPath).FullName; } }
    static string CsvPath { get { return Path.Combine(Root, "layout.csv"); } }

    // ---------------- 从 CSV 重建 ----------------
    [MenuItem("Tools/GUNBOND/布局 - 从 CSV 重建", false, 40)]
    public static void Build()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!File.Exists(CsvPath)) { Debug.LogError("[布局] 找不到 " + CsvPath); return; }

        var rows = new List<string[]>();
        var lines = File.ReadAllLines(CsvPath);
        for (int i = 0; i < lines.Length; i++)
        {
            var s = lines[i].Trim().TrimStart('\uFEFF');
            if (s.Length == 0 || s.StartsWith("#")) continue;
            var low = s.ToLowerInvariant();
            if (low.StartsWith("name,") || low.StartsWith("编号,") || low.StartsWith("idx,")) continue;
            var parts = SplitCsv(s);
            // 兼容「编号,name,x,z,rotY,scale,solid」：首列若是纯数字（编号），丢掉
            if (parts.Count >= 7) { int _ix; if (int.TryParse(parts[0].Trim(), out _ix)) parts.RemoveAt(0); }
            if (parts.Count < 6) { sb.AppendLine("  第" + (i + 1) + "行 列数不足, 跳过"); continue; }
            rows.Add(parts.ToArray());
        }
        sb.AppendLine("[布局] CSV 读到 " + rows.Count + " 件");

        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { Debug.LogError("[布局] 场景里没有 ENV_Dungeon"); return; }
        var old = env.transform.Find("Cover");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var cover = new GameObject("Cover");
        cover.transform.SetParent(env.transform, false);

        int ok = 0, solidN = 0; float maxH = 0f; string maxN = "-";
        var warn = new List<string>();
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            string nm = r[0].Trim();
            float x, z, ry, sc; int sol;
            if (!float.TryParse(r[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out x)
             || !float.TryParse(r[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out z)
             || !float.TryParse(r[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out ry)
             || !float.TryParse(r[4], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out sc)
             || !int.TryParse(r[5].Trim(), out sol))
            { warn.Add("  第" + (i + 2) + "行 数字格式不对: " + string.Join(",", r)); continue; }

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + nm + ".obj");
            if (asset == null) { warn.Add("  没有这个道具: " + nm); continue; }

            var inst = (GameObject)Object.Instantiate(asset, cover.transform);
            inst.name = nm;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            SetLayer0(inst);
            inst.transform.localScale = Vector3.one * Mathf.Max(0.05f, sc);
            inst.transform.rotation = Quaternion.Euler(0f, ry, 0f);
            inst.transform.position = new Vector3(x, 0f, z);
            var b = Union(inst);
            inst.transform.position += new Vector3(0f, TILE_TOP - b.min.y, 0f);
            if (sol != 0) { AddSolid(inst); solidN++; }
            ok++;

            var b2 = Union(inst);
            if (b2.max.y > maxH) { maxH = b2.max.y; maxN = nm; }
            if (Mathf.Abs(x) > 39f || Mathf.Abs(z) > 39f) warn.Add("  越界 " + nm + " (" + x.ToString("F1") + "," + z.ToString("F1") + ")");
            // 【P2.5-39】贴墙校验：实体件外缘离墙（-39.5）小于 3m 会把玩家夹在墙边（出界事件根因）
            if (sol != 0)
            {
                float half = Mathf.Max(b2.extents.x, b2.extents.z);
                float reach = Mathf.Max(Mathf.Abs(x) + half, Mathf.Abs(z) + half);
                if (reach > 36.5f)
                    warn.Add("  贴墙·会把玩家夹在墙边 " + nm + " 外缘到 " + reach.ToString("F1") + "m（要求 <= 36.5）");
            }
            if (sol != 0 && Mathf.Abs(x) < 14f && Mathf.Abs(z) < 14f) warn.Add("  实体件侵入中央空场 " + nm);
            foreach (var s in SPAWNS)
                if (Vector2.Distance(new Vector2(x, z), s) < 6f) warn.Add("  压刷怪点 " + nm + " (" + x.ToString("F1") + "," + z.ToString("F1") + ")");
        }

        sb.AppendLine("[布局] 建成 " + ok + " 件（实体 " + solidN + "）；最高件 " + maxN + " @ " + maxH.ToString("F2") + "m");
        if (warn.Count > 0) { sb.AppendLine("!! 告警 " + warn.Count + " 条："); foreach (var w in warn) sb.AppendLine(w); }
        else sb.AppendLine("[布局] 校验通过：无越界 / 中央空场干净 / 不压刷怪点");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("[布局] 场景已保存。可以按 ▶ 试玩了");
        File.WriteAllText(Path.Combine(Root, "layout_build_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
    }

    // ---------------- 导出当前场景为 CSV ----------------
    [MenuItem("Tools/GUNBOND/布局 - 导出 CSV", false, 41)]
    public static void Export()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { Debug.LogError("[布局] 没有 ENV_Dungeon"); return; }
        var cover = env.transform.Find("Cover");
        if (cover == null) { Debug.LogError("[布局] 没有 Cover"); return; }

        var rows = new List<string>();
        foreach (Transform c in cover)
        {
            bool solid = c.GetComponent<Collider>() != null;
            rows.Add(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0},{1:F2},{2:F2},{3:F0},{4:F2},{5}", c.name, c.position.x, c.position.z, c.eulerAngles.y, c.localScale.x, solid ? 1 : 0));
        }
        rows.Sort();
        for (int i = 0; i < rows.Count; i++) rows[i] = (i + 1) + "," + rows[i];

        var sb = new StringBuilder();
        AppendHeader(sb);
        foreach (var r in rows) sb.AppendLine(r);
        sb.AppendLine();
        sb.AppendLine("# ================= 可用道具名（复制到上面） =================");
        var names = new List<string>();
        foreach (var f in Directory.GetFiles(Art, "*.obj")) names.Add(Path.GetFileNameWithoutExtension(f));
        names.Sort();
        var line = new StringBuilder("#");
        foreach (var n in names)
        {
            if (n.StartsWith("wall_") || n.StartsWith("floor_foundation") || n.StartsWith("stairs")) continue;
            if (line.Length + n.Length > 112) { sb.AppendLine(line.ToString()); line = new StringBuilder("#"); }
            line.Append(' ').Append(n);
        }
        sb.AppendLine(line.ToString());
        File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[布局] 已导出 " + rows.Count + " 件 -> " + CsvPath);
    }

    static void AppendHeader(StringBuilder sb)
    {
        sb.AppendLine("# GUNBOND 场景布局  ——  只改数字，不要改列名/顺序");
        sb.AppendLine("#");
        sb.AppendLine("# 编号  = 点名图上的编号（工具自动生成，别手改；只改 x / z / rotY / scale / solid）");
        sb.AppendLine("# name  = 道具名（可用清单在文件末尾）");
        sb.AppendLine("# x, z  = 道具在地面上的位置（米）。场地 -40..40；中心空场 |x|<14 且 |z|<14 请留空");
        sb.AppendLine("#");
        sb.AppendLine("# ★ 出怪点（实体件必须离它们 6m 以上，否则敌人一出场就被卡住）:");
        for (int si = 0; si < SPAWNS.Length; si++)
            sb.AppendLine("#    出怪点" + (si + 1) + " = (" + SPAWNS[si].x.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + ", " + SPAWNS[si].y.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + ")   禁区 = 半径 6m");
        sb.AppendLine("# rotY  = 绕 Y 轴旋转（0..360）。建议用 15 / 37 / 323 这类，别用 0/90/180/270");
        sb.AppendLine("# scale = 统一缩放（1.00 = 原大小）");
        sb.AppendLine("# solid = 1 有碰撞（玩家要绕、敌人自动绕开） / 0 纯装饰（可穿过，只适合矮小件）");
        sb.AppendLine("# 高度 y 不用管：重建时工具会自动把每件贴到地砖面");
        sb.AppendLine("#");
        sb.AppendLine("# ---- 分隔线以下每行一个道具 ----");
        sb.AppendLine("编号,name,x,z,rotY,scale,solid");
    }

    static List<string> SplitCsv(string s)
    {
        var res = new List<string>(); var cur = new StringBuilder(); bool q = false;
        foreach (var ch in s)
        {
            if (ch == '"') { q = !q; continue; }
            if (ch == ',' && !q) { res.Add(cur.ToString()); cur.Length = 0; continue; }
            cur.Append(ch);
        }
        res.Add(cur.ToString());
        return res;
    }

    // 【P2.5-46】求「根局部空间」的**贴合**包围盒。
    // ★ 旧写法用 r.bounds（世界 AABB）的 8 个角点再 InverseTransformPoint 回局部 ——
    //   那是「世界 AABB 的 AABB」，旋转被算了两次 ⇒ 碰撞盒膨胀 (1 + sin 2·rotY) 倍，
    //   45° 时整整 2 倍边长 / 4 倍面积（实测 rubble_large 16.0x16.0 vs 可见 8.0x8.0）。
    //   正确做法：用渲染器自己的 localBounds，经「子→根」矩阵变换（把根的旋转/缩放抵消掉）。
    public static Bounds LocalBounds(GameObject w)
    {
        Bounds lb = default(Bounds); bool first = true;
        var toRoot = w.transform.worldToLocalMatrix;
        foreach (var r in w.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            Bounds mb = r.localBounds;
            var m = toRoot * r.transform.localToWorldMatrix;
            var cc = mb.center; var e = mb.extents;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 q = m.MultiplyPoint3x4(cc + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                        if (first) { lb = new Bounds(q, Vector3.zero); first = false; } else lb.Encapsulate(q);
                    }
        }
        if (first) lb = new Bounds(Vector3.zero, Vector3.one);
        lb.size = Vector3.Max(lb.size, new Vector3(0.02f, 0.02f, 0.02f));
        return lb;
    }

    static void AddSolid(GameObject w)
    {
        var lb = LocalBounds(w);
        var bc = w.AddComponent<BoxCollider>(); bc.center = lb.center; bc.size = lb.size;
        var ob = w.AddComponent<NavMeshObstacle>();
        ob.shape = NavMeshObstacleShape.Box; ob.center = lb.center; ob.size = lb.size; ob.carving = true;
    }

    static void SetLayer0(GameObject go) { go.layer = 0; foreach (Transform t in go.transform) SetLayer0(t.gameObject); }

    static Bounds Union(GameObject root)
    {
        bool first = true; Bounds b = default(Bounds);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
}