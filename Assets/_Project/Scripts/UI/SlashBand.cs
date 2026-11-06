using System.Collections.Generic;
using UnityEngine;

/// <summary>【v0.2dw】斜切冲击带（方案 A 的统一语言）。
///
/// 形制：整幅横向铺满，上下沿带 -16px 斜率，上下各 3px 亮黄边，深底。
/// 为什么放在这里：开波播报、选枪标题都要用同一张带子，避免各画各的。
/// 纯程序化生成，按（带高, 斜率）缓存，不新增美术资源。
/// </summary>
public static class SlashBand
{
    static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();

    /// <summary>带子的总高度 = 带体高 + 斜率（斜率占的是上下沿错开的那一段）。</summary>
    public static int TotalHeight(int bodyH, int skew)
    {
        return bodyH + skew;
    }

    public static Sprite Get(int bodyH, int skew = 16)
    {
        int key = bodyH * 1000 + skew;
        Sprite sp;
        if (cache.TryGetValue(key, out sp) && sp != null) return sp;

        const int W = 1600;
        int H = bodyH + skew;
        var px = new Color32[W * H];

        Color fill = new Color(0.039f, 0.043f, 0.055f, 0.93f);
        Color edge = new Color(1f, 0.84f, 0.25f, 0.92f);

        for (int x = 0; x < W; x++)
        {
            float top = skew * (1f - (float)x / (W - 1));   // 左低右高
            float bot = top + bodyH;
            for (int y = 0; y < H; y++)
            {
                float cy = y + 0.5f;
                float a = Mathf.Min(Mathf.Clamp01(cy - top + 0.5f), Mathf.Clamp01(bot - cy + 0.5f));
                if (a <= 0f) continue;

                Color c = (cy < top + 3f || cy > bot - 3f) ? edge : fill;
                px[y * W + x] = new Color(c.r, c.g, c.b, c.a * a);
            }
        }

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.name = "T_SlashBand_" + bodyH + "_" + skew;
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        cache[key] = sp;
        return sp;
    }

    static Sprite s_hair;

    /// <summary>两端渐隐的金色细线（宽 256、高 2），标题上下各一条。</summary>
    public static Sprite HairFade()
    {
        if (s_hair != null) return s_hair;
        const int W = 256, H = 2;
        var px = new Color32[W * H];
        for (int x = 0; x < W; x++)
        {
            float t = x / (float)(W - 1);
            float k = 1f - Mathf.Abs(t * 2f - 1f);
            byte a = (byte)Mathf.RoundToInt(255f * Mathf.Pow(k, 1.2f));
            for (int y = 0; y < H; y++) px[y * W + x] = new Color32(255, 255, 255, a);
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.name = "T_HairFade";
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        s_hair = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        return s_hair;
    }
}
