using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>【S2 · 2026-11-23】游戏内中英双语运行时。
///
/// 设计取舍（为什么不装 com.unity.localization）：
///   1. 工程里 870 条玩家可见中文散在 68 个文件，装包 + 建 String Table + 改所有引用，
///      成本远高于一个 100 行的查表器；
///   2. 用「中文原文当 key」：调用处写 L.T("弹药枯竭")，英文表按中文反查。
///      - 不需要给 870 条起 key；
///      - 没翻译的串自动回落中文，不会出现空白；
///      - 中文改了英文会失配 —— 用 L.Missing() 出报表来兜。
///   3. 表放 Resources/Data/LangEN.txt（TSV：中文 \t English），不改代码就能补翻译。
///
/// 用法：
///   L.T("原文")                      —— 纯文本
///   L.T("第 {0} 层", lv)              —— 带格式，中文原文里要有 {0}
///   L.Current / L.SetLang(L.Lang.EN)         —— 查询 / 切换（会写存档并广播）
/// </summary>
public static class L
{
    public enum Lang { ZH = 0, EN = 1 }

    const string ResourcePath = "Data/LangEN";

    static Lang current = Lang.ZH;
    static Dictionary<string, string> en;
    static readonly HashSet<string> missing = new HashSet<string>();
    static bool loaded;

    /// <summary>语言切换后触发：UI 面板可以挂在这里重建文案。</summary>
    public static event System.Action OnChanged;

    public static Lang Current
    {
        get { EnsureLoaded(); return current; }
    }

    public static bool IsEN { get { return Current == Lang.EN; } }

    // ============================================================
    // 生命周期
    // ============================================================

    static void EnsureLoaded()
    {
        if (loaded) return;
        loaded = true;

        // 1) 环境变量优先（无头验证 / 强制英文截图）
        string env = System.Environment.GetEnvironmentVariable("GB_LANG");
        if (!string.IsNullOrEmpty(env))
        {
            current = env.StartsWith("en", System.StringComparison.OrdinalIgnoreCase) ? Lang.EN : Lang.ZH;
        }
        else
        {
            // 2) 【S3 · 语言 B】玩家亲手选过 → 用存档里的；没选过 → 按系统语言自动判断。
            //   动机：英文玩家第一次启动看到的全是中文，而当时唯一的语言开关藏在暂停面板里
            //   （要先进游戏按 Esc）—— 等于没有入口。系统是英文就直接给英文，代价为零。
            try
            {
                if (SettingsManager.LangChosen)
                {
                    current = SettingsManager.Language == 1 ? Lang.EN : Lang.ZH;
                }
                else
                {
                    current = DetectSystemLang();
                    Debug.Log("[L] 未选过语言 → 按系统语言 " + Application.systemLanguage + " 判定为 " + current);
                }
            }
            catch { current = Lang.ZH; }
        }

        LoadTable();
        Debug.Log("[L] 语言 = " + current + " 英文条目 = " + (en != null ? en.Count : 0));
    }

    /// <summary>系统语言是不是中文：是→中文，其余一律英文（英文是国际默认，比给西语玩家中文强）。</summary>
    static Lang DetectSystemLang()
    {
        try
        {
            SystemLanguage sl = Application.systemLanguage;
            if (sl == SystemLanguage.ChineseSimplified || sl == SystemLanguage.ChineseTraditional)
                return Lang.ZH;
            return Lang.EN;
        }
        catch { return Lang.ZH; }
    }

    static void LoadTable()
    {
        en = new Dictionary<string, string>(1024);
        TextAsset ta = null;
        try { ta = Resources.Load<TextAsset>(ResourcePath); }
        catch { ta = null; }

        if (ta == null)
        {
            Debug.LogWarning("[L] 找不到 Resources/" + ResourcePath + ".txt，英文表为空（全部回落中文）");
            return;
        }

        string[] lines = ta.text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string ln = lines[i];
            if (string.IsNullOrEmpty(ln) || ln[0] == '#') continue;
            int tab = ln.IndexOf('\t');
            if (tab <= 0) continue;
            string zh = Unescape(ln.Substring(0, tab));
            string tr = Unescape(ln.Substring(tab + 1).TrimEnd('\r'));
            if (string.IsNullOrEmpty(zh) || string.IsNullOrEmpty(tr)) continue;
            en[zh] = tr;
        }
    }

    // 表里用 \n \t \\ 表示特殊字符，避免 TSV 被撑断
    static string Unescape(string s)
    {
        if (s.IndexOf('\\') < 0) return s;
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                char c = s[++i];
                if (c == 'n') sb.Append('\n');
                else if (c == 't') sb.Append('\t');
                else if (c == '\\') sb.Append('\\');
                else { sb.Append('\\'); sb.Append(c); }
            }
            else sb.Append(s[i]);
        }
        return sb.ToString();
    }

    // ============================================================
    // 查表
    // ============================================================

    /// <summary>把中文原文翻成当前语言；没有译文则原样返回中文。</summary>
    public static string T(string zh)
    {
        if (string.IsNullOrEmpty(zh)) return zh;
        if (Current != Lang.EN) return zh;
        string tr;
        if (en != null && en.TryGetValue(zh, out tr) && !string.IsNullOrEmpty(tr)) return tr;
        if (missing.Add(zh) && missing.Count <= 200)
            Debug.LogWarning("[L] 缺英文：" + zh);
        return zh;
    }

    /// <summary>【S3·i18n-2】给「可能已经被翻过」的串用：还是中文才查表，已是英文原样返回。
    ///   存在的理由：副标题 / 层名 / 休整说明这些串由上游决定是否已本地化，
    ///   直接 L.T(英文) 会查不到 → 回落原文（显示没错）但会刷一条假「缺英文」日志，把真问题洗掉。</summary>
    public static string T1(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        return HasCjk(s) ? T(s) : s;
    }

    public static bool HasCjk(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            if (c >= '\u4e00' && c <= '\u9fff') return true;
        }
        return false;
    }

    public static string T(string zh, params object[] args)
    {
        string fmt = T(zh);
        if (args == null || args.Length == 0) return fmt;
        try { return string.Format(fmt, args); }
        catch { return fmt; }   // 占位符写错不要炸 UI
    }

    // ============================================================
    // 切换
    // ============================================================

    public static void SetLang(Lang lang)
    {
        EnsureLoaded();
        if (current == lang) return;
        current = lang;
        try { SettingsManager.SetLanguage((int)lang); } catch { }
        // 已经报过的缺译不再重复刷屏
        missing.Clear();
        Debug.Log("[L] 切换到 " + lang);
        if (OnChanged != null) OnChanged();
    }

    public static void Toggle()
    {
        SetLang(IsEN ? Lang.ZH : Lang.EN);
    }

    /// <summary>当前缺失的英文条目（验收用：英文模式下应为 0）。</summary>
    public static int MissingCount { get { return missing.Count; } }
    public static IEnumerable<string> MissingList { get { return missing; } }
    public static int TableCount { get { EnsureLoaded(); return en != null ? en.Count : 0; } }
}
