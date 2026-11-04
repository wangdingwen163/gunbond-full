using UnityEngine;

/// <summary>【v0.2dc】全局暂停收口：`Time.timeScale` 的唯一写入者。
///
/// 背景：暂停原来散落在 6 个 UI 里各写各的（休整 / 暂停菜单 / 结算 / 三选一 / 选枪 / 封面），
///   只要有一条路径没配对（比如 `ChooseIntermission` 被直调、或融合教学弹窗被外部关掉），
///   时间就永久停在 0 —— 实测已经出过「面板关了但准备倒计时不走」的卡死。
///
/// 规则：谁需要暂停就 `Acquire(owner)`，结束时 `Release(owner)`。
///   多个持有者同时存在时仍然保持暂停，最后一个释放才恢复 `timeScale = 1`。
///   所有者用字符串（跨场景安全，不持有对象引用）。
/// </summary>
public static class PauseHub
{
    static readonly System.Collections.Generic.HashSet<string> holders =
        new System.Collections.Generic.HashSet<string>();

    public static int Count { get { return holders.Count; } }
    public static bool IsPaused { get { return holders.Count > 0; } }

    public static void Acquire(string owner)
    {
        if (string.IsNullOrEmpty(owner)) return;
        if (holders.Add(owner))
        {
            Apply();
            Debug.Log("[PAUSE] +" + owner + " → " + holders.Count + " 个持有者"
                + " ｜ " + Dump());
        }
    }

    public static void Release(string owner)
    {
        if (string.IsNullOrEmpty(owner)) return;
        if (holders.Remove(owner))
        {
            Apply();
            Debug.Log("[PAUSE] -" + owner + " → " + holders.Count + " 个持有者"
                + " ｜ " + Dump());
        }
    }

    /// <summary>强制恢复：场景重载 / 测试脚手架用。会清空所有持有者。</summary>
    public static void ForceResume(string why)
    {
        holders.Clear();
        Time.timeScale = 1f;
        Debug.Log("[PAUSE] 强制恢复（" + why + "）");
    }

    static void Apply()
    {
        Time.timeScale = holders.Count > 0 ? 0f : 1f;
    }

    static string Dump()
    {
        if (holders.Count == 0) return "无";
        var sb = new System.Text.StringBuilder();
        foreach (var h in holders) { if (sb.Length > 0) sb.Append(","); sb.Append(h); }
        return sb.ToString();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { holders.Clear(); }
}
