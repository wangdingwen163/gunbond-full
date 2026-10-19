using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>【P3-14】数量重排 + 象机制 + 首领提速：把值**写进场景 / prefab 序列化**。
/// 为什么需要：改 C# 字段默认值**动不了已存场景与 prefab**（里面存的是上次序列化的旧值）。
///   * waves[] / bossSpeedMul —— 场景里的 LevelDirector
///   * overhealCap / 衰减 —— 场景里的 PlayerHealth
///   * controlImmune / boneArmorFlat —— **prefab** 上的 EnemyHealth</summary>
public static class P2_5_P3e_Install
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string PrefabDir = "Assets/_Project/Prefabs/Enemies/";

    static readonly string[] EnemyPrefabs =
    {
        "Enemy_Fast_SkeletonMinion",
        "Enemy_Fast_SkeletonRogue",
        "Enemy_Tank_SkeletonWarrior",
        "Enemy_Tank_SkeletonMage",
        "Enemy_Tank_Necromancer",
        "Enemy_Big_SkeletonGolem",
    };

    [MenuItem("Tools/GUNBOND/P3-14 安装：数量重排 + 象机制 + 首领提速")]
    public static void Run()
    {
        var sb = new StringBuilder();

        // ---------- A. 场景 ----------
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid()) { Debug.LogError("[P3-14] 场景打不开"); EditorApplication.Exit(1); return; }

        LevelDirector ld = Object.FindObjectOfType<LevelDirector>(true);
        if (ld == null) { Debug.LogError("[P3-14] 找不到 LevelDirector"); EditorApplication.Exit(1); return; }

        ld.waves = new LevelDirector.WaveDef[]
        {
            new LevelDirector.WaveDef { level = 1, name = "第 1 关 · 波 1", fast = 13, tank = 2,  big = 0, window = 14f },
            new LevelDirector.WaveDef { level = 1, name = "第 1 关 · 波 2", fast = 16, tank = 4,  big = 0, window = 18f },
            new LevelDirector.WaveDef { level = 2, name = "第 2 关 · 波 1", fast = 18, tank = 5,  big = 1, window = 20f },
            new LevelDirector.WaveDef { level = 2, name = "第 2 关 · 波 2", fast = 21, tank = 6,  big = 1, window = 22f },
            new LevelDirector.WaveDef { level = 2, name = "第 2 关 · 波 3", fast = 23, tank = 7,  big = 2, window = 24f },
            new LevelDirector.WaveDef { level = 3, name = "第 3 关 · 波 1", fast = 25, tank = 8,  big = 2, window = 24f },
            new LevelDirector.WaveDef { level = 3, name = "第 3 关 · 波 2", fast = 28, tank = 10, big = 3, window = 26f },
            new LevelDirector.WaveDef { level = 3, name = "第 3 关 · 波 3", fast = 30, tank = 12, big = 4, window = 28f }
        };
        ld.bossSpeedMul = 2.5f;
        EditorUtility.SetDirty(ld);

        PlayerHealth ph = Object.FindObjectOfType<PlayerHealth>(true);
        if (ph != null)
        {
            ph.overhealCap = 0.5f;
            ph.overhealDecayDelay = 8f;
            ph.overhealDecayRate = 1f;   // 【P3-14b】2 -> 1
            EditorUtility.SetDirty(ph);
            sb.AppendLine("[P3-14] PlayerHealth overcHealCap=" + ph.overhealCap
                + " 延迟=" + ph.overhealDecayDelay + "s 速率=" + ph.overhealDecayRate + "/s 上限=" + ph.OverhealHpMax);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        sb.AppendLine("[P3-14] waves=" + ld.waves.Length + " 关数=" + ld.LevelCount() + " 总怪量=" + ld.TotalEnemies());
        int bun = 0, bear = 0, ele = 0;
        for (int i = 0; i < ld.waves.Length; i++)
        {
            bun += ld.waves[i].fast; bear += ld.waves[i].tank; ele += ld.waves[i].big;
            sb.AppendLine("  [" + i + "] " + ld.waves[i].name + " 兔" + ld.waves[i].fast
                + " 熊" + ld.waves[i].tank + " 象" + ld.waves[i].big + " window=" + ld.waves[i].window.ToString("F0"));
        }
        sb.AppendLine("[P3-14] 合计：兔 " + bun + " / 熊 " + bear + " / 象 " + ele + "  首领提速 x" + ld.bossSpeedMul.ToString("F2"));

        // ---------- B. prefab：象的免疫控制 + 骨甲 ----------
        for (int i = 0; i < EnemyPrefabs.Length; i++)
        {
            string path = PrefabDir + EnemyPrefabs[i] + ".prefab";
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (root == null) { sb.AppendLine("[P3-14] !! 找不到 " + path); continue; }

            EnemyHealth eh = root.GetComponentInChildren<EnemyHealth>(true);
            if (eh == null) { sb.AppendLine("[P3-14] !! " + EnemyPrefabs[i] + " 上没有 EnemyHealth"); continue; }

            eh.controlImmune = true;
            eh.boneArmorFlat = 3;
            EditorUtility.SetDirty(eh);
            sb.AppendLine("[P3-14] prefab " + EnemyPrefabs[i] + " kind=" + eh.kind
                + " 免疫控制=" + eh.IsControlImmune + " 骨甲=" + eh.BoneArmor);
        }
        AssetDatabase.SaveAssets();

        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }
}
