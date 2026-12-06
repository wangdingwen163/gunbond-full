using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【S2-b · 2026-11-25】面板级自动本地化：整棵 UI 树扫一遍，把含中文的 Text 登记下来。
///
/// 为什么不用"逐处调 L.T()"：
///   工程里 870 条玩家可见中文，散在 68 个文件。逐处改 = 870 次人工插入，
///   改漏一处就是一处中文残留，而且以后新写的界面还得记得再调一次。
///   改成"面板建完扫一遍"以后：新界面只要 Build 末尾加一行 ApplyAll(根节点)，
///   桌面上有什么文字就自动覆盖什么文字，漏不掉。
///
/// 语义：
///   · 只登记**含中文字符**的 Text —— 纯数字/百分比（"100%"、"0.33"）不碰；
///   · 登记时把当时的中文原文存成 key，之后每次语言变化都用 key 重新查表；
///   · 表里没有的条目回落中文（L.T 的约定），不会出现空白；
///   · 对象被销毁后（换场景/重建面板）下一次 Refresh 自动剔除，不留空引用。
///
/// 不适用：带数字的动态文案（"已解锁 3 把"）—— 中文原文里数字是变量，
///   扫到的快照只对当下那次成立。这类必须在调用处显式写 L.T("已解锁 {0} 把", n)。
/// </summary>
public static class LTexts
{
    class Entry
    {
        public Text t;
        public string zh;
    }

    static readonly List<Entry> all = new List<Entry>(256);
    // 【S2-b】动态文案（带数字/会变）必须显式调 L.T，不能进快照 ——
    //   快照存的是「建面板那一刻的中文」，之后数值一变、或切语言时回写快照，都会写错。
    static readonly HashSet<Text> skip = new HashSet<Text>();
    static bool wired;

    /// <summary>把某个 Text 排除出自动扫描（它的文案自己负责按当前语言重拼）。</summary>
    public static void Exclude(Text t)
    {
        if (t != null) skip.Add(t);
    }

    /// <summary>扫描 root 下所有 Text，登记含中文的，并按当前语言刷一次。</summary>
    public static void ApplyAll(Transform root)
    {
        if (root == null) return;
        if (!wired) { L.OnChanged += Refresh; wired = true; }

        Prune();

        Text[] ts = root.GetComponentsInChildren<Text>(true);
        int added = 0;
        for (int i = 0; i < ts.Length; i++)
        {
            Text t = ts[i];
            if (t == null) continue;
            string s = t.text;
            if (string.IsNullOrEmpty(s) || !HasCjk(s)) continue;
            if (skip.Contains(t)) continue;
            // 【S2-b】SpacedText 把标题拆成"一字一个 Text"来排字距，逐个字登记毫无意义
            //   （而且会写成 112 条单字 key）。拆字由调用方传入已翻译的整句。
            if (t.GetComponentInParent<SpacedText>() != null) continue;
            if (Registered(t)) continue;

            all.Add(new Entry { t = t, zh = s });
            t.text = L.T(s);
            added++;
        }
        if (added > 0)
            Debug.Log("[L] 登记 " + added + " 条文案（" + root.name + "）总登记 " + all.Count);
    }

