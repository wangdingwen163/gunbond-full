using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RootProbe
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ReportDir = @"E:\openclaw\workspace\study-agent\留学就业参考\Unity Demo扩容\GUNBOND_上架路线图\_记录\A2A3_对比";

    [MenuItem("Tools/GUNBOND/根物体明细", false, 93)]
    public static void Run()
    {
        var log = new StringBuilder();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var sc = EditorSceneManager.GetActiveScene();
        log.AppendLine("== 场景根物体明细 ==");
        foreach (var go in sc.GetRootGameObjects())
        {
            string src = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (string.IsNullOrEmpty(src)) src = "-";
            var rs = go.GetComponentsInChildren<Renderer>(true);
            int live = 0;
            foreach (var r in rs) if (r.enabled && r.gameObject.activeInHierarchy) live++;
            var cs = go.GetComponentsInChildren<Collider>(true);
            int liveC = 0;
            foreach (var c in cs) if (c.enabled && c.gameObject.activeInHierarchy) liveC++;
            log.AppendLine("■ " + go.name + "  active=" + go.activeInHierarchy
                           + "  tag=" + go.tag + "  layer=" + LayerMask.LayerToName(go.layer)
                           + "  pos=" + go.transform.position.ToString("F2")
                           + "  scale=" + go.transform.localScale.ToString("F2"));
            log.AppendLine("    prefab=" + src);
            log.AppendLine("    renderer " + live + "/" + rs.Length + "   collider " + liveC + "/" + cs.Length
                           + "   子物体=" + go.GetComponentsInChildren<Transform>(true).Length);
        }

        // 玩家根是不是 Player.fbx 的 prefab 实例
        log.AppendLine();
        log.AppendLine("== 玩家根 prefab 关系 ==");
        foreach (var go in sc.GetRootGameObjects())
        {
            if (go.GetComponent<PlayerMovement>() == null) continue;
            var inst = PrefabUtility.GetNearestPrefabInstanceRoot(go);
            log.AppendLine("  " + go.name + " IsPartOfPrefabInstance=" + PrefabUtility.IsPartOfPrefabInstance(go)
                           + " IsPartOfPrefabAsset=" + PrefabUtility.IsPartOfPrefabAsset(go));
            log.AppendLine("  最近实例根 = " + (inst != null ? inst.name : "null")
                           + " 是否就是本物体 = " + ReferenceEquals(inst, go));
            log.AppendLine("  实例根来源 = " + (inst != null ? PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(inst) : "-"));
        }

        // Lights 实例内容
        log.AppendLine();
        log.AppendLine("== Lights 实例内容 ==");
        foreach (var go in sc.GetRootGameObjects())
        {
            if (!go.name.Contains("Lights")) continue;
            log.AppendLine("  " + go.name + " 来源=" + PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go)
                           + " 子物体=" + go.GetComponentsInChildren<Transform>(true).Length);
            foreach (var l in go.GetComponentsInChildren<Light>(true))
                log.AppendLine("    Light " + l.name + " type=" + l.type + " intensity=" + l.intensity
                               + " color=" + ColorUtility.ToHtmlStringRGB(l.color)
                               + " pos=" + l.transform.position.ToString("F2")
                               + " enabled=" + l.enabled + " active=" + l.gameObject.activeInHierarchy
                               + " shadows=" + l.shadows);
        }

        // 碰撞体明细：Environment 实例
        log.AppendLine();
        log.AppendLine("== Environment 实例的碰撞体（会不会挡人） ==");
        foreach (var go in sc.GetRootGameObjects())
        {
            if (!go.name.Contains("Environment")) continue;
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                log.AppendLine("   " + c.GetType().Name + " on " + c.name
                               + " enabled=" + c.enabled + " activeInHierarchy=" + c.gameObject.activeInHierarchy
                               + " isTrigger=" + c.isTrigger);
        }

        System.IO.Directory.CreateDirectory(ReportDir);
        System.IO.File.WriteAllText(System.IO.Path.Combine(ReportDir, "诊断_根物体.txt"), log.ToString(), new UTF8Encoding(false));
        Debug.Log("[RootProbe] ok");
    }
}
