using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>右上角分数显示。
///
/// 【v0.2dv】方案 B 收紧：
///   - 整体按 0.78 缩小：246x58 -> 高 46、切角 10、数字 30->24、标签 10->8
///   - 面板宽度改为**按内容自适应**：12 + 标签宽 + 12 + 数字宽 + 12
///     （原来固定 246，分数是 0 或三位数时，标签与数字之间会空出一大片）
///   - 标签与数字间距固定 12px，不再随位数变
///   - 其余保持：切角板 + 1px 金内描边 + 金色短线，无新增美术资源
/// </summary>
public class ScoreBoard : MonoBehaviour
{
    public static ScoreBoard instance;   // ★ 单例
    public static int scroes = 0;        // ★ 分数
    public Text scroestext;              // ★ 分数文本

    const float PlateH = 46f;
    const float Cut = 10f;
    const float PadL = 12f;      // 标签左边距
    const float PadR = 12f;      // 数字右边距
    const float Inner = 12f;     // 标签与数字之间的固定间距
    const int NumSize = 24;
    const int LabSize = 8;
    // 【2026-11-27】中文模式原来也显示 S C O R E（鼎文反馈混英文）→ 中文「得 分」
    static string LabText { get { return L.IsEN ? "S C O R E" : "得 分"; } }

    RectTransform plateRt;
    Image plateImg;
    Text label;
    RectTransform labelRt, tickRt;
    bool built;

    void Awake()
    {
        instance = this;

        // 【P3-14c】顶部防重叠：score 原来 anchor=(0.5,1)、y=-55，和关卡 HUD 的
        //   Wave(y=-24,h46) / Remain(y=-66,h30) 三段相压。改为右上角独立占位。
        if (scroestext == null) return;

        RectTransform rt = scroestext.rectTransform;

        // ---- 切角底板 ----
        var plateGo = new GameObject("ScorePlate", typeof(RectTransform));
        plateRt = plateGo.GetComponent<RectTransform>();
        plateRt.SetParent(rt.parent, false);
        plateRt.anchorMin = plateRt.anchorMax = new Vector2(1f, 1f);
        plateRt.pivot = new Vector2(1f, 1f);
        plateRt.anchoredPosition = new Vector2(-10f, -70f);   // 紧贴「暂停 Esc」下方
        plateRt.sizeDelta = new Vector2(160f, PlateH);
        plateRt.SetSiblingIndex(Mathf.Max(0, rt.GetSiblingIndex()));

        plateImg = plateGo.AddComponent<Image>();
        plateImg.sprite = CutPlateSprite(160, (int)PlateH, (int)Cut);
        plateImg.color = Color.white;
        plateImg.raycastTarget = false;

        // ---- 左上小标签 ----
        var labGo = new GameObject("ScoreLabel", typeof(RectTransform));
        labelRt = labGo.GetComponent<RectTransform>();
        labelRt.SetParent(plateRt, false);
        labelRt.anchorMin = labelRt.anchorMax = new Vector2(0f, 1f);
        labelRt.pivot = new Vector2(0f, 1f);
        labelRt.anchoredPosition = new Vector2(PadL, -8f);
        labelRt.sizeDelta = new Vector2(60f, 12f);
        label = labGo.AddComponent<Text>();
        label.font = CjkFont.Get();
        label.fontSize = LabSize;
        label.text = LabText;
        label.color = new Color(0.46f, 0.48f, 0.53f, 1f);
        label.alignment = TextAnchor.MiddleLeft;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.supportRichText = false;

        // ---- 标签下的金色短线（宽度跟随标签）----
        var tickGo = new GameObject("ScoreTick", typeof(RectTransform));
        tickRt = tickGo.GetComponent<RectTransform>();
        tickRt.SetParent(plateRt, false);
        tickRt.anchorMin = tickRt.anchorMax = new Vector2(0f, 1f);
        tickRt.pivot = new Vector2(0f, 1f);
        tickRt.anchoredPosition = new Vector2(PadL, -22f);
        tickRt.sizeDelta = new Vector2(46f, 1f);
        var tick = tickGo.AddComponent<Image>();
        tick.color = new Color(0.91f, 0.77f, 0.45f, 0.45f);
        tick.raycastTarget = false;

        // ---- 数字：挪进面板，右对齐、垂直居中 ----
        rt.SetParent(plateRt, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-PadR, -1f);
        rt.sizeDelta = new Vector2(200f, 34f);

        scroestext.alignment = TextAnchor.MiddleRight;
        scroestext.font = CjkFont.Get();
        scroestext.fontSize = NumSize;
        scroestext.fontStyle = FontStyle.Bold;
        scroestext.color = new Color(0.96f, 0.945f, 0.93f, 1f);
        scroestext.horizontalOverflow = HorizontalWrapMode.Overflow;
        scroestext.verticalOverflow = VerticalWrapMode.Overflow;
        scroestext.supportRichText = false;
        scroestext.text = scroes.ToString("N0");

        var sh = scroestext.GetComponent<Shadow>();
        if (sh == null) sh = scroestext.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.75f);
        sh.effectDistance = new Vector2(1f, -1f);