    /// <summary>【S2-c · 2026-11-25】面板要销毁重建前先「注销」自己这棵树的条目。
    ///   不注销会留下幽灵条目：下一步 Refresh 会拿旧中文去查表，查出“缺译”告警（实际 UI 已经重建好了），
    ///   把真正的缺译洗掉。GunSelect / Codex / Cover 这些“切语言就重建”的面板必须调。</summary>
    public static void Forget(Transform root)
    {
        if (root == null) return;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            Entry e = all[i];
            if (e == null || e.t == null) { all.RemoveAt(i); continue; }
            if (e.t.transform.IsChildOf(root)) all.RemoveAt(i);
        }
    }

    /// <summary>语言变化 → 全部按原文重查。缺译的会回落中文并计入 L.MissingCount。</summary>
    public static void Refresh()
    {
        for (int i = all.Count - 1; i >= 0; i--)
        {
            Entry e = all[i];
            if (e == null || e.t == null) { all.RemoveAt(i); continue; }
            if (skip.Contains(e.t)) { all.RemoveAt(i); continue; }
            // 【S2-c】单个汉字不当 key：打字机式逐字显示会在中途被登记成"一"、"把"这种碎片，
            //   切语言时就会报一堆假缺译。真标签最短也是 2 字（"枪"这种走 TagShort 手动映射）。
            if (e.zh != null && e.zh.Length <= 1) { all.RemoveAt(i); continue; }
            e.t.text = L.T(e.zh);
        }
    }

    static void Prune()
    {
        for (int i = all.Count - 1; i >= 0; i--)
            if (all[i] == null || all[i].t == null) all.RemoveAt(i);
    }

    static bool Registered(Text t)
    {
        for (int i = 0; i < all.Count; i++)
            if (all[i].t == t) return true;
        return false;
    }

    /// <summary>是否含中日韩统一表意文字（U+4E00..U+9FFF）。</summary>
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

    /// <summary>已登记条数（验收用：三个面板加起来应该是可数的几十条）。</summary>
    public static int Count { get { return all.Count; } }

    // ============================================================
    // 【S2-b3 · 2026-11-25】定宽文案体检（GB_FITAUDIT=1 才跑，发布包零开销）
    //
    // 背景：本日连续三次被同一类问题咬 —— “建面板时写中文、事后 ApplyAll 换英文”的文本，
    //   从来没被量过宽度；固定宽的 rect 一装英文就溢出（提示行 732>560、枪名 296>290、取消按钮 310>232）。
    // 做法：把整棵树里**不换行**（Overflow）的 Text 按当前字号现算宽度，超容器就报 [NARROW]；
    //   换行（Wrap）的按需高报 [TALL]。这是给“先翻后量”做验收的尺子，不代替修文案。
    // ============================================================
    public static int ReportOverflow(Transform root, string tag)
    {
        if (root == null) return 0;
        if (System.Environment.GetEnvironmentVariable("GB_FITAUDIT") != "1") return 0;

        Canvas.ForceUpdateCanvases();   // 拉伸锚点的 rect 尺寸要等布局算完才有效
        int bad = 0;
        Text[] ts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < ts.Length; i++)
        {
            Text t = ts[i];
            if (t == null || string.IsNullOrEmpty(t.text)) continue;
            RectTransform rt = t.rectTransform;
            if (rt == null) continue;
            float w = rt.rect.width;
            float h = rt.rect.height;

            if (t.horizontalOverflow == HorizontalWrapMode.Overflow)
            {
                if (w <= 1f) continue;
                float need = TextFit.Measure(t, t.fontSize);
                if (need > w + 1f)
                {
                    bad++;
                    Debug.Log("[NARROW] " + tag + " " + t.name + " 需 " + need.ToString("0")
                        + " > 容器 " + w.ToString("0") + " 字号 " + t.fontSize + "｜" + t.text);
                }
            }
            else if (h > 1f)
            {
                // 【S2-c 2026-11-25】只报「真的多出一行」的：
                //   单行文本的行高（≈1.45 em）本来就可能比设计师给的框高一点点（如 36px 字装 48px 框），
                //   那不是缺陷（Text 是 Overflow 裁切、视觉居中）。拿 68 vs 54 当 TALL 是误报 ——
                //   我第一版就报了 7 条假阳，把真问题洗了。
                float lh = t.fontSize * 1.45f * (t.lineSpacing > 0f ? t.lineSpacing : 1f);
                float needH = t.preferredHeight;
                if (needH > h + lh * 0.9f)
                {
                    bad++;
                    Debug.Log("[TALL] " + tag + " " + t.name + " 需高 " + needH.ToString("0")
                        + " > 容器 " + h.ToString("0") + "（行高 " + lh.ToString("0") + "）｜" + t.text);
                }
            }
        }
        Debug.Log("[FITAUDIT] " + tag + " 问题 " + bad + " 条");

        // 【S3·i18n 终检 · 2026-11-27】GB_I18N=1 且当前是英文时，把整棵树里还残留中日韩字符的
        //   Text 全列出来。这才是「英文模式下画面里还有没有中文」的**唯一可靠判据** ——
        //   运行时日志的 `[L] 缺英文` 只统计走 L.T 的查询，直接赋值的字符串它看不见。
        //   和定宽体检共用同一批面板调用点，所以一次探针就能覆盖 Cover/GunSelect/Fusion/
        //   BuffChoice/Armory/Intermission/Result 七处。
        if (System.Environment.GetEnvironmentVariable("GB_I18N") == "1" && L.IsEN)
            bad += ReportCjk(root, tag);

        // 【2026-11-27】反向检查：GB_ASCII=1 且中文模式 → 揪出「中文里夹英文单词」的 Text。
        //   注意 GB_I18N 只抓「英文模式残留中文」，抓不到这个方向（鼎文实测三选一混 Lv.）。
        if (System.Environment.GetEnvironmentVariable("GB_ASCII") == "1" && !L.IsEN)
            bad += ReportLatin(root, tag);

        return bad;
    }

    /// <summary>中文模式下扫一棵 UI 树：任何含「≥2 连英文字母」的 Text 都算中英混排（键名白名单除外）。</summary>
    public static int ReportLatin(Transform root, string tag)
    {
        if (root == null) return 0;
        int bad = 0;
        Text[] ts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < ts.Length; i++)
        {
            Text t = ts[i];
            if (t == null || string.IsNullOrEmpty(t.text)) continue;
            if (skip.Contains(t)) continue;
            string why = LatinWord(t.text);
            if (why == null) continue;
            bad++;
            Debug.Log("[ASCII] " + tag + " " + t.name + " 含英文「" + why + "」｜" + t.text.Replace("\n", " "));
        }
        Debug.Log("[ASCII] " + tag + " 含英文 " + bad + " 条");
        return bad;
    }

    /// <summary>返回第一个不该出现的英文词（白名单返回 null）。</summary>
    public static string LatinWord(string s)
    {
        var ms = System.Text.RegularExpressions.Regex.Matches(s ?? "", "[A-Za-z]{2,}");
        for (int i = 0; i < ms.Count; i++)
        {
            string w = ms[i].Value.ToUpperInvariant();
            // 手柄/键盘键名与单位白名单：本来就是英文
            if (w == "LB" || w == "RB" || w == "LT" || w == "RT" || w == "LS" || w == "RS") continue;
            if (w == "TAB" || w == "ESC" || w == "WASD" || w == "START" || w == "BACK") continue;
            if (w == "OK" || w == "FPS" || w == "URL") continue;
            return ms[i].Value;
        }
        return null;
    }

    /// <summary>英文模式下扫一棵 UI 树：任何含中文的 Text 都算漏译。</summary>
    public static int ReportCjk(Transform root, string tag)
    {
        if (root == null) return 0;
        int bad = 0;
        Text[] ts = root.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < ts.Length; i++)
        {
            Text t = ts[i];
            if (t == null || string.IsNullOrEmpty(t.text)) continue;
            if (skip.Contains(t)) continue;          // 「中文」芯片这种本来就该是中文的，已显式 Exclude
            if (!L.HasCjk(t.text)) continue;
            bad++;
            Debug.Log("[I18N] " + tag + " " + t.name + " 残留中文｜" + t.text.Replace("\n", " "));
        }
        Debug.Log("[I18N] " + tag + " 残留中文 " + bad + " 条");
        return bad;
    }
}
