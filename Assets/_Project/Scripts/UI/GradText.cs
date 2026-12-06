using UnityEngine;
using UnityEngine.UI;

/// <summary>【v0.2ej】渐变文字（继承 Text，直接改顶点色）。
///
/// 两条路都覆写：uGUI 的 Text 覆写了旧的 OnPopulateMesh(Mesh)，会把
///   Graphic.useLegacyMeshGeneration 置真 —— 于是只有 Mesh 版会被调用，
///   VertexHelper 版是死代码（2026-11-07 实机：只写 vh 版时画面纯白、无任何效果）。
///
/// 渐变是**乘算**：color *= lerp(bottom, top, t)，t 按 rect 高度从下往上；
///   所以富文本 &lt;color=#AARRGGBB&gt; 只写 alpha 就能保留层级。
/// </summary>
public class GradText : Text
{
    public Color gradTop = Color.white;
    public Color gradBottom = Color.gray;
    public bool gradOn;

    public void Apply(Color top, Color bottom)
    {
        gradTop = top;
        gradBottom = bottom;
        gradOn = true;
        SetVerticesDirty();
    }

    float T(float y)
    {
        Rect r = rectTransform.rect;
        float h = r.height;
        if (h <= 1f) return 1f;
        return Mathf.Clamp01((y - r.yMin) / h);
    }

    Color G(float y)
    {
        return Color.Lerp(gradBottom, gradTop, T(y));
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        base.OnPopulateMesh(vh);
        if (!gradOn || vh == null) return;

        var v = new UIVertex();
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            // 【坑】UIVertex.color 是 Color32（0~255 字节）：必须先隐式转成 Color(0~1) 再乘，
            //   否则 255 * 0.86 = 219 会被截成 255 —— 表现就是「怎么改都是纯白」。
            Color c = v.color;
            Color g = G(v.position.y);
            v.color = new Color(c.r * g.r, c.g * g.g, c.b * g.b, c.a * g.a);
            vh.SetUIVertex(v, i);
        }
    }

#pragma warning disable 0618, 0672   // 【S3·B17】0672：Graphic.OnPopulateMesh(Mesh) 已标记过时
    protected override void OnPopulateMesh(Mesh m)
    {
        base.OnPopulateMesh(m);
        if (!gradOn || m == null) return;

        var pos = m.vertices;
        var col = m.colors;
        if (pos.Length == 0 || col.Length != pos.Length) return;

        for (int i = 0; i < pos.Length; i++)
        {
            Color g = G(pos[i].y);
            col[i] = new Color(col[i].r * g.r, col[i].g * g.g,
                               col[i].b * g.b, col[i].a);
        }
        m.colors = col;
    }
#pragma warning restore 0618
}
