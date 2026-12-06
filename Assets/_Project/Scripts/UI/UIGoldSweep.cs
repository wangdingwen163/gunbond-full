using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>【P4-13 · 2026-11-09】标题「亮金从左往右划过」。
///
/// 做法：BaseMeshEffect 直接改文字顶点色 —— 底色暖金，一条窄高光带按时间
///   从左到右扫过（高斯衰减），扫过处接近亮白金。不是贴图遮罩，没有额外 Draw Call，
///   对单个标题开销可忽略；只在标题上用。
///
/// 参数：speed = 每秒扫过屏幕宽度的比例（默认 0.34，约 3 秒一轮，含停顿）；
///       band = 高光带宽度（相对文字宽度，默认 0.12）。
/// 用法：title.gameObject.AddComponent<UIGoldSweep>();
/// </summary>
[RequireComponent(typeof(Text))]
public class UIGoldSweep : BaseMeshEffect
{
    public Color baseColor = new Color(0.902f, 0.760f, 0.420f, 1f);   // 暖金
    public Color glintColor = new Color(1f, 0.965f, 0.820f, 1f);      // 亮白金
    public float speed = 0.34f;
    public float band = 0.12f;
    public float restSeconds = 0.8f;   // 扫完停一下再来

    readonly List<UIVertex> verts = new List<UIVertex>(256);

    new Text graphic;   // BaseMeshEffect.graphic 是 Graphic，这里另存一份方便读
    protected override void Awake() { base.Awake(); graphic = GetComponent<Text>(); }   // 【S3·B17】CS0114

    void Update()
    {
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;

        verts.Clear();
        vh.GetUIVertexStream(verts);
        if (verts.Count == 0) return;

        float minX = float.MaxValue, maxX = float.MinValue;
        for (int i = 0; i < verts.Count; i++)
        {
            float x = verts[i].position.x;
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
        }
        float w = Mathf.Max(1f, maxX - minX);

        // 0..1.3 的循环：0.0~1.0 扫过，1.0~1.3 停一下
        float cycle = (Time.unscaledTime * speed) % 1.3f;
        float center = minX + w * (cycle - 0.15f);

        for (int i = 0; i < verts.Count; i++)
        {
            var v = verts[i];
            float d = Mathf.Abs(v.position.x - center) / (w * band);
            float k = Mathf.Clamp01(1f - d);
            k = k * k;   // 平方衰减，边缘柔和

            Color c = Color.Lerp(baseColor, glintColor, k);
            c.a = v.color.a / 255f;
            v.color = c;
            verts[i] = v;
        }

        vh.Clear();
        vh.AddUIVertexTriangleStream(verts);
    }
}
