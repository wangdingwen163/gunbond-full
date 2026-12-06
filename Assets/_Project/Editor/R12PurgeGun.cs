using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 收尾：玩家身下还有一块 enabled=False 的 `Gun` 蒙皮网格（网格来自 Player.fbx），
// 现在枪的视觉是 handslot.r 下的 Gun_SpaceRanger_Rifle，这块同样只是遗留。
public static class R12PurgeGun
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ReportDir = @"E:\openclaw\workspace\study-agent\留学就业参考\Unity Demo扩容\GUNBOND_上架路线图\_记录\A2A3_对比";

    [MenuItem("Tools/GUNBOND/R12 清遗留枪网格", false, 95)]
    public static void Run()
    {
        var log = new StringBuilder();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var pm = Object.FindObjectOfType<PlayerMovement>();
        if (pm == null) { log.AppendLine("找不到玩家"); Flush(log); return; }

        GameObject victim = null;
        foreach (var s in pm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (s.sharedMesh == null) continue;
            if (s.enabled) continue;                              // 只动关着的
            if (s.gameObject == pm.gameObject) continue;
            if (s.sharedMesh.name == "Gun") victim = s.gameObject;
        }
        if (victim == null) { log.AppendLine("没找到 mesh=Gun 的死网格（可能已处理）"); Flush(log); return; }

        foreach (var c in victim.GetComponents<Component>())
            if (c is MonoBehaviour) { log.AppendLine("中止：挂有 " + c.GetType().Name); Flush(log); return; }

        log.AppendLine("目标：" + victim.name + " 父=" + victim.transform.parent.name
                       + " 子物体=" + victim.transform.childCount + " 网格=" + victim.GetComponent<SkinnedMeshRenderer>().sharedMesh.name);
        int before = Object.FindObjectsOfType<Renderer>().Length;
        Object.DestroyImmediate(victim, true);
        int after = Object.FindObjectsOfType<Renderer>().Length;
        log.AppendLine("Renderer " + before + " → " + after);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        log.AppendLine("已保存");
        log.AppendLine("复检：玩家下 SkinnedMeshRenderer 列表 ——");
        foreach (var s in pm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            log.AppendLine("   " + s.name + " enabled=" + s.enabled + " mesh=" + (s.sharedMesh != null ? s.sharedMesh.name : "null"));
        Flush(log);
    }

    static void Flush(StringBuilder log)
    {
        System.IO.Directory.CreateDirectory(ReportDir);
        System.IO.File.WriteAllText(System.IO.Path.Combine(ReportDir, "R12_清枪结果.txt"), log.ToString(), new UTF8Encoding(false));
        Debug.Log("[R12Gun] ok");
    }
}
