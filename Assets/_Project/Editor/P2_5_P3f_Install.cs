using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>【P3-14b】超血衰减 A 修正版：把参数写进**场景序列化值**。
/// 为什么需要：改 C# 字段默认值动不了已存场景（场景里存着上一轮的 2/s）。</summary>
public static class P2_5_P3f_Install
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";

    [MenuItem("Tools/GUNBOND/P3-14b 安装：超血衰减 1/s + 挨打不重置")]
    public static void Run()
    {
        var sb = new StringBuilder();

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        if (!scene.IsValid()) { Debug.LogError("[P3-14b] 场景打不开"); EditorApplication.Exit(1); return; }

        PlayerHealth ph = Object.FindObjectOfType<PlayerHealth>(true);
        if (ph == null) { Debug.LogError("[P3-14b] 找不到 PlayerHealth"); EditorApplication.Exit(1); return; }

        float oldDelay = ph.overhealDecayDelay;
        float oldRate = ph.overhealDecayRate;
        int oldCap = ph.OverhealHpMax;

        ph.overhealCap = 0.5f;
        ph.overhealDecayDelay = 8f;
        ph.overhealDecayRate = 1f;
        EditorUtility.SetDirty(ph);

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene);

        sb.AppendLine("[P3-14b] PlayerHealth 延迟 " + oldDelay + "s -> " + ph.overhealDecayDelay + "s"
            + " · 速率 " + oldRate + "/s -> " + ph.overhealDecayRate + "/s"
            + " · 超血上限 " + oldCap + " -> " + ph.OverhealHpMax
            + " · 场景保存=" + saved);
        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }
}
