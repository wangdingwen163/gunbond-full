using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 诊断用：玩家层级 + 场景里 Environment.prefab 实例是否还在渲染 + 谁在出图
public static class R12A2Probe
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ReportDir = @"E:\openclaw\workspace\study-agent\留学就业参考\Unity Demo扩容\GUNBOND_上架路线图\_记录\A2A3_对比";

    [MenuItem("Tools/GUNBOND/R12+A2 诊断", false, 91)]
    public static void Run()
    {
        var log = new StringBuilder();
        log.AppendLine("== R12 + A2 诊断 ==");
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        // ---------- 1) 玩家层级 ----------
        var pm = Object.FindObjectOfType<PlayerMovement>();
        if (pm == null) log.AppendLine("[玩家] 找不到 PlayerMovement");
        else
        {
            var root = pm.gameObject;
            log.AppendLine("[玩家] 根 = " + root.name + "  activeInHierarchy=" + root.activeInHierarchy);
            DumpT(root.transform, log, 0);
        }

        // ---------- 2) 场景根物体按 prefab 来源归类 ----------
        log.AppendLine();
        log.AppendLine("== 场景根物体（按 prefab 来源） ==");
        var scene = EditorSceneManager.GetActiveScene();
        var byPrefab = new Dictionary<string, List<GameObject>>();
        foreach (var go in scene.GetRootGameObjects())
        {
            string p = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (string.IsNullOrEmpty(p)) p = "（场景内自有）";
            if (!byPrefab.ContainsKey(p)) byPrefab[p] = new List<GameObject>();
            byPrefab[p].Add(go);
        }
        foreach (var kv in byPrefab)
        {
            int act = 0;
            foreach (var g in kv.Value) if (g.activeInHierarchy) act++;
            log.AppendLine("  " + kv.Key + "  ×" + kv.Value.Count + "（激活 " + act + "）");
            foreach (var g in kv.Value)
                if (!g.activeInHierarchy) log.AppendLine("      [未激活] " + g.name);
        }

        // ---------- 3) Environment.prefab 实例内部 ----------
        log.AppendLine();
        log.AppendLine("== Environment.prefab 实例内部（只看激活链） ==");
        int envInst = 0;
        foreach (var go in scene.GetRootGameObjects())
        {
            var p = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (p == null || !p.Contains("Environment.prefab")) continue;
            envInst++;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            int live = 0;
            var mats = new List<string>();
            foreach (var r in rs)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                live++;
                foreach (var m in r.sharedMaterials)
                    if (m != null) mats.Add(m.name);
            }
            log.AppendLine("  实例 " + go.name + " 总 Renderer=" + rs.Length + " 实际渲染=" + live);
            var cnt = new Dictionary<string, int>();
            foreach (var m in mats) { if (!cnt.ContainsKey(m)) cnt[m] = 0; cnt[m]++; }
            foreach (var kv in cnt) log.AppendLine("      材质 " + kv.Key + " ×" + kv.Value);
        }
        if (envInst == 0) log.AppendLine("  场景里没有 Environment.prefab 实例");

        // ---------- 4) 全场实际渲染物体的材质清单 ----------
        log.AppendLine();
        log.AppendLine("== 全场实际在渲染的材质（前 40） ==");
        var all = new Dictionary<string, int>();
        foreach (var r in Object.FindObjectsOfType<Renderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                if (!all.ContainsKey(m.name)) all[m.name] = 0;
                all[m.name]++;
            }
        }
        var list = new List<KeyValuePair<string, int>>(all);
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int i = 0; i < list.Count && i < 40; i++)
            log.AppendLine("  " + list[i].Key + " ×" + list[i].Value);
        log.AppendLine("  材质种类合计 = " + list.Count);

        // ---------- 5) 玩家那块死网格 ----------
        log.AppendLine();
        log.AppendLine("== 死网格定位 ==");
        if (pm != null)
        {
            var smrs = pm.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var s in smrs)
            {
                if (s.sharedMesh == null) continue;
                if (s.sharedMesh.name != "Player") continue;
                log.AppendLine("  找到 mesh=Player 的 SMR：物体=" + s.name + " 路径=" + PathOf(s.transform, pm.transform)
                               + " enabled=" + s.enabled + " activeInHierarchy=" + s.gameObject.activeInHierarchy
                               + " 顶点数=" + s.sharedMesh.vertexCount);
                log.AppendLine("  —— 它和友军层级：父=" + (s.transform.parent != null ? s.transform.parent.name : "null"));
            }
        }

        System.IO.Directory.CreateDirectory(ReportDir);
        System.IO.File.WriteAllText(System.IO.Path.Combine(ReportDir, "诊断_R12_A2.txt"), log.ToString(), new UTF8Encoding(false));
        Debug.Log("[R12A2] 写完报告");
    }

    static string PathOf(Transform t, Transform root)
    {
        var s = new List<string>();
        while (t != null && t != root) { s.Insert(0, t.name); t = t.parent; }
        return string.Join("/", s);
    }

    static void DumpT(Transform t, StringBuilder log, int d)
    {
        var comps = new List<string>();
        foreach (var c in t.GetComponents<Component>())
            if (c != null) comps.Add(c.GetType().Name);
        log.AppendLine("  " + new string(' ', d * 2) + t.name + "  active=" + t.gameObject.activeSelf
                       + " rendererEnabled=" + RendererOn(t.gameObject) + "  [" + string.Join(",", comps) + "]");
        for (int i = 0; i < t.childCount; i++) DumpT(t.GetChild(i), log, d + 1);
    }

    static string RendererOn(GameObject go)
    {
        var r = go.GetComponent<Renderer>();
        return r != null ? r.enabled.ToString() : "-";
    }
}
