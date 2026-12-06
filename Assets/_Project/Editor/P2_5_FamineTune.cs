using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

/// <summary>【Q2 · 2026-11-22】枯竭窗口调参（甲+乙）。
///   triggerMat 0 -> 5    ：进窗口从「必须精确到 0」改成「≤5」，正常打也会碰到
///   escapeKills 4 -> 7   ：杀 7 只才脱险，让「以血换弹」不再是劣解
///   escapeAmmo 15 -> 8   ：脱险补给下调，杀 7 只 = 7+8 = 15 料，与一次 Q 等价
/// ★ 这些值烘死在场景序列化里，改 C# 字段默认值不生效，必须走这个脚本改并保存场景。</summary>
public static class P2_5_FamineTune
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";

    public static void Apply()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var fg = UnityEngine.Object.FindObjectOfType<FamineGuard>();
        if (fg == null)
        {
            Debug.Log("[Q2-TUNE] 找不到 FamineGuard，中止");
            EditorApplication.Exit(1);
            return;
        }

        fg.triggerMat = 0f;
        fg.escapeKills = 5;
        fg.escapeAmmo = 8;
        fg.spawnPressureMul = 0.7f;   // 【P3】枯竭期减压（1.4 → 0.7）
        fg.fodderOnEnter = 0;         // 【P3】不再补怪

        // 【P0 · 2026-11-23】迟滞带 + 出口定价（与 FamineGuard 字段默认值保持一致）
        fg.recoverMat = 18f;          // 退出线：18 料 ≈ AR 一整波弹药；实测每杀 1.35 料 ⇒ 7 杀约 9.5 料，不会提前截断
        fg.enterHoldSeconds = 2f;     // 连续低料 2 秒才开窗（防抖）
        fg.minFightSeconds = 5f;      // 本波真打 5 秒才允许开窗（波间空档不开）
        fg.freeFusionAmmo = 0;        // 免扣融合只免 35 料，不再白送 15 料

        EditorUtility.SetDirty(fg);
        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene, ScenePath);

        Debug.Log("[Q2-TUNE] triggerMat=" + fg.triggerMat.ToString("F1")
            + " escapeKills=" + fg.escapeKills
            + " escapeAmmo=" + fg.escapeAmmo
            + " recoverMat=" + fg.recoverMat.ToString("F1")
            + " enterHold=" + fg.enterHoldSeconds.ToString("F1")
            + " minFight=" + fg.minFightSeconds.ToString("F1")
            + " freeFusionAmmo=" + fg.freeFusionAmmo
            + " 场景保存=" + ok);
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
