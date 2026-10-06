// P2.5-16 取证探针：为「布局重做 / 地面深色化 / 掉落物放大」取真值
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_Probe16
{
    const string Out = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\probe16_report.txt";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";

    [MenuItem("Tools/GUNBOND/P2.5-16 取证探针", false, 60)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var sc = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        sb.AppendLine("== P2.5-16 取证探针 ==");

        // ---------- 1) 地砖层真值 ----------
        var env = GameObject.Find("ENV_Dungeon");
        var floors = new List<Renderer>();
        if (env != null)
            foreach (var r in env.GetComponentsInChildren<Renderer>(true))
                if (r.name.ToLower().Contains("floor")) floors.Add(r);
        sb.AppendLine("地砖渲染器数 = " + floors.Count);
        float fMin = float.MaxValue, fMax = float.MinValue;
        var mats = new Dictionary<string, int>();
        foreach (var r in floors)
        {
            fMin = Mathf.Min(fMin, r.bounds.max.y);
            fMax = Mathf.Max(fMax, r.bounds.max.y);
            foreach (var m in r.sharedMaterials)
                if (m != null) { var k = m.name; mats[k] = mats.ContainsKey(k) ? mats[k] + 1 : 1; }
        }
        sb.AppendLine(string.Format("地砖顶面 Y : min={0:F4}  max={1:F4}", fMin, fMax));
        foreach (var kv in mats) sb.AppendLine("   材质 " + kv.Key + "  x" + kv.Value);
        var probe = floors.Count > 0 ? floors[0] : null;
        if (probe != null)
        {
            var m0 = probe.sharedMaterials.Length > 0 ? probe.sharedMaterials[0] : null;
            if (m0 != null)
            {
                sb.AppendLine("  样本材质 " + m0.name + " shader=" + m0.shader.name
                    + " color=" + (m0.HasProperty("_Color") ? m0.GetColor("_Color").ToString() : "-")
                    + " tex=" + (m0.HasProperty("_MainTex") && m0.GetTexture("_MainTex") != null ? m0.GetTexture("_MainTex").name : "-"));
                var path = AssetDatabase.GetAssetPath(m0);
                sb.AppendLine("  材质资产路径 = " + path);
            }
            sb.AppendLine(string.Format("  样本 '{0}' localPos={1} localScale={2} worldBounds y {3:F3}..{4:F3}",
                probe.name, probe.transform.localPosition, probe.transform.localScale,
                probe.bounds.min.y, probe.bounds.max.y));
        }

        // ---------- 2) 物理地面 ----------
        foreach (var nm in new[] { "FloorBase", "ground" })
        {
            var g = GameObject.Find(nm);
            if (g != null)
            {
                string s = "  " + nm + " pos=" + g.transform.position + " scale=" + g.transform.localScale;
                var col = g.GetComponent<Collider>();
                if (col != null) s += string.Format("  collider top y={0:F3}", col.bounds.max.y);
                sb.AppendLine(s);
            }
        }

        // ---------- 3) 刷怪点 ----------
        sb.AppendLine("---- 刷怪点 ----");
        var spawners = Object.FindObjectsOfType<EnemySpawner>(true);
        sb.AppendLine("EnemySpawner 数量 = " + spawners.Length);
        var spawnPts = new List<Vector3>();
        foreach (var sp in spawners)
        {
            if (sp.point == null) { sb.AppendLine("  " + sp.gameObject.name + " -> point=null"); continue; }
            spawnPts.Add(sp.point.transform.position);
            sb.AppendLine(string.Format("  {0} -> point '{1}' pos={2}  敌={3}", sp.gameObject.name, sp.point.name, sp.point.transform.position, sp.enemy != null ? sp.enemy.name : "-"));
        }

        // ---------- 4) 当前场内件（Inside / Scatter）----------
        var rail = env != null ? env.transform.Find("Railing") : null;
        if (rail != null)
        {
            foreach (var grp in new[] { "Inside", "Scatter" })
            {
                var t = rail.Find(grp);
                if (t == null) { sb.AppendLine("  " + grp + " : 不存在"); continue; }
                sb.AppendLine("  " + grp + " 子件数 = " + t.childCount);
                float lo = float.MaxValue, hi = float.MinValue;
                int buried = 0, near = 0;
                foreach (Transform c in t)
                {
                    var bs = Union(c.gameObject);
                    lo = Mathf.Min(lo, bs.max.y); hi = Mathf.Max(hi, bs.max.y);
                    if (bs.max.y < 0.105f) buried++;
                    if (Mathf.Abs(bs.max.y - 0.105f) < 0.02f) near++;
                }
                sb.AppendLine(string.Format("    顶面 Y {0:F3}..{1:F3}  | 完全埋入地砖(<0.105) {2} 件 | 与地砖共面(±0.02) {3} 件", lo, hi, buried, near));
            }
        }

        // ---------- 5) 候选道具原始尺寸（scale=1 时）----------
        sb.AppendLine("---- 候选道具原始尺寸（1.0 缩放）----");
        string[] cand = { "rubble_large","rubble_half","spikes","crates_stacked","box_stacked","box_large","box_small",
            "barrel_large","barrel_small","barrel_small_stack","keg","chest","chest_gold","table_long","table_medium",
            "table_small","shelf_large","shelf_small","trunk_medium_A","trunk_small_A","stool","coin_stack_small",
            "coin_stack_medium","sword_shield_gold","sword_shield","torch_lit","candle_triple","pillar","column",
            "bed_floor","bed_frame","plate_stack","key","stairs_wood" };
        foreach (var n in cand)
        {
            var p = Art + "/" + n + ".obj";
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (src == null) { sb.AppendLine("  " + n + " : 缺"); continue; }
            var inst = (GameObject)Object.Instantiate(src);
            var b = Union(inst);
            sb.AppendLine(string.Format("  {0,-22} 尺寸 x={1:F2} y={2:F2} z={3:F2}   (底 {4:F3})", n, b.size.x, b.size.y, b.size.z, b.min.y));
            Object.DestroyImmediate(inst);
        }

        // ---------- 6) 掉落物现状 ----------
        sb.AppendLine("---- 掉落物 ----");
        var dp = "Assets/_Project/Prefabs/Pickups/Drop_Material.prefab";
        var dgo = AssetDatabase.LoadAssetAtPath<GameObject>(dp);
        if (dgo != null)
        {
            foreach (var r in dgo.GetComponentsInChildren<Renderer>(true))
                sb.AppendLine(string.Format("  renderer '{0}' scale={1} 世界尺寸(实例化后) 见下", r.name, r.transform.lossyScale));
            var inst2 = (GameObject)Object.Instantiate(dgo);
            var bb = Union(inst2);
            sb.AppendLine(string.Format("  实例化后包围盒 = {0:F3} x {1:F3} x {2:F3}", bb.size.x, bb.size.y, bb.size.z));
            foreach (var c in inst2.GetComponentsInChildren<Component>(true))
                sb.AppendLine("    组件 " + c.GetType().Name);
            Object.DestroyImmediate(inst2);
        }
        else sb.AppendLine("  !! 找不到 " + dp);

        File.WriteAllText(Out, sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[P2.5-16] PROBE DONE");
    }

    static Bounds Union(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
}