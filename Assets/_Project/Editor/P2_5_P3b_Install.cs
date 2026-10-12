using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>【P2.5-84 · P3-7/P3-9】把弹药死局防线与关卡节奏的**场景序列化值**写进 Gunbond_Main。
///
/// 为什么需要这个脚本：
///   改 C# 字段默认值**动不了已存场景** —— 场景里存的是上次序列化的旧值
///   （例如 LevelDirector.waveTimeout 仍是 150）。所以必须在这里显式再写一遍。
///   新增字段（waveSupply / bossTimeout ...）本来就会取类默认值，这里一并写清、留痕。</summary>
public static class P2_5_P3b_Install
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";

    [MenuItem("Tools/GUNBOND/P2.5-84 P3-7/9 安装弹药防线")]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid())
        {
            Debug.LogError("[P3-7] 场景打不开 " + ScenePath);
            EditorApplication.Exit(1);
            return;
        }

        LevelDirector ld = Object.FindObjectOfType<LevelDirector>(true);
        if (ld == null)
        {
            Debug.LogError("[P3-7] 场景里找不到 LevelDirector（先跑 P2.5-82 安装）");
            EditorApplication.Exit(1);
            return;
        }

        sb.AppendLine("[P3-7] 旧值：waveTimeout=" + ld.waveTimeout.ToString("F1")
            + "  waveSupply=" + ld.waveSupply + "  rescue=" + ld.rescueThreshold + "料/"
            + ld.rescueDelay.ToString("F1") + "s/+" + ld.rescueAmount
            + "  hudOrder=" + ld.hudSortingOrder);

        ld.waveTimeout = 55f;
        ld.bossTimeout = 120f;
        ld.waveSupply = 20;
        ld.rescueThreshold = 5;
        ld.rescueDelay = 10f;
        ld.rescueAmount = 5;
        ld.hudSortingOrder = 20;   // 嵌套在主画布内：压主 HUD(0)、在进化板(100)之下

        sb.AppendLine("[P3-7] 新值：waveTimeout=" + ld.waveTimeout.ToString("F1")
            + "  bossTimeout=" + ld.bossTimeout.ToString("F1")
            + "  waveSupply=" + ld.waveSupply + "  rescue=" + ld.rescueThreshold + "料/"
            + ld.rescueDelay.ToString("F1") + "s/+" + ld.rescueAmount
            + "  hudOrder=" + ld.hudSortingOrder);

        EditorUtility.SetDirty(ld);
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene, ScenePath);
        sb.AppendLine("[P3-7] 场景保存 = " + ok);
        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }
}
