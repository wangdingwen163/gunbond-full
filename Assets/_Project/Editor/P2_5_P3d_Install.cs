using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>【P3-12】关卡递进 + 扩容：把 8 波 / 3 关 / 密度 / 补给 / 首领护卫 **写进场景序列化值**。
/// 为什么需要：改 C# 字段默认值**动不了已存场景**（场景里存的是上次序列化的旧值）。</summary>
public static class P2_5_P3d_Install
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";

    [MenuItem("Tools/GUNBOND/P3-12 安装：关卡递进 + 扩容")]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid()) { Debug.LogError("[P3-12] 场景打不开 " + ScenePath); EditorApplication.Exit(1); return; }

        LevelDirector ld = Object.FindObjectOfType<LevelDirector>(true);
        if (ld == null) { Debug.LogError("[P3-12] 找不到 LevelDirector"); EditorApplication.Exit(1); return; }

        ld.waves = new LevelDirector.WaveDef[]
        {
            new LevelDirector.WaveDef { level = 1, name = "第 1 关 · 波 1", fast = 14, tank = 0,  big = 0, window = 14f },
            new LevelDirector.WaveDef { level = 1, name = "第 1 关 · 波 2", fast = 18, tank = 2,  big = 0, window = 18f },
            new LevelDirector.WaveDef { level = 2, name = "第 2 关 · 波 1", fast = 20, tank = 3,  big = 0, window = 20f },
            new LevelDirector.WaveDef { level = 2, name = "第 2 关 · 波 2", fast = 24, tank = 4,  big = 0, window = 22f },
            new LevelDirector.WaveDef { level = 2, name = "第 2 关 · 波 3", fast = 28, tank = 5,  big = 0, window = 24f },
            new LevelDirector.WaveDef { level = 3, name = "第 3 关 · 波 1", fast = 30, tank = 6,  big = 1, window = 24f },
            new LevelDirector.WaveDef { level = 3, name = "第 3 关 · 波 2", fast = 34, tank = 8,  big = 1, window = 26f },
            new LevelDirector.WaveDef { level = 3, name = "第 3 关 · 波 3", fast = 38, tank = 10, big = 2, window = 28f }
        };

        ld.betweenSpawn = 0.30f;
        ld.betweenWaveGap = 1.2f;
        ld.supplyPerEnemy = 1.3f;
        ld.waveSupply = 12;
        ld.levelSpeedStep = 0.08f;
        ld.bossEscortFast = 7;
        ld.bossEscortTank = 3;
        ld.repairToMaterial = 15;
        ld.intermissionSupply = 20;
        ld.intermissionHeal = 25;
        EditorUtility.SetDirty(ld);

        PlayerMovement pm = Object.FindObjectOfType<PlayerMovement>(true);
        if (pm != null) { pm.speed = 4.8f; EditorUtility.SetDirty(pm); }

        sb.AppendLine("[P3-12] waves=" + ld.waves.Length
            + " 关数=" + ld.LevelCount()
            + " 总怪量=" + ld.TotalEnemies()
            + " betweenSpawn=" + ld.betweenSpawn.ToString("F2")
            + " betweenWaveGap=" + ld.betweenWaveGap.ToString("F2")
            + " supplyPerEnemy=" + ld.supplyPerEnemy.ToString("F2")
            + " levelSpeedStep=" + ld.levelSpeedStep.ToString("F2")
            + " 首领护卫=" + (ld.bossEscortFast + ld.bossEscortTank)
            + " fusionFireRateMul=" + CombatUtil.fusionFireRateMul.ToString("F2"));
        for (int i = 0; i < ld.waves.Length; i++)
            sb.AppendLine("  [" + i + "] level=" + ld.waves[i].level + " " + ld.waves[i].name
                + " fast=" + ld.waves[i].fast + " tank=" + ld.waves[i].tank + " big=" + ld.waves[i].big
                + " window=" + ld.waves[i].window.ToString("F0"));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }
}
