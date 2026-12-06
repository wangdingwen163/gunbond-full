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

    // 【S3·B18】每个持有者的「拿到手的时间」+ 是否已经报过「拿太久」。
    //   漏 Release 现在的表现是「整局静默冻结」，只有在事后翻日志时才知道谁忘了还；
    //   有这张表就能在冻结 60 秒时自己打一行警告，把静默故障变成可检索的日志。
    static readonly System.Collections.Generic.Dictionary<string, float> since =
        new System.Collections.Generic.Dictionary<string, float>();
    static readonly System.Collections.Generic.HashSet<string> warned =
        new System.Collections.Generic.HashSet<string>();

    const float WarnAfterSec = 60f;

    public static int Count { get { return holders.Count; } }
    public static bool IsPaused { get { return holders.Count > 0; } }

    /// <summary>【v0.2gh】诊断用：某个持有者现在是不是捏着暂停（探针/日志口径）。</summary>
    public static bool Has(string owner)
    {
        return !string.IsNullOrEmpty(owner) && holders.Contains(owner);
    }

    public static void Acquire(string owner)
    {
        if (string.IsNullOrEmpty(owner)) return;
        if (holders.Add(owner))
        {
            since[owner] = Time.realtimeSinceStartup;
            warned.Remove(owner);
            EnsureWatchdog();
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
            since.Remove(owner);
            warned.Remove(owner);
            Apply();
            Debug.Log("[PAUSE] -" + owner + " → " + holders.Count + " 个持有者"
                + " ｜ " + Dump());
        }
    }

    /// <summary>强制恢复：场景重载 / 测试脚手架用。会清空所有持有者。</summary>
    public static void ForceResume(string why)
    {
        string who = Dump();   // 【S3·N2】先记下「清掉的是谁」，否则查不出是谁忘了 Release
        holders.Clear();
        since.Clear();
        warned.Clear();
        Time.timeScale = 1f;
        Debug.Log("[PAUSE] 强制恢复（" + why + "）｜清掉：" + who + "｜当前：" + Dump());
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

    // ---------------- 看门狗：谁捏着暂停超过 60 秒 ----------------
    class Watchdog : MonoBehaviour
    {
        float nextCheck;

        void Update()
        {
            if (Time.realtimeSinceStartup < nextCheck) return;
            nextCheck = Time.realtimeSinceStartup + 5f;

            if (holders.Count == 0) return;
            foreach (var h in holders)
            {
                float t0;
                if (!since.TryGetValue(h, out t0)) continue;
                if (warned.Contains(h)) continue;
                float held = Time.realtimeSinceStartup - t0;
                if (held < WarnAfterSec) continue;
                warned.Add(h);
                Debug.LogWarning("[PAUSE] 持有者 \"" + h + "\" 已经捏着暂停 " + held.ToString("F0")
                    + "s 没还 —— 很可能漏了 Release（当前：" + Dump() + "）");
            }
        }
    }

    static void EnsureWatchdog()
    {
        if (Time.realtimeSinceStartup < 2f) return;   // 开局加载期别建
        var go = GameObject.Find("PauseHubWatchdog");
        if (go != null) return;
        go = new GameObject("PauseHubWatchdog");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Watchdog>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset() { holders.Clear(); since.Clear(); warned.Clear(); }
}
