using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>【P2.5-84 · P3-7】把关卡节奏 + 弹药枯竭危机的**场景序列化值**写进 Gunbond_Main。
///
/// 为什么需要这个脚本：改 C# 字段默认值**动不了已存场景** —— 场景里存的是上次序列化的旧值。
/// 本脚本同时：① 写 LevelDirector 的节奏/补给值 ② 装上 FamineGuard（枯竭危机窗口）。</summary>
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

        ld.waveTimeout = 55f;
        ld.bossTimeout = 120f;
        ld.waveSupply = 20;
        ld.spawnRateMul = 1f;
        sb.AppendLine("[P3-7] LevelDirector: waveTimeout=" + ld.waveTimeout.ToString("F1")
            + " bossTimeout=" + ld.bossTimeout.ToString("F1")
            + " waveSupply=" + ld.waveSupply
            + " hudOrder=" + ld.hudSortingOrder);

        // 枯竭危机窗口：装在 enemymanager 上（与 LevelDirector 同一 GO）
        GameObject manager = ld.gameObject;
        FamineGuard fg = manager.GetComponent<FamineGuard>();
        if (fg == null)
        {
            fg = manager.AddComponent<FamineGuard>();
            sb.AppendLine("[P3-7] 新增 FamineGuard 组件 -> " + manager.name);
        }
        else sb.AppendLine("[P3-7] FamineGuard 已存在，不重复加");

        fg.enabledGuard = true;
        fg.triggerMat = 0f;
        fg.windowSeconds = 25f;
        fg.escapeKills = 4;
        fg.escapeAmmo = 15;
        fg.spawnPressureMul = 1.4f;
        fg.fodderOnEnter = 2;
        fg.bloodKey = KeyCode.Q;
        fg.bloodCost = 20;
        fg.bloodAmmo = 15;
        fg.bloodMaxUses = 2;
        fg.freeFusionAmmo = 15;
        fg.hudSortingOrder = 40;
        sb.AppendLine("[P3-7] FamineGuard: 窗口=" + fg.windowSeconds.ToString("F0") + "s"
            + " 自救击杀=" + fg.escapeKills + " -> +" + fg.escapeAmmo + " 料"
            + " ｜ " + fg.bloodKey + " 以血换弹 -" + fg.bloodCost + "HP/+"
            + fg.bloodAmmo + " 料 x" + fg.bloodMaxUses
            + " ｜ 免扣融合 +" + fg.freeFusionAmmo);

        EditorUtility.SetDirty(ld);
        EditorUtility.SetDirty(fg);
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene, ScenePath);
        sb.AppendLine("[P3-7] 场景保存 = " + ok);
        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }
}
