// P2.5-18 诊断：丢材质（紫屏）/ 枪隐身 / 玩家陷地
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_Diag18
{
    const string Out = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\diag18_report.txt";

    [MenuItem("Tools/GUNBOND/P2.5-18 诊断", false, 62)]
    public static void Run()
    {
        var sb = new StringBuilder();
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        sb.AppendLine("== P2.5-18 诊断报告 ==");

        // ---------- 1) 全场景：null 材质 / null 网格 ----------
        var badMat = new List<string>(); var badMesh = new List<string>();
        int rend = 0;
        foreach (var r in Object.FindObjectsOfType<Renderer>(true))
        {
            rend++;
            var go = r.gameObject;
            string path = Path1(r.transform);
            Mesh m = null;
            if (r is MeshRenderer) { var mf = r.GetComponent<MeshFilter>(); m = mf != null ? mf.sharedMesh : null; }
            else if (r is SkinnedMeshRenderer sm) m = sm.sharedMesh;
            else m = null;
            if (m == null && !(r is ParticleSystemRenderer) && !(r is TrailRenderer) && !(r is LineRenderer))
                badMesh.Add(path + "  [" + r.GetType().Name + "]");
            var ms = r.sharedMaterials;
            bool bad = (ms == null || ms.Length == 0);
            if (!bad) foreach (var mm in ms) if (mm == null) { bad = true; break; }
            if (bad) badMat.Add(path + "  [" + r.GetType().Name + "]  count=" + (ms == null ? -1 : ms.Length) + "  active=" + go.activeInHierarchy);
        }
        sb.AppendLine("场景渲染器总数 = " + rend);
        sb.AppendLine("---- 材质为空/缺失（= 紫屏） 共 " + badMat.Count + " ----");
        foreach (var s in badMat) sb.AppendLine("  X " + s);
        sb.AppendLine("---- 网格为空（= 隐形） 共 " + badMesh.Count + " ----");
        foreach (var s in badMesh) sb.AppendLine("  X " + s);

        // ---------- 2) 玩家 & 枪 ----------
        sb.AppendLine("");
        sb.AppendLine("---- 玩家层级 ----");
        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl == null) sb.AppendLine("  !! 找不到 tag=Player");
        else
        {
            sb.AppendLine("  Player root = " + Path1(pl.transform) + "  pos=" + pl.transform.position + " lossy=" + pl.transform.lossyScale);
            DumpTree(pl.transform, 0, sb, 4);
        }
        sb.AppendLine("");
        sb.AppendLine("---- 枪相关（名字含 Rifle/Gun/Weapon/handslot）----");
        foreach (var t in Object.FindObjectsOfType<Transform>(true))
        {
            if (t.name.Contains("Rifle") || t.name.Contains("Gun") || t.name.Contains("Weapon") || t.name.StartsWith("handslot"))
            {
                sb.AppendLine("  " + Path1(t) + "  active=" + t.gameObject.activeInHierarchy
                    + " localPos=" + t.localPosition + " localScale=" + t.localScale + " world=" + t.position);
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                {
                    var ms = r.sharedMaterials;
                    string mn = ""; if (ms != null) foreach (var m in ms) mn += (m == null ? "<null>" : m.name) + ",";
                    Mesh m2 = null;
                    if (r is MeshRenderer) m2 = r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null;
                    else if (r is SkinnedMeshRenderer s2) m2 = s2.sharedMesh;
                    sb.AppendLine("      renderer " + r.GetType().Name + " enabled=" + r.enabled
                        + " mesh=" + (m2 == null ? "<null>" : m2.name) + " mats=" + mn
                        + " 世界包围盒 y " + r.bounds.min.y.ToString("F3") + ".." + r.bounds.max.y.ToString("F3"));
                }
            }
        }

        // ---------- 3) 大怪 prefab 的材质/特效 ----------
        sb.AppendLine("");
        sb.AppendLine("---- Enemy_Big_SkeletonGolem.prefab 渲染器 ----");
        var gp = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Enemy_Big_SkeletonGolem.prefab");
        if (gp != null)
            foreach (var r in gp.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                string mn = ""; if (ms != null) foreach (var m in ms) mn += (m == null ? "<null>" : m.name) + ",";
                sb.AppendLine("  " + Path1(r.transform) + " [" + r.GetType().Name + "] mats=" + mn);
            }
        else sb.AppendLine("  !! 打不开 prefab");

        sb.AppendLine("");
        sb.AppendLine("---- 死亡特效候选（名字含 Death/Explosion/Particle 的 prefab）----");
        foreach (var g in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/_Project", "Assets/_Imported" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(g);
            var nm = System.IO.Path.GetFileNameWithoutExtension(p);
            if (nm.ToLower().Contains("death") || nm.ToLower().Contains("explosion") || nm.ToLower().Contains("particle"))
                sb.AppendLine("  prefab " + p);
        }

        File.WriteAllText(Out, sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[P2.5-18] DIAG DONE");
    }

    static void DumpTree(Transform t, int d, StringBuilder sb, int max)
    {
        sb.AppendLine("    " + new string(' ', d * 2) + "- " + t.name
            + "  local=(" + t.localPosition.x.ToString("F3") + "," + t.localPosition.y.ToString("F3") + "," + t.localPosition.z.ToString("F3") + ")"
            + " scale=" + t.localScale.ToString("F2") + " active=" + t.gameObject.activeSelf);
        if (d >= max) return;
        foreach (Transform c in t) DumpTree(c, d + 1, sb, max);
    }
    static string Path1(Transform t)
    {
        string s = t.name; int g = 0;
        while (t.parent != null && g < 10) { t = t.parent; s = t.name + "/" + s; g++; }
        return s;
    }
}