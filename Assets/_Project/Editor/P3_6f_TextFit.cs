// 【R15 2026-10-23】操作说明排版验收：直接问 UnityEngine 文本引擎「这一行要多宽」，
//   不靠截图（batchmode 下 ScreenCapture 不出图）。
//   判定：单行宽度 <= 正文可用宽（318px）= 不会折行。
#if UNITY_EDITOR
using System.Text;
using UnityEditor;
using UnityEngine;

public static class P3_6f_TextFit
{
    static float Width(string text, int size, Font font)
    {
        var gen = new TextGenerator();
        var st = new TextGenerationSettings
        {
            font = font,
            fontSize = size,
            fontStyle = FontStyle.Normal,
            scaleFactor = 1f,
            lineSpacing = 1.15f,
            richText = true,
            textAnchor = TextAnchor.UpperLeft,
            color = Color.white,
            pivot = new Vector2(0, 0),
            generationExtents = new Vector2(4000f, 400f),
            horizontalOverflow = HorizontalWrapMode.Overflow,
            verticalOverflow = VerticalWrapMode.Overflow,
            updateBounds = true,
        };
        return gen.GetPreferredWidth(text, st) / st.scaleFactor;
    }

    [MenuItem("Tools/GUNBOND/R15 操作说明排版验收")]
    public static void Run()
    {
        var font = CjkFont.Get();
        if (font == null) { Debug.Log("[FIT] 拿不到字体"); return; }

        const int SIZE = 17;
        const float BODY_W = 318f;
        var lines = new[]
        {
            "<color=#86C9FF>WASD 移动</color>",
            "<color=#8FE39A>鼠标瞄准（准星指哪打哪）</color>",
            "<color=#FFC178>左键射击</color>",
            "<color=#FFD166>按E 合成第二把枪（材料≥50）</color>",
            "<color=#A8A49C>P 暂停 / Esc 退出</color>",
            "<color=#FFD166>开局 60 材料，开枪会消耗</color>",
            "<color=#8FE39A>击杀掉落材料</color>",
            "<color=#86C9FF>每关结束三选一</color>",
            "<color=#FF8A7A>强化</color> / <color=#8FE39A>补给</color> / <color=#86C9FF>修补</color>",
            "<color=#FF8A7A>强化会同时强化敌人</color>",
            "<color=#FFD166>材料到 50 = 合成一次</color>",
            "<color=#A8A49C>（每把枪能配 3 种结果）</color>",
            "<color=#8FE39A>红心：残血回 5，满血回 10</color>",
            "<color=#A8A49C>满血可超血，会缓慢衰减</color>",
        };

        var sb = new StringBuilder();
        sb.AppendLine("[FIT] 字号=" + SIZE + "  正文可用宽=" + BODY_W + "px");
        int over = 0;
        for (int i = 0; i < lines.Length; i++)
        {
            float w = Width(lines[i], SIZE, font);
            bool ok = w <= BODY_W;
            if (!ok) over++;
            sb.AppendLine("[FIT] " + (ok ? "OK  " : "折行") + " " + w.ToString("0.0") + "px  " + lines[i]);
        }
        sb.AppendLine("[FIT] 超宽行数 = " + over + " -> " + (over == 0 ? "PASS" : "FAIL"));

        // 顺带对比：旧的 20px / 260px 会怎样
        float oldW = Width(lines[3], 20, font);
        sb.AppendLine("[FIT] 对照：同一行 20px = " + oldW.ToString("0.0") + "px（旧可用宽 260px -> "
                      + (oldW > 260f ? "必然折行" : "不折") + "）");

        Debug.Log(sb.ToString());
    }
}
#endif
