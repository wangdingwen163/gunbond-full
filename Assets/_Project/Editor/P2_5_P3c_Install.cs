using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>【P3-11 · 小改】把关间休整 + 波→关改名 + 玩家移速 4.8 + 弹药收紧**写进场景序列化值**。
/// 为什么需要：改 C# 字段默认值**动不了已存场景**（场景里存的是上次序列化的旧值）。</summary>
public static class P2_5_P3c_Install
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";

    [MenuItem("Tools/GUNBOND/P3-11 安装：关 / 休整 / 移速 / 弹药")]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[P3-11] 场景打不开 " + ScenePath);
            EditorApplication.Exit(1);
            return;
        }

        LevelDirector ld = Object.FindObjectOfType<LevelDirector>(true);
        if (ld == null)
        {
            Debug.LogError("[P3-11] 场景里找不到 LevelDirector");
            EditorApplication.Exit(1);
            return;
        }

        for (int i = 0; i < ld.waves.Length; i++)
        {
            string old = ld.waves[i].name;
            ld.waves[i].name = "第 " + (i + 1) + " 关";
            sb.AppendLine("[P3-11] waves[" + i + "] " + old + " -> " + ld.waves[i].name);
        }

        ld.waveSupply = 12;
        ld.intermissionSupply = 20;
        ld.intermissionHeal = 25;
        EditorUtility.SetDirty(ld);

        PlayerMovement pm = Object.FindObjectOfType<PlayerMovement>(true);
        if (pm != null)
        {
            sb.AppendLine("[P3-11] PlayerMovement.speed " + pm.speed.ToString("F2") + " -> 4.80");
            pm.speed = 4.8f;
            EditorUtility.SetDirty(pm);
        }
        else
        {
            sb.AppendLine("[P3-11] !! 场景里找不到 PlayerMovement");
        }

        sb.AppendLine("[P3-11] waveSupply=" + ld.waveSupply
            + " difficultyTier=" + ld.difficultyTier
            + " intermissionSupply=" + ld.intermissionSupply
            + " intermissionHeal=" + ld.intermissionHeal
            + " ammoCostMul=" + CombatUtil.ammoCostMul.ToString("F2"));

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }
}
