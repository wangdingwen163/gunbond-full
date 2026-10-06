// P2.5-19 精细诊断：层/相机裁剪/屏幕投影/遗留渲染器
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_Diag19
{
    const string Out = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\diag19_report.txt";

    [MenuItem("Tools/GUNBOND/P2.5-19 精细诊断", false, 63)]
    public static void Run()
    {
        var sb = new StringBuilder();
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        sb.AppendLine("== P2.5-19 精细诊断 ==");
        var cam = Camera.main;
        sb.AppendLine("Camera cullingMask = " + cam.cullingMask + " (bit0=" + ((cam.cullingMask & 1) != 0) + ")  pos=" + cam.transform.position);

        // 1) 全部坏材质渲染器：层 + 相机是否渲染该层 + 屏幕位置
        sb.AppendLine("");
        sb.AppendLine("---- 材质为 null 的渲染器 ----");
        foreach (var r in Object.FindObjectsOfType<Renderer>(true))
        {
            var ms = r.sharedMaterials;
            bool bad = ms == null || ms.Length == 0;
            if (!bad) foreach (var m in ms) if (m == null) { bad = true; break; }
            if (!bad) continue;
            int layer = r.gameObject.layer;
            bool vis = (cam.cullingMask & (1 << layer)) != 0;
            var c = r.bounds.center; var sp = cam.WorldToScreenPoint(c);
            sb.AppendLine(string.Format("  {0,-46} layer={1} 相机渲染={2} renderer.enabled={3} 屏幕=({4:F0},{5:F0},z{6:F1})",
                Path1(r.transform), layer, vis, r.enabled, sp.x, sp.y, sp.z));
        }

        // 2) 枪
        sb.AppendLine("");
        sb.AppendLine("---- 枪 ----");
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
            if (t.name.Contains("Rifle") || t.name == "Gun")
            {
                sb.AppendLine("  " + Path1(t) + "  layer=" + t.gameObject.layer + " active=" + t.gameObject.activeInHierarchy);
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    var b = r.bounds;
                    var sp = cam.WorldToScreenPoint(b.center);
                    sb.AppendLine(string.Format("      {0} enabled={1} 世界中心=({2:F2},{3:F2},{4:F2}) 尺寸=({5:F2},{6:F2},{7:F2}) 屏幕=({8:F0},{9:F0},z{10:F1})",
                        r.GetType().Name, r.enabled, b.center.x, b.center.y, b.center.z, b.size.x, b.size.y, b.size.z, sp.x, sp.y, sp.z));
                }
                // 父链
                var p = t.parent; int gg = 0;
                while (p != null && gg < 14) { sb.AppendLine("        父 " + p.name + "  world=" + p.position.ToString("F2")); p = p.parent; gg++; }
            }

        // 3) 玩家：整体屏幕范围 + 角色身体 vs 枪 的遮挡关系
        sb.AppendLine("");
        sb.AppendLine("---- 玩家可见性 ----");
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null)
        {
            foreach (var r in pl.GetComponentsInChildren<Renderer>(true))
            {
                var b = r.bounds;
                var sp = cam.WorldToScreenPoint(b.center);
                var ms = r.sharedMaterials;
                string mn = ""; if (ms != null) foreach (var m in ms) mn += (m == null ? "<null>" : m.name) + ",";
                sb.AppendLine(string.Format("  {0,-58} layer={1} en={2} z中心={3:F2} y {4:F2}..{5:F2} 屏幕z={6:F1} mats={7}",
                    Path1(r.transform), r.gameObject.layer, r.enabled, b.center.z, b.min.y, b.max.y, sp.z, mn));
            }
        }

        // 4) 大怪 prefab：哪些渲染器开着
        sb.AppendLine("");
        sb.AppendLine("---- Enemy_Big_SkeletonGolem 渲染器开关 ----");
        var gp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Big_SkeletonGolem.prefab");
        if (gp != null)
            foreach (var r in gp.GetComponentsInChildren<Renderer>(true))
                sb.AppendLine(string.Format("  {0,-56} renderer.enabled={1} 所在物体active={2}",
                    Path1(r.transform), r.enabled, r.gameObject.activeInHierarchy));
        sb.AppendLine("");
        sb.AppendLine("---- 另两个敌人 prefab 是否也带 Hellephant/Zombear/Zombunny ----");
        foreach (var f in new[] { "Enemy_Tank_SkeletonWarrior", "Enemy_Fast_SkeletonMinion", "Enemy_Bear_Kenney", "Enemy_Tank_SkeletonMage", "Enemy_Tank_Necromancer", "Enemy_Fast_SkeletonRogue" })
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/" + f + ".prefab");
            if (p == null) { sb.AppendLine("  " + f + " : 缺"); continue; }
            var names = new List<string>();
            foreach (var r in p.GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("Hellephant") || r.name.Contains("Zombear") || r.name.Contains("Zombunny"))
                    names.Add(r.name + "(en=" + r.enabled + ",active=" + r.gameObject.activeInHierarchy + ")");
            sb.AppendLine("  " + f + " : " + (names.Count == 0 ? "无旧素材渲染器 ✅" : string.Join(" | ", names)));
        }

        File.WriteAllText(Out, sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[P2.5-19] DONE");
    }
    static string Path1(Transform t)
    { string s = t.name; int g = 0; while (t.parent != null && g < 20) { t = t.parent; s = t.name + "/" + s; g++; } return s; }
}