using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【P4-13 · 2026-11-09】全站 UI 设计令牌（单一事实源）。
///
/// 设计口径（鼎文 2026-11-09 拍板）：**冷蓝灰底 + 暖金边**。
///   以前底色是土黄灰（0.20,0.20,0.235），压在暖色地砖上显脏、金边跳不出来。
///   现在底色改冷蓝灰，金是唯一的暖色 —— 全站只有两个色系，靠明度分层。
///
/// 三个语义角色（同名动作在任何面板取同一角色 —— 鼎文要求「退出游戏」到处一样）：
///   Primary   金底深字     开始游戏 / 再战一局 / 购买
///   Secondary 深底金细边   图鉴 / 军械库 / 继续 / 返回
///   Quiet     更暗 + 弱边  操作说明 / 返回封面 / 暂不合成
///   Danger    Quiet + 左侧暗红 3px 标记   退出游戏（不靠颜色喊，靠记号）
///
/// 三档强度：GB_THEME=A|B|C（Soft 0.30α/1px · Mid 0.48α/1.5px · Strong 0.68α/2px）
/// 用法：UITheme.StyleButton(btn, img, UITheme.Kind.Secondary);
/// </summary>
public static class UITheme
{
    public enum Kind { Primary, Secondary, Quiet, Danger }

    // ---------------------------------------------------------------- 强度档
    static int vIdx = -1;
    public static int V
    {
        get
        {
            if (vIdx < 0)
            {
                string s = System.Environment.GetEnvironmentVariable("GB_THEME");
                vIdx = (s == "A" || s == "a") ? 0 : ((s == "C" || s == "c") ? 2 : 1);
            }
            return vIdx;
        }
    }
    public static string VName { get { return V == 0 ? "A-Soft" : (V == 2 ? "C-Strong" : "B-Mid"); } }

    // ---------------------------------------------------------------- 冷蓝灰底色阶
    public static readonly Color BgInk = new Color(0.043f, 0.055f, 0.075f, 0.94f);      // 弹窗最底
    public static readonly Color BgCard = new Color(0.082f, 0.102f, 0.133f, 0.94f);     // 卡片 #151A22
    public static readonly Color BgButton = new Color(0.110f, 0.133f, 0.188f, 0.96f);   // 按钮 #1C2230
    public static readonly Color BgButtonHot = new Color(0.149f, 0.188f, 0.255f, 0.98f);// 悬停 #263041
    public static readonly Color BgQuiet = new Color(0.075f, 0.090f, 0.115f, 0.96f);    // 更暗
    public static readonly Color BgPlate = new Color(0.000f, 0.000f, 0.000f, 0.62f);    // 血条底槽
    public static readonly Color DangerTick = new Color(0.478f, 0.169f, 0.141f, 0.95f); // 退出游戏左侧记号

    // ---------------------------------------------------------------- 暖金 / 文本
    public static readonly Color Gold = new Color(0.980f, 0.800f, 0.420f, 1.00f);
    public static readonly Color GoldBright = new Color(1.000f, 0.860f, 0.420f, 1.00f);
    public static readonly Color GoldDeep = new Color(0.851f, 0.620f, 0.220f, 1.00f);

    public static readonly Color TextPrimary = new Color(0.945f, 0.950f, 0.960f, 1f);
    public static readonly Color TextSecondary = new Color(0.690f, 0.720f, 0.760f, 1f);
    public static readonly Color TextMuted = new Color(0.500f, 0.530f, 0.570f, 1f);
    public static readonly Color TextOnGold = new Color(0.110f, 0.090f, 0.040f, 1f);

    // ---------------------------------------------------------------- 边 / 圆角
    public static float EdgeAlpha { get { return V == 0 ? 0.30f : (V == 2 ? 0.68f : 0.48f); } }
    public static float EdgeWidth { get { return V == 0 ? 1.0f : (V == 2 ? 2.0f : 1.5f); } }
    public static Color Edge { get { return new Color(GoldDeep.r, GoldDeep.g, GoldDeep.b, EdgeAlpha); } }

    public const float RadiusBtn = 8f;   // 小圆弧角（鼎文：不要直角也不要胶囊）
    public const float RadiusS = 6f;
    public const float RadiusM = 10f;
    public const float RadiusL = 14f;

