using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【v0.2dz】逐字排版：uGUI 的 Text 没有字距属性，这里按字符拆开自己排。
///
/// 做法：每个非空格字符一个子 Text，位置按 font.GetCharacterInfo 的 advance 累加，
///   外加 spacing。空格只占位、不建对象。
/// 用途：只给「单行标题」用（关卡播报 / 选枪标题 / 首领战）。
///   正文、会折行的描述仍用普通 Text —— 逐字排版不支持换行与省略号。
/// 代价：一行 8~10 个字 → 8~10 个子对象；同字体同材质会被 uGUI 合批，不额外增加 draw call。
/// </summary>
public class SpacedText : MonoBehaviour
{
    public Font font;
    public int fontSize = 32;
    public float spacing = 2f;
    public Color color = new Color(0.961f, 0.937f, 0.882f);
    public FontStyle style = FontStyle.Bold;
    public bool useShadow;
    public bool useOutline;   // 1px 暗描边（亮场景可读性）
    // 【v0.2ej】垂直渐变（逐字按同一高度插值，拼起来是一条连续渐变）
    public bool useGradient;
    public Color gradTop = Color.white;
    public Color gradBottom = Color.gray;

    /// <summary>排完后的真实宽度（含字距，不含末尾 spacing）。</summary>
    public float Width { get; private set; }
    public float Height { get { return fontSize * 1.45f; } }
    public string Text { get; private set; }

    RectTransform _rt;

    /// <summary>外部摆放用（MonoBehaviour 没有 rectTransform 属性）。</summary>
    public RectTransform rect
    {
        get
        {
            if (_rt == null) _rt = GetComponent<RectTransform>();
            return _rt;
        }
    }
    readonly List<Text> _pool = new List<Text>();
    readonly List<Outline> _outlines = new List<Outline>();
    readonly List<GradText> _grads = new List<GradText>();

    string _lastText;
    int _lastSize = -1;
    float _lastSpacing = -1f;
    Color _lastColor;
    FontStyle _lastStyle;

    void Awake()
    {
        _rt = GetComponent<RectTransform>();
    }

    public void Configure(int size, float sp, Color c, FontStyle st, bool shadow = false, bool outline = false)
    {
        fontSize = size;
        spacing = sp;
        color = c;
        style = st;
        useShadow = shadow;
        useOutline = outline;
    }

    public void Set(string s)
    {
        s = s ?? "";
        if (s == _lastText && fontSize == _lastSize
            && Mathf.Abs(spacing - _lastSpacing) < 0.01f
            && color == _lastColor && style == _lastStyle) return;

        _lastText = s;
        _lastSize = fontSize;
        _lastSpacing = spacing;
        _lastColor = color;
        _lastStyle = style;
        Rebuild(s);
    }

    /// <summary>【v0.2ej】开渐变：子字的顶点色会乘以 top→bottom 的垂直插值。</summary>
    public void SetGradient(Color top, Color bottom)
    {
        useGradient = true;
        gradTop = top;
        gradBottom = bottom;
        for (int i = 0; i < _grads.Count; i++)
            if (_grads[i] != null) _grads[i].Apply(top, bottom);
    }

    public void SetColor(Color c)
    {
        color = c;
        _lastColor = c;
        for (int i = 0; i < _pool.Count; i++)
            if (_pool[i] != null) _pool[i].color = c;
    }

    float Advance(char c)
    {
        if (font == null) return fontSize;
        font.RequestCharactersInTexture(c.ToString(), fontSize, style);
        CharacterInfo ci;
        if (font.GetCharacterInfo(c, out ci, fontSize, style))
            return Mathf.Max(0f, ci.advance);
        return fontSize;
    }

    void Rebuild(string s)
    {
        Text = s;
        if (_rt == null) _rt = GetComponent<RectTransform>();

        float x = 0f;
        int used = 0;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            float adv = Advance(c);
            if (c != ' ')
            {
                Text t = Get(used);
                used++;
                t.gameObject.SetActive(true);
                t.text = c.ToString();
                t.font = font;
                t.fontSize = fontSize;
                t.fontStyle = style;
                t.color = color;
                var crt = t.rectTransform;
                crt.anchoredPosition = new Vector2(x, 0f);
                crt.sizeDelta = new Vector2(adv + 2f, Height);
            }
            x += adv + spacing;
        }

        for (int i = used; i < _pool.Count; i++)
            if (_pool[i] != null) _pool[i].gameObject.SetActive(false);

        // 描边 / 渐变开关跟着配置走（Configure 可能在 Set 之后被再次调用）
        for (int i = 0; i < _outlines.Count; i++)
            if (_outlines[i] != null) _outlines[i].enabled = useOutline;
        for (int i = 0; i < _grads.Count; i++)
        {
            if (_grads[i] == null) continue;
            if (useGradient) _grads[i].Apply(gradTop, gradBottom);
        }

        Width = s.Length > 0 ? Mathf.Max(0f, x - spacing) : 0f;
        if (_rt != null) _rt.sizeDelta = new Vector2(Mathf.Ceil(Width), Mathf.Ceil(Height));
    }

    Text Get(int i)
    {
        while (_pool.Count <= i)
        {
            var go = new GameObject("c" + _pool.Count, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);

            var t = go.AddComponent<GradText>();
            t.font = font;
            t.alignment = TextAnchor.MiddleLeft;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.supportRichText = false;

            var sh = go.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.62f);
            sh.effectDistance = new Vector2(2f, -2f);
            sh.enabled = useShadow;

            var ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0f, 0f, 0f, 0.45f);
            ol.effectDistance = new Vector2(1f, -1f);
            ol.enabled = useOutline;

            var gt = t as GradText;

            _pool.Add(t);
            _outlines.Add(ol);
            if (gt != null) _grads.Add(gt);
        }
        return _pool[i];
    }
}
