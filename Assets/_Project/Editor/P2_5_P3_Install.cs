using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>【P2.5-82 · P3-01】把 LevelDirector 装进 Gunbond_Main，
/// 同时把 enemymanager 上那 3 个「无限刷怪」的 EnemySpawner 关掉。
///
/// 只动两处：m_Enabled（spawner 关）+ 加一个组件（LevelDirector）；
/// 预制体引用/出生点全部沿用，导演在运行时从 spawner 字段里读。</summary>
public static class P2_5_P3_Install
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";

    [MenuItem("Tools/GUNBOND/P2.5-82 P3-01 安装关卡导演")]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[P3-01] 场景打不开 " + ScenePath);
            EditorApplication.Exit(1);
            return;
        }

        GameObject manager = FindByName("enemymanager");
        if (manager == null)
        {
            Debug.LogError("[P3-01] 找不到 enemymanager");
            EditorApplication.Exit(1);
            return;
        }

        EnemySpawner[] spawners = manager.GetComponents<EnemySpawner>();
        for (int i = 0; i < spawners.Length; i++)
        {
            spawners[i].enabled = false;
            sb.AppendLine("[P3-01] 关掉 EnemySpawner#" + i
                + "  enemy=" + (spawners[i].enemy != null ? spawners[i].enemy.name : "null")
                + "  间隔=" + spawners[i].spawnInterval
                + "  登场=" + spawners[i].entrance);
        }

        LevelDirector ld = manager.GetComponent<LevelDirector>();
        if (ld == null)
        {
            ld = manager.AddComponent<LevelDirector>();
            sb.AppendLine("[P3-01] 新增 LevelDirector 组件");
        }
        else sb.AppendLine("[P3-01] LevelDirector 已存在，不重复加");

        // 把波次计划同步成代码里的默认值（照 P3-1 规格：3 波 -> 2 次强化 -> 小 Boss）
        //   注意：场景里存的是**旧序列化值**，改 C# 默认值动不了它 —— 必须在这里显式写一次。
        if (ld.waves != null && ld.waves.Length >= 3)
        {
            ld.waves[0].fast = 5; ld.waves[0].tank = 0; ld.waves[0].big = 0; ld.waves[0].window = 8f;  ld.waves[0].upgradeAfter = true;
            ld.waves[1].fast = 5; ld.waves[1].tank = 2; ld.waves[1].big = 0; ld.waves[1].window = 10f; ld.waves[1].upgradeAfter = true;
            ld.waves[2].fast = 6; ld.waves[2].tank = 3; ld.waves[2].big = 0; ld.waves[2].window = 12f; ld.waves[2].upgradeAfter = false;
            sb.AppendLine("[P3-01] 波次计划已同步（第 3 波后不弹强化）");
        }

        sb.AppendLine("[P3-01] 波次 = " + (ld.waves != null ? ld.waves.Length : 0)
            + "  准备=" + ld.prepareTime.ToString("F1") + "s"
            + "  首领=" + ld.bossName + " (hp x" + ld.bossHpMul.ToString("F1") + ")");

        EditorUtility.SetDirty(manager);
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene, ScenePath);
        sb.AppendLine("[P3-01] 场景保存 = " + ok);

        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }

    static GameObject FindByName(string name)
    {
        GameObject[] all = Object.FindObjectsOfType<GameObject>(true);
        for (int i = 0; i < all.Length; i++)
            if (all[i].name == name)
                return all[i];
        return null;
    }
}
