using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// R12 收口：删掉玩家身下那块 enabled=False 的死网格（Unity Survival Shooter 教程角色遗留）
public static class R12Cleanup
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ReportDir = @"E:\openclaw\workspace\study-agent\留学就业参考\Unity Demo扩容\GUNBOND_上架路线图\_记录\A2A3_对比";

    [MenuItem("Tools/GUNBOND/R12 删除死网格", false, 92)]
    public static void Run()
    {
        var log = new StringBuilder();
        log.AppendLine("== R12 删除死网格 ==");

        // 先备份场景
        string abs = System.IO.Path.GetFullPath(ScenePath);
        string bak = System.IO.Path.Combine(@"C:\Users\liyaj\AppData\Local\Temp",
            "Gunbond_Main.bak_r12_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
        System.IO.File.Copy(abs, bak, true);
        log.AppendLine("场景备份 → " + bak);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var pm = Object.FindObjectOfType<PlayerMovement>();
        if (pm == null) { log.AppendLine("失败：找不到 PlayerMovement"); Flush(log); return; }

        // 定位：玩家根下、mesh 名为 Player、且 renderer 关闭的 SMR
        GameObject victim = null;
        foreach (var s in pm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (s.sharedMesh == null) continue;
            if (s.sharedMesh.name != "Player") continue;
            if (s.enabled) { log.AppendLine("警告：mesh=Player 的 SMR 竟然是启用状态，跳过"); continue; }
            victim = s.gameObject;
        }
        if (victim == null) { log.AppendLine("没找到目标（可能已经删过）"); Flush(log); return; }

        // 安全检查：确认它没有任何 MonoBehaviour
        foreach (var c in victim.GetComponents<Component>())
        {
            if (c is MonoBehaviour)
            {
                log.AppendLine("中止：目标上挂着 MonoBehaviour " + c.GetType().Name + "，需人工确认");
                Flush(log); return;
            }
        }
        log.AppendLine("目标：" + victim.name + "  activeSelf=" + victim.activeSelf
                       + " 子物体数=" + victim.transform.childCount);
        log.AppendLine("父物体：" + (victim.transform.parent != null ? victim.transform.parent.name : "无"));
        log.AppendLine("prefab 来源：" + PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(victim));

        // 记录删除前后的渲染件总数
        int before = Object.FindObjectsOfType<Renderer>().Length;
        Object.DestroyImmediate(victim, true);
        int after = Object.FindObjectsOfType<Renderer>().Length;
        log.AppendLine("场景 Renderer 总数 " + before + " → " + after);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        log.AppendLine("场景已保存");

        // 复检
        var left = 0;
        foreach (var s in pm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (s.sharedMesh != null && s.sharedMesh.name == "Player") left++;
        log.AppendLine("复检：玩家下 mesh=Player 的 SMR 剩余 = " + left);
        int eng = 0;
        foreach (var s in pm.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (s.enabled && s.sharedMesh != null && s.sharedMesh.name.StartsWith("Engineer")) eng++;
        log.AppendLine("复检：Engineer 网格仍启用数 = " + eng + "（应为 8）");
        var anim = pm.GetComponentInChildren<Animator>(true);
        log.AppendLine("复检：Animator 控制器 = " + (anim != null && anim.runtimeAnimatorController != null
            ? anim.runtimeAnimatorController.name : "无"));

        Flush(log);
        AssetDatabase.Refresh();
    }

    static void Flush(StringBuilder log)
    {
        System.IO.Directory.CreateDirectory(ReportDir);
        System.IO.File.WriteAllText(System.IO.Path.Combine(ReportDir, "R12_删除结果.txt"), log.ToString(), new UTF8Encoding(false));
        Debug.Log("[R12] 完成，见 R12_删除结果.txt");
    }
}