    // ---------------------------------------------------------------- 字阶
    public const int FontHero = 44;
    public const int FontTitle = 36;
    public const int FontH1 = 28;
    public const int FontH2 = 24;
    public const int FontBody = 20;
    public const int FontSmall = 17;
    public const int FontTiny = 15;

    // ---------------------------------------------------------------- 间距
    public const float Space4 = 4f;
    public const float Space8 = 8f;
    public const float Space12 = 12f;
    public const float Space16 = 16f;
    public const float Space24 = 24f;
    public const float Space32 = 32f;

    // ---------------------------------------------------------------- 圆角图（九宫格）
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Rounded(int w, int h, float radius)
    {
        int r = Mathf.Clamp(Mathf.RoundToInt(radius), 2, 32);
        string key = r + "x" + Mathf.Max(8, w) + "x" + Mathf.Max(8, h);
        Sprite sp;
        if (cache.TryGetValue(key, out sp) && sp != null) return sp;

        int size = r * 2 + 2;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = 0f, dy = 0f;
                if (x < r) dx = r - (x + 0.5f); else if (x >= size - r) dx = (x + 0.5f) - (size - r);
                if (y < r) dy = r - (y + 0.5f); else if (y >= size - r) dy = (y + 0.5f) - (size - r);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(r - d + 0.5f);
                px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();

        float b = r + 1;
        sp = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        cache[key] = sp;
        return sp;
    }

    // ---------------------------------------------------------------- 卡片
    public static void Card(Image img, float radius, Color bg)
    {
        if (img == null) return;
        img.sprite = Rounded(64, 64, radius);
        img.type = Image.Type.Sliced;
        img.color = bg;

        var ol = img.GetComponent<Outline>();
        if (ol == null) ol = img.gameObject.AddComponent<Outline>();
        ol.effectColor = Edge;
        ol.effectDistance = new Vector2(EdgeWidth, -EdgeWidth);
    }

    public static void Card(GameObject go, float radius, Color bg)
    {
        if (go == null) return;
        var img = go.GetComponent<Image>();
        if (img == null) img = go.AddComponent<Image>();
        Card(img, radius, bg);
    }

    /// <summary>按钮 = 圆角 + 语义角色底色 + 金边 + 顶部 1px 高光 + 悬停上浮。</summary>
    public static void StyleButton(Button btn, Image img, Kind kind)
    {
        if (img == null) return;

        float radius = RadiusBtn;
        Color bg;
        Color textCol = TextPrimary;
        switch (kind)
        {
            case Kind.Primary:
                bg = new Color(GoldDeep.r * 0.92f, GoldDeep.g * 0.92f, GoldDeep.b * 0.92f, 0.98f);
                textCol = TextOnGold;
                break;
            case Kind.Quiet:
                bg = BgQuiet;
                textCol = TextSecondary;
                break;
            case Kind.Danger:
                bg = BgQuiet;
                textCol = TextSecondary;
                break;
            default:
                bg = BgButton;
                break;
        }

        img.sprite = Rounded(64, 64, radius);
        img.type = Image.Type.Sliced;
        img.color = bg;

        var ol = img.GetComponent<Outline>();
        if (ol == null) ol = img.gameObject.AddComponent<Outline>();
        if (kind == Kind.Primary)
        {
            ol.effectColor = new Color(1f, 0.90f, 0.60f, 0.85f);
            ol.effectDistance = new Vector2(EdgeWidth, -EdgeWidth);
        }
        else
        {
            ol.effectColor = Edge;
            ol.effectDistance = new Vector2(EdgeWidth, -EdgeWidth);
        }

        // 顶部 1px 高光（“可弹出感”的一半；另一半是 hover 上浮）
        TopHighline(img.transform, kind == Kind.Primary ? 0.22f : 0.10f);

        if (btn == null) return;
        btn.targetGraphic = img;
        var c = btn.colors;
        c.normalColor = Color.white;
        c.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
        c.selectedColor = new Color(1.10f, 1.10f, 1.10f, 1f);
        c.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        btn.colors = c;

        UISelBar.Attach(btn.gameObject, kind == Kind.Danger ? DangerTick : Gold);
        UIHoverPop.Attach(btn.gameObject);
    }

    /// <summary>共用色板（结算 / 军械库同源，GB_*_COLOR=1..6 选）。</summary>
    public struct Pal
    {
        public Color bg, accent, text, dim;
    }