        built = true;
        Layout();
    }

    /// <summary>按当前内容算面板宽度并摆位；宽度没变就什么都不做。</summary>
    void Layout()
    {
        if (!built) return;

        float labW = label.preferredWidth;
        float numW = scroestext.preferredWidth;
        float W = PadL + labW + Inner + numW + PadR;
        W = Mathf.Clamp(W, 74f, 260f);

        if (Mathf.Abs(plateRt.sizeDelta.x - W) > 0.5f)
        {
            plateRt.sizeDelta = new Vector2(W, PlateH);
            plateImg.sprite = CutPlateSprite(Mathf.RoundToInt(W), (int)PlateH, (int)Cut);
        }

        labelRt.sizeDelta = new Vector2(Mathf.Ceil(labW) + 2f, 12f);
        tickRt.sizeDelta = new Vector2(Mathf.Ceil(labW), 1f);

        Dbg.Log("[SCORE] 切角板 " + Mathf.Ceil(W) + "x" + PlateH
            + " · 标签宽 " + labW.ToString("F0")
            + " · 数字宽 " + numW.ToString("F0")
            + " · 间距 " + Inner + " · 字号 " + NumSize);
    }

    static readonly Dictionary<int, Sprite> plateCache = new Dictionary<int, Sprite>();

    /// <summary>切角板：右上/左下切 cut px，深底 + 1px 金色内描边（3x3 超采样，按宽度缓存）。</summary>
    static Sprite CutPlateSprite(int W, int H, int cut)
    {
        Sprite cached;
        if (plateCache.TryGetValue(W, out cached) && cached != null) return cached;

        float c = cut;
        Vector2[] poly =
        {
            new Vector2(0f, c),
            new Vector2(c, 0f),
            new Vector2(W, 0f),
            new Vector2(W, H - c),
            new Vector2(W - c, H),
            new Vector2(0f, H),
        };

        Color fill = new Color(0.035f, 0.047f, 0.067f, 0.80f);
        Color edge = new Color(0.910f, 0.769f, 0.451f, 0.55f);

        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                int inCnt = 0;
                for (int sy = 0; sy < 3; sy++)
                {
                    for (int sx = 0; sx < 3; sx++)
                    {
                        if (InsidePoly(poly, new Vector2(x + (sx + 0.5f) / 3f, y + (sy + 0.5f) / 3f))) inCnt++;
                    }
                }
                if (inCnt == 0) { px[row + x] = new Color32(0, 0, 0, 0); continue; }
                float cover = inCnt / 9f;

                float d = DistToPoly(poly, new Vector2(x + 0.5f, y + 0.5f));
                Color cc;
                if (d <= 1.15f)
                {
                    float k = Mathf.Clamp01(1.15f - d);
                    cc = new Color(edge.r, edge.g, edge.b, edge.a * cover * (0.45f + 0.55f * k));
                }
                else
                {
                    cc = new Color(fill.r, fill.g, fill.b, fill.a * cover);
                }
                px[row + x] = cc;
            }
        }

        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.name = "T_ScoreCutPlate";
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var sp = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        plateCache[W] = sp;
        return sp;
    }

    static bool InsidePoly(Vector2[] poly, Vector2 p)
    {
        bool inside = false;
        int n = poly.Length;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            if (((poly[i].y > p.y) != (poly[j].y > p.y)) &&
                (p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x))
                inside = !inside;
        }
        return inside;
    }

    static float DistToPoly(Vector2[] poly, Vector2 p)
    {
        float best = float.MaxValue;
        int n = poly.Length;
        for (int i = 0; i < n; i++)
        {
            Vector2 a = poly[i], b = poly[(i + 1) % n];
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(0.0001f, ab.sqrMagnitude));
            float d = Vector2.Distance(p, a + ab * t);
            if (d < best) best = d;
        }
        return best;
    }

    void Update()
    {
        if (scroestext == null) return;
        string t = scroes.ToString("N0");
        if (scroestext.text != t)
        {
            scroestext.text = t;
            Layout();
        }
    }

    public void AddScore(int value)
    {
        scroes += value;
    }
}
