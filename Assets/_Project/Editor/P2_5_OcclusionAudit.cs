// P2.5-44 遮挡审计（只读）：量每个布局件的真实世界 AABB，估算俯视相机下挡掉多少地面
// ★ 本工具只读取，绝不 SaveScene
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_OcclusionAudit
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    class Item
    {
        public string name; public Vector3 pos;
        public float dx, dy, dz; public float footprint, hidden, band;
        public int renderers; public float dist2spawn;
    }

    [MenuItem("Tools/GUNBOND/布局-遮挡审计(只读)", false, 47)]
    public static void Audit()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);   // 不保存

        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-44 布局遮挡审计（只读）==");

        // ---- 相机俯角 ----
        float pitch = 60f;
        var cam = Camera.main;
        if (cam != null)
        {
            pitch = cam.transform.eulerAngles.x;
            if (pitch > 180f) pitch -= 360f;
            pitch = Mathf.Abs(pitch);
            sb.AppendLine("主相机: " + cam.gameObject.name + "  位置 " + cam.transform.position.ToString("F2")
                + "  欧拉 " + cam.transform.eulerAngles.ToString("F1") + "  俯角 = " + pitch.ToString("F1") + " 度");
        }
        else sb.AppendLine("!! 没找到 Camera.main");

        // ---- 玩家尺寸 ----
        float ph = 0f;
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null)
        {
            var b = Union(pl);
            ph = b.size.y;
            sb.AppendLine("玩家: " + pl.name + "  世界包围盒 size = " + b.size.ToString("F2") + "  中心 " + b.center.ToString("F2"));
        }
        else sb.AppendLine("!! 没找到 Player");

        // ---- 布局件 ----
        var env = GameObject.Find("ENV_Dungeon");
        Transform cover = env != null ? env.transform.Find("Cover") : null;
        var list = new List<Item>();
        if (cover == null) sb.AppendLine("!! 没找到 ENV_Dungeon/Cover");
        else
        {
            foreach (Transform c in cover)
            {
                var b = Union(c.gameObject);
                var it = new Item();
                it.name = c.name;
                it.pos = b.center;
                it.dx = b.size.x; it.dy = b.size.y; it.dz = b.size.z;
                it.footprint = b.size.x * b.size.z;
                it.renderers = c.GetComponentsInChildren<Renderer>(true).Length;
                float t = Mathf.Tan(Mathf.Max(5f, pitch) * Mathf.Deg2Rad);
                it.band = b.size.y / t;                                  // 身后被挡的地面条带长度
                it.hidden = it.footprint + Mathf.Max(b.size.x, b.size.z) * it.band;
                float d1 = Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(-20.5f, 12.5f));
                float d2 = Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(22.5f, 15f));
                float d3 = Vector2.Distance(new Vector2(b.center.x, b.center.z), new Vector2(0f, 32f));
                it.dist2spawn = Mathf.Min(d1, Mathf.Min(d2, d3));
                list.Add(it);
            }
        }

        list.Sort((a, b) => b.hidden.CompareTo(a.hidden));

        // 中位数
        var hid = new List<float>();
        foreach (var it in list) hid.Add(it.hidden);
        hid.Sort();
        float med = hid.Count > 0 ? hid[hid.Count / 2] : 0f;

        sb.AppendLine();
        sb.AppendLine("件数 = " + list.Count + "   遮挡面积中位数 = " + med.ToString("F1") + " m²   玩家高 = " + ph.ToString("F2") + " m");
        sb.AppendLine();
        sb.AppendLine("遮挡面积(估) | 倍数vs中位 | 占地面 | 高 | 高/玩家 | 长×宽 | 位置(x,z) | 离最近出怪点 | 名字");
        foreach (var it in list)
        {
            sb.AppendLine(string.Format(
                "{0,7:F1} m² | {1,5:F2}x | {2,5:F1} m² | {3,4:F2} m | {4,4:F2} | {5:F1}x{6:F1} | ({7:F1},{8:F1}) | {9,5:F1} m | {10}",
                it.hidden, med > 0 ? it.hidden / med : 0f, it.footprint, it.dy,
                ph > 0 ? it.dy / ph : 0f, it.dx, it.dz, it.pos.x, it.pos.z, it.dist2spawn, it.name));
        }

        // 贴地网格：谁的身后条带最长
        sb.AppendLine();
        sb.AppendLine("---- 按「身后遮挡条带」排序（相机背面的地面被挡长度）----");
        var list2 = new List<Item>(list);
        list2.Sort((a, b) => b.band.CompareTo(a.band));
        foreach (var it in list2)
            sb.AppendLine(string.Format("  条带 {0,5:F2} m | 高 {1,4:F2} m | {2}", it.band, it.dy, it.name));

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "occlusion_audit.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-44] 遮挡审计完成\n" + sb.ToString());
        // ★ 绝不 SaveScene
    }

    static Bounds Union(GameObject root)
    {
        bool first = true;
        Bounds b = new Bounds(root.transform.position, Vector3.one);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }
}
