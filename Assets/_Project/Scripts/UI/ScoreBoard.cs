using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>右上角分数显示。
///
/// 【v0.2du】方案 B：RoR2 式切角板
///   - 246x58 面板，右上 / 左下各切 13px（不是圆角，是硬切角）
///   - 深色底 (9,12,17,0.80) + 1px 金色内描边
///   - 左上小标签 "S C O R E"（模拟字距）+ 一条 58px 金色短线
///   - 数字 30px 粗体，右对齐贴内边距 18
///   - 面板与文字都烘焙/绘制在 1600x900 参考分辨率下的 1:1 像素尺寸
/// </summary>
public class ScoreBoard : MonoBehaviour
{
    public static ScoreBoard instance;   // ★ 单例
    public static int scroes = 0;        // ★ 分数
    public Text scroestext;              // ★ 分数文本

    const float PlateW = 246f;
    const float PlateH = 58f;
    const float Cut = 13f;

    void Awake()
    {
        instance = this;

        // 【P3-14c】顶部防重叠：score 原来 anchor=(0.5,1)、y=-55，和关卡 HUD 的
        //   Wave(y=-24,h46) / Remain(y=-66,h30) 三段相压。改为右上角独立占位。
        if (scroestext == null) return;

        RectTransform rt = scroestext.rectTransform;

        // ---- 切角底板（放在文字之前，作为父级）----
        var plateGo = new GameObject("ScorePlate", typeof(RectTransform));
        var prt = plateGo.GetComponent<RectTransform>();
        prt.SetParent(rt.parent, false);
        prt.anchorMin = prt.anchorMax = new Vector2(1f, 1f);
        prt.pivot = new Vector2(1f, 1f);
        prt.anchoredPosition = new Vector2(-10f, -70f);   // 紧贴在「暂停 Esc」(150x48, -16,-16) 下方
        prt.sizeDelta = new Vector2(PlateW, PlateH);
        prt.SetSiblingIndex(Mathf.Max(0, rt.GetSiblingIndex()));

        var pimg = plateGo.AddComponent<Image>();
        pimg.sprite = CutPlateSprite();
        pimg.color = Color.white;
        pimg.raycastTarget = false;

        // ---- 左上小标签：S C O R E（用空格模拟字距）----
        var labGo = new GameObject("ScoreLabel", typeof(RectTransform));
        var lrt = labGo.GetComponent<RectTransform>();
        lrt.SetParent(prt, false);
        lrt.anchorMin = lrt.anchorMax = new Vector2(0f, 1f);
        lrt.pivot = new Vector2(0f, 1f);
        lrt.anchoredPosition = new Vector2(16f, -12f);
        lrt.sizeDelta = new Vector2(150f, 14f);
        var lab = labGo.AddComponent<Text>();
        lab.font = CjkFont.Get();
        lab.fontSize = 10;
        lab.text = "S C O R E";
        lab.color = new Color(0.46f, 0.48f, 0.53f, 1f);
        lab.alignment = TextAnchor.MiddleLeft;
        lab.horizontalOverflow = HorizontalWrapMode.Overflow;
        lab.verticalOverflow = VerticalWrapMode.Overflow;
        lab.raycastTarget = false;
        lab.supportRichText = false;

        // ---- 标签下的金色短线 ----
        var tickGo = new GameObject("ScoreTick", typeof(RectTransform));
        var trt = tickGo.GetComponent<RectTransform>();
        trt.SetParent(prt, false);
        trt.anchorMin = trt.anchorMax = new Vector2(0f, 1f);
        trt.pivot = new Vector2(0f, 1f);
        trt.anchoredPosition = new Vector2(16f, -34f);
        trt.sizeDelta = new Vector2(58f, 1f);
        var tick = tickGo.AddComponent<Image>();
        tick.color = new Color(0.91f, 0.77f, 0.45f, 0.45f);
        tick.raycastTarget = false;

        // ---- 数字：挪进面板，右对齐 ----
        rt.SetParent(prt, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
        rt.pivot = new Vector2(1f, 0.5f);
        rt.anchoredPosition = new Vector2(-18f, -2f);
        rt.sizeDelta = new Vector2(200f, 44f);

        scroestext.alignment = TextAnchor.MiddleRight;
        scroestext.font = CjkFont.Get();
        scroestext.fontSize = 30;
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

        Debug.Log("[SCORE] 切角面板 " + PlateW + "x" + PlateH + " · 切角 " + Cut
            + " · 数字字号 " + scroestext.fontSize
            + " · 文本宽 " + scroestext.preferredWidth.ToString("F0")
            + "（可用 " + (PlateW - 18f - 16f) + "）");
    }

    static Sprite s_plate;

    /// <summary>246x58 切角板：右上/左下切 13px，深底 + 1px 金色内描边（3x3 超采样）。</summary>
    static Sprite CutPlateSprite()
    {
        if (s_plate != null) return s_plate;

        const int W = 246, H = 58;
        float c = Cut;
        // 多边形（y 向上为正）：左下切、右上切
        Vector2[] poly =
        {
            new Vector2(0f, c),                 // 左下切点（上端）
            new Vector2(c, 0f),                 // 左下切点（右端）
            new Vector2(W, 0f),
            new Vector2(W, H - c),              // 右上切点（下端）
            new Vector2(W - c, H),              // 右上切点（左端）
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
                // 3x3 超采样算覆盖率
                int inCnt = 0;
                for (int sy = 0; sy < 3; sy++)
                {
                    for (int sx = 0; sx < 3; sx++)
                    {
                        float px0 = x + (sx + 0.5f) / 3f;
                        float py0 = y + (sy + 0.5f) / 3f;
                        if (InsidePoly(poly, new Vector2(px0, py0))) inCnt++;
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
        s_plate = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        return s_plate;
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
        if (scroestext != null)
            scroestext.text = scroes.ToString("N0");
    }

    public void AddScore(int value)
    {
        scroes += value;
    }
}
