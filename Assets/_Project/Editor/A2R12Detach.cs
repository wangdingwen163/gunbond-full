using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// A2（R9 环境套件）+ R12（玩家）收口：
//   1) Environment.prefab 实例 —— 15 个渲染器 / 62 个碰撞体全部 enabled=False（零贡献）→ 整个删掉
//   2) Lights.prefab 实例 —— 唯一在用的教程资产（1 盏平行光）→ 解包成场景自有灯光
//   3) Player 根 —— 本身是 Player.fbx 的 prefab 实例 → 解包成场景自有物体，切断对教程模型的依赖
public static class A2R12Detach
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ReportDir = @"E:\openclaw\workspace\study-agent\留学就业参考\Unity Demo扩容\GUNBOND_上架路线图\_记录\A2A3_对比";

    [MenuItem("Tools/GUNBOND/A2+R12 切断教程资产", false, 94)]
    public static void Run()
    {
        var log = new StringBuilder();
        log.AppendLine("== A2 (R9) + R12 切断教程资产 ==");

        string abs = System.IO.Path.GetFullPath(ScenePath);
        string bak = System.IO.Path.Combine(@"C:\Users\liyaj\AppData\Local\Temp",
            "Gunbond_Main.bak_detach_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
        System.IO.File.Copy(abs, bak, true);
        log.AppendLine("备份 → " + bak);

        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var scene = EditorSceneManager.GetActiveScene();

        int rendBefore = Object.FindObjectsOfType<Renderer>().Length;
        int colBefore = Object.FindObjectsOfType<Collider>().Length;
        int lightBefore = Object.FindObjectsOfType<Light>().Length;
        log.AppendLine("改前：Renderer=" + rendBefore + " Collider=" + colBefore + " Light=" + lightBefore);

        // ---- 1) 删掉 Environment 实例 ----
        GameObject env = null;
        foreach (var go in scene.GetRootGameObjects())
        {
            var p = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (p != null && p.Contains("Environment.prefab")) env = go;
        }
        if (env != null)
        {
            int rs = env.GetComponentsInChildren<Renderer>(true).Length;
            int cs = env.GetComponentsInChildren<Collider>(true).Length;
            int liveR = 0, liveC = 0;
            foreach (var r in env.GetComponentsInChildren<Renderer>(true)) if (r.enabled && r.gameObject.activeInHierarchy) liveR++;
            foreach (var c in env.GetComponentsInChildren<Collider>(true)) if (c.enabled && c.gameObject.activeInHierarchy) liveC++;
            log.AppendLine("Environment 实例：Renderer " + liveR + "/" + rs + "，Collider " + liveC + "/" + cs);
            if (liveR == 0 && liveC == 0)
            {
                Object.DestroyImmediate(env, true);
                log.AppendLine("→ 已删除（零渲染零碰撞，删除无副作用）");
            }
            else
                log.AppendLine("→ 中止：还有活着的渲染器/碰撞体，不删");
        }
        else log.AppendLine("Environment 实例：不存在");

        // ---- 2) Lights 解包 ----
        foreach (var go in new List<GameObject>(scene.GetRootGameObjects()))
        {
            var p = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (p == null) continue;
            if (p.Contains("Lights.prefab"))
            {
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                log.AppendLine("Lights 实例 → 已解包成场景自有（光源数 " + go.GetComponentsInChildren<Light>(true).Length + "）");
            }
        }

        // ---- 3) 玩家根解包 ----
        PlayerMovement pm = Object.FindObjectOfType<PlayerMovement>();
        if (pm == null) log.AppendLine("玩家：找不到 PlayerMovement");
        else
        {
            var go = pm.gameObject;
            string src = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            bool isInst = PrefabUtility.IsPartOfPrefabInstance(go);
            log.AppendLine("玩家根：" + go.name + " 是 prefab 实例=" + isInst + " 来源=" + (src ?? "-"));
            if (isInst && PrefabUtility.GetNearestPrefabInstanceRoot(go) == go)
            {
                int comps = go.GetComponents<Component>().Length;
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                log.AppendLine("→ 已解包：组件 " + comps + " → " + pm.GetComponents<Component>().Length
                               + "，子物体保留 " + go.GetComponentsInChildren<Transform>(true).Length);
                log.AppendLine("  复检：PlayerMovement 还在=" + (go.GetComponent<PlayerMovement>() != null)
                               + " Rigidbody=" + (go.GetComponent<Rigidbody>() != null)
                               + " Animator控制器=" + (go.GetComponentInChildren<Animator>(true) != null
                                   ? go.GetComponentInChildren<Animator>(true).runtimeAnimatorController.name : "无"));
            }
            else log.AppendLine("→ 跳过（不是实例根）");
        }

        // ---- 4) 保存 + 自检 ----
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        int rendAfter = Object.FindObjectsOfType<Renderer>().Length;
        int colAfter = Object.FindObjectsOfType<Collider>().Length;
        int lightAfter = Object.FindObjectsOfType<Light>().Length;
        log.AppendLine("改后：Renderer=" + rendAfter + " Collider=" + colAfter + " Light=" + lightAfter);
        log.AppendLine("差值：Renderer " + (rendAfter - rendBefore) + "  Collider " + (colAfter - colBefore)
                       + "  Light " + (lightAfter - lightBefore) + "（应为 0 / 0 / 0）");

        log.AppendLine();
        log.AppendLine("== 剩下的 prefab 实例 ==");
        int n = 0;
        foreach (var go in scene.GetRootGameObjects())
        {
            var p = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            if (string.IsNullOrEmpty(p)) continue;
            log.AppendLine("  " + go.name + " ← " + p);
            n++;
        }
        log.AppendLine("  合计 " + n + " 个");

        System.IO.Directory.CreateDirectory(ReportDir);
        System.IO.File.WriteAllText(System.IO.Path.Combine(ReportDir, "A2R12_切断结果.txt"), log.ToString(), new UTF8Encoding(false));
        Debug.Log("[A2R12] 完成");
    }
}