    public static Pal Palette(int n)
    {
        Pal p = new Pal();
        switch (n)
        {
            case 2:
                p.bg = new Color(0.078f, 0.086f, 0.102f, 0.96f);
                p.accent = new Color(0.784f, 0.804f, 0.831f, 1f);
                p.text = new Color(0.941f, 0.945f, 0.953f, 1f);
                p.dim = new Color(0.478f, 0.502f, 0.537f, 1f);
                break;
            case 3:
                p.bg = new Color(0.043f, 0.102f, 0.110f, 0.96f);
                p.accent = new Color(0.435f, 0.839f, 0.784f, 1f);
                p.text = new Color(0.894f, 0.957f, 0.945f, 1f);
                p.dim = new Color(0.361f, 0.588f, 0.557f, 1f);
                break;
            case 4:
                p.bg = new Color(0.078f, 0.063f, 0.129f, 0.96f);
                p.accent = new Color(0.706f, 0.612f, 0.910f, 1f);
                p.text = new Color(0.929f, 0.910f, 0.973f, 1f);
                p.dim = new Color(0.494f, 0.447f, 0.616f, 1f);
                break;
            case 5:
                p.bg = new Color(0.055f, 0.098f, 0.075f, 0.96f);
                p.accent = new Color(0.525f, 0.851f, 0.643f, 1f);
                p.text = new Color(0.902f, 0.961f, 0.918f, 1f);
                p.dim = new Color(0.396f, 0.588f, 0.463f, 1f);
                break;
            case 6:
                p.bg = new Color(0.043f, 0.043f, 0.047f, 0.97f);
                p.accent = new Color(0.960f, 0.960f, 0.960f, 1f);
                p.text = new Color(0.930f, 0.930f, 0.930f, 1f);
                p.dim = new Color(0.545f, 0.545f, 0.545f, 1f);
                break;
            default:
                p.bg = new Color(0.055f, 0.082f, 0.120f, 0.96f);
                p.accent = new Color(0.612f, 0.769f, 0.894f, 1f);
                p.text = new Color(0.902f, 0.933f, 0.965f, 1f);
                p.dim = new Color(0.431f, 0.553f, 0.659f, 1f);
                break;
        }
        return p;
    }

    /// <summary>动作名 → 语义角色（全站同名按钮必须取同一角色）。</summary>
    public static Kind KindOf(string label)
    {
        if (string.IsNullOrEmpty(label)) return Kind.Secondary;
        if (label.Contains("重新开始")) return Kind.Secondary;   // 「重新开始」= 次级，非金底主按钮
        if (label.Contains("开始") || label.Contains("再战") || label.Contains("解锁")
            || label.Contains("购买") || label.Contains("合成")) return Kind.Primary;
        if (label.Contains("退出")) return Kind.Danger;
        if (label.Contains("返回") || label.Contains("暂不") || label.Contains("操作说明")) return Kind.Quiet;
        return Kind.Secondary;
    }

    /// <summary>兼容旧签名：true = Primary，false = Secondary。</summary>
    public static void StyleButton(Button btn, Image img, bool primary)
    {
        StyleButton(btn, img, primary ? Kind.Primary : Kind.Secondary);
    }

    /// <summary>顶部 1px 高光条（贴在卡片内部上沿）。</summary>
    public static void TopHighline(Transform parent, float alpha)
    {
        if (parent == null) return;
        var t = parent.Find("TopLine");
        GameObject go;
        if (t != null) go = t.gameObject;
        else
        {
            go = new GameObject("TopLine", typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
        }
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.offsetMin = new Vector2(6f, 0f);
        rt.offsetMax = new Vector2(-6f, 0f);
        rt.sizeDelta = new Vector2(rt.sizeDelta.x, 1f);
        rt.anchoredPosition = new Vector2(0f, -1f);
        var img = go.GetComponent<Image>();
        img.color = new Color(1f, 1f, 1f, alpha);
        img.raycastTarget = false;
    }

    /// <summary>金发丝线。</summary>
    public static Image Hairline(Transform parent, float width, float alpha, string name = "Hair")
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.layer = parent != null ? parent.gameObject.layer : 5;
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, 1f);
        var img = go.GetComponent<Image>();
        img.color = new Color(1f, 0.80f, 0.42f, alpha);
        img.raycastTarget = false;
        return img;
    }
}
