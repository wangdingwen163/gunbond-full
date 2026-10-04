using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 【P2-C3】融合图鉴的记录层。
///
/// 为什么需要：30 条融合一局只会碰到 2~4 条，玩家**不知道自己错过了多少** →
/// 没有"再试一条"的动机。图鉴把"还有 24 条没见过"变成看得见的钩子。
///
/// 存储：PlayerPrefs，键 `gunbond.codex.discovered`，值 = 逗号分隔的 resultId。
///   选 PlayerPrefs 的理由：不需要存档系统、跨"重开一局"保留、
///   删档也只影响这一项，不会牵扯别的东西。
///
/// 注意：内存里有一份缓存，域重载时清空（PlayerPrefs 本身是持久的）。
/// </summary>
public static class FusionCodex
{
    const string Key = "gunbond.codex.discovered";

    static HashSet<string> set;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void DomainReset()
    {
        set = null;
    }

    static void EnsureLoad()
    {
        if (set != null)
            return;

        set = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        string raw = PlayerPrefs.GetString(Key, string.Empty);
        if (string.IsNullOrEmpty(raw))
            return;

        string[] parts = raw.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string s = parts[i].Trim();
            if (s.Length > 0)
                set.Add(s);
        }
    }

    static void Save()
    {
        EnsureLoad();
        PlayerPrefs.SetString(Key, string.Join(",", set));
        PlayerPrefs.Save();
    }

    /// <summary>这条融合是否已发现。</summary>
    public static bool Has(string resultId)
    {
        if (string.IsNullOrEmpty(resultId))
            return false;
        EnsureLoad();
        return set.Contains(resultId);
    }

    /// <summary>标记为已发现。返回 true 表示这是**第一次**发现（可用于后续做"新发现"提示）。</summary>
    public static bool Mark(string resultId)
    {
        if (string.IsNullOrEmpty(resultId))
            return false;
        EnsureLoad();
        if (!set.Add(resultId))
            return false;
        Save();
        return true;
    }

    /// <summary>已发现数量。</summary>
    public static int Count
    {
        get
        {
            EnsureLoad();
            return set.Count;
        }
    }

    /// <summary>清空（调试面板/自测用）。</summary>
    public static void Reset()
    {
        set = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        PlayerPrefs.SetString(Key, string.Empty);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// 图鉴总条目数 = 配方条数。故意用 recipes 而不是 weapons，
    /// 免得以后加了"非融合武器"把分母算错。
    /// </summary>
    public static int Total(WeaponDatabase db)
    {
        return db != null && db.recipes != null ? db.recipes.Count : 0;
    }
}
