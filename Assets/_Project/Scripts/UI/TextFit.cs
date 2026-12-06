using UnityEngine;
using UnityEngine.UI;

/// <summary>【S2 · 2026-11-25】文案自适应：英文比中文长 30~40%，固定宽 rect 装不下就会画到框外。
///
/// 起因：暂停面板底部提示行 rect 宽 880（比卡片 560 还宽）且 horizontalOverflow=Overflow，
///   中文 555px 刚好没破，英文 732px 直接左出 87px / 右出 85px。
///
/// 关键坑（2026-11-25 实测踩到）：**改完 fontSize 再读 text.preferredWidth 会拿到旧值**。
///   所以量宽不能读组件属性，必须自己按候选字号现算：
///   Text.GetGenerationSettings + 覆写 fontSize → cachedTextGeneratorForLayout.GetPreferredWidth。
///   第一版就是读 preferredWidth，结果告警里写着"字号 11→10 仍是 183px"——宽度根本没变，白缩。
///
/// 用法：
///   TextFit.Fit(t, 520f);                      —— 装不下就缩字号（最低 11）
///   t.fontSize = 16; TextFit.Fit(t, 520f);     —— 换语言后先回原字号，否则会越缩越小
///
/// 约定：
///   · 只缩不裁、不换行 —— 换行要改 rect 高度，会把版式推歪，交给调用方决定；
///   · 缩到 minSize 仍超宽就打 [FIT] 告警并给出实际宽度 —— 这是"文案该改了"的信号，
///     不要靠肉眼在 1080p 截图里找。返回最终宽度，可直接打进日志自证。
/// </summary>
public static class TextFit
{
    /// <summary>按指定字号量一遍单行宽度（不依赖组件当前状态）。</summary>
    public static float Measure(Text t, int size)
    {
        if (t == null) return 0f;
        TextGenerationSettings g = t.GetGenerationSettings(Vector2.zero);
        g.fontSize = size;
        g.horizontalOverflow = HorizontalWrapMode.Overflow;
        g.verticalOverflow = VerticalWrapMode.Overflow;
        g.generateOutOfBounds = true;
        float per = t.pixelsPerUnit > 0f ? t.pixelsPerUnit : 1f;
        return t.cachedTextGeneratorForLayout.GetPreferredWidth(t.text, g) / per;
    }

    public static float Fit(Text t, float maxWidth, int minSize = 11)
    {
        if (t == null || maxWidth <= 0f) return 0f;

        int baseSize = t.fontSize;
        float w0 = Measure(t, baseSize);
        if (w0 <= maxWidth + 0.5f) return w0;

        // 先按比例估一个字号，再逐档回测（字号→宽度不是严格线性）
        int size = Mathf.FloorToInt(baseSize * (maxWidth - 0.5f) / Mathf.Max(1f, w0));
        size = Mathf.Clamp(size, minSize, baseSize);
        while (size > minSize && Measure(t, size) > maxWidth + 0.5f) size--;

        float w1 = Measure(t, size);
        t.fontSize = size;

        if (w1 > maxWidth + 0.5f)
        {
            Debug.LogWarning("[FIT] 仍超宽「" + t.text + "」"
                + w1.ToString("F0") + "px > " + maxWidth.ToString("F0") + "px"
                + "（字号 " + baseSize + "→" + size + "，下限 " + minSize + "）⇒ 该改文案了");
        }
        return w1;
    }
}
