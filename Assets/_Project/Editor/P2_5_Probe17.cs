// P2.5-17 取证：地砖材质真值 + 真实顶面高度 + 变体件尺寸
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_Probe17
{
    const string Out = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\probe17_report.txt";
    const string Art = "Assets/_Project/Art/KayKit/Dungeon";

    [MenuItem("Tools/GUNBOND/P2.5-17 取证(地砖)", false, 61)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var sc = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        sb.AppendLine("== P2.5-17 地砖取证 ==");

        var env = GameObject.Find("ENV_Dungeon");
        var tiles = env != null ? env.transform.Find("Tiles") : null;
        if (tiles == null) { sb.AppendLine("!! 没有 Tiles"); Dump(sb); return; }

        sb.AppendLine("Tiles 子件数 = " + tiles.childCount);
        var hist = new Dictionary<string, int>();
        Bounds all = default; bool first = true;
        var matIds = new Dictionary<int, string>();
        var matCount = new Dictionary<string, int>();
        float topMost = float.MinValue, botMost = float.MaxValue;
        foreach (Transform c in tiles)
        {
            hist[c.name] = hist.ContainsKey(c.name) ? hist[c.name] + 1 : 1;
            foreach (var r in c.GetComponentsInChildren<Renderer>(true))
            {
                if (first) { all = r.bounds; first = false; } else all.Encapsulate(r.bounds);
                topMost = Mathf.Max(topMost, r.bounds.max.y);
                botMost = Mathf.Min(botMost, r.bounds.min.y);
                foreach (var m in r.sharedMaterials)
                    if (m != null)
                    {
                        if (!matIds.ContainsKey(m.GetInstanceID())) matIds[m.GetInstanceID()] = m.name;
                        var k = m.name + "#" + m.GetInstanceID();
                        matCount[k] = matCount.ContainsKey(k) ? matCount[k] + 1 : 1;
                    }
            }
        }
        foreach (var kv in hist) sb.AppendLine("  件 " + kv.Key + " x" + kv.Value);
        sb.AppendLine(string.Format("Tiles 整层 世界包围盒 y {0:F4} .. {1:F4}   x {2:F2}..{3:F2}  z {4:F2}..{5:F2}",
            botMost, topMost, all.min.x, all.max.x, all.min.z, all.max.z));
        sb.AppendLine("材质实例数 = " + matIds.Count);
        foreach (var kv in matCount) sb.AppendLine("    " + kv.Key + "  用于 " + kv.Value + " 个渲染器");
        foreach (var kv in matIds)
        {
            var m = EditorUtility.InstanceIDToObject(kv.Key) as Material;
            if (m == null) continue;
            sb.AppendLine(string.Format("  材质 '{0}'  shader={1}  color={2}  tex={3}  path={4}",
                m.name, m.shader.name,
                m.HasProperty("_Color") ? m.GetColor("_Color").ToString() : "-",
                m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null ? m.GetTexture("_MainTex").name : "-",
                AssetDatabase.GetAssetPath(m)));
        }

        // 单块地砖细节
        if (tiles.childCount > 0)
        {
            var c0 = tiles.GetChild(0);
            var r0 = c0.GetComponentInChildren<Renderer>();
            sb.AppendLine(string.Format("样本 '{0}' pos={1} scale={2}", c0.name, c0.localPosition, c0.localScale));
            if (r0 != null) sb.AppendLine(string.Format("  renderer '{0}' 世界 y {1:F4}..{2:F4}  材质 {3}",
                r0.name, r0.bounds.min.y, r0.bounds.max.y, r0.sharedMaterial != null ? r0.sharedMaterial.name : "-"));
            var mf = c0.GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                var mb = mf.sharedMesh.bounds;
                sb.AppendLine(string.Format("  mesh '{0}' 本地包围盒 size={1} center={2}", mf.sharedMesh.name, mb.size, mb.center));
            }
        }

        // 地板/变体件原始尺寸（scale=1）
        sb.AppendLine("---- 地板件原始尺寸（scale 1）----");
        string[] fs = { "floor_tile_large", "floor_dirt_large", "floor_dirt_large_rocky", "floor_wood_large",
            "floor_wood_large_dark", "floor_tile_large_rocks", "floor_tile_small", "floor_tile_small_broken_A",
            "floor_tile_small_broken_B", "floor_tile_small_corner", "floor_tile_small_decorated",
            "floor_dirt_small_A", "floor_dirt_small_B", "floor_dirt_small_C", "floor_dirt_small_D",
            "floor_dirt_small_corner", "floor_wood_small", "floor_wood_small_dark", "floor_tile_grate",
            "floor_tile_big_grate", "floor_foundation_allsides" };
        foreach (var n in fs)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/" + n + ".obj");
            if (src == null) { sb.AppendLine("  " + n + " : 缺"); continue; }
            var inst = (GameObject)Object.Instantiate(src);
            var b = Union(inst);
            sb.AppendLine(string.Format("  {0,-28} x={1:F3} y={2:F3} z={3:F3}  底={4:F3} 顶={5:F3}", n, b.size.x, b.size.y, b.size.z, b.min.y, b.max.y));
            Object.DestroyImmediate(inst);
        }

        // 玩家 / 相机真值
        var cam = Camera.main;
        if (cam != null)
        {
            sb.AppendLine(string.Format("Main Camera pos={0} rot={1} fov={2:F1}", cam.transform.position, cam.transform.eulerAngles, cam.fieldOfView));
        }
        var pm = GameObject.FindGameObjectWithTag("Player");
        if (pm != null) sb.AppendLine("Player '" + pm.name + "' pos=" + pm.transform.position);

        Dump(sb);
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
    static void Dump(StringBuilder sb)
    {
        File.WriteAllText(Out, sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[P2.5-17] PROBE DONE");
    }
}