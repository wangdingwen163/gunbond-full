using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ScoreBoard : MonoBehaviour
{
    public static ScoreBoard instance;   // ★ 单例
    public static int scroes = 0;        // ★ 分数
    public Text scroestext;              // ★ 分数文本

    void Awake()
    {
        instance = this;

        // 【P3-14c】顶部防重叠：score 原来 anchor=(0.5,1)、y=-55，和关卡 HUD 的
        //   Wave(y=-24,h46) / Remain(y=-66,h30) 三段相压。改为右上角独立占位。
        if (scroestext != null)
        {
            RectTransform rt = scroestext.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-16f, -70f);   // 紧贴在「暂停 Esc」按钮下方（按钮 150x48，右上 -16,-16）
            rt.sizeDelta = new Vector2(280f, 40f);
            // 【v0.2dp】保持一行，但改成「小标签 + 大字数」：「得分  12,345」
            scroestext.alignment = TextAnchor.MiddleRight;
            scroestext.fontSize = 13;
            scroestext.supportRichText = true;
            scroestext.color = new Color(0.94f, 0.92f, 0.88f, 0.92f);
            scroestext.horizontalOverflow = HorizontalWrapMode.Overflow;
            scroestext.verticalOverflow = VerticalWrapMode.Overflow;

            // 【v0.2dr】加圆角胶囊底 + 文字投影，单行不变：得分  12,345
            var sh = scroestext.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.7f);
            sh.effectDistance = new Vector2(1f, -1f);

            var pillGo = new GameObject("ScorePill", typeof(RectTransform));
            var prt = pillGo.GetComponent<RectTransform>();
            prt.SetParent(rt.parent, false);
            prt.anchorMin = prt.anchorMax = new Vector2(1f, 1f);
            prt.pivot = new Vector2(1f, 1f);
            prt.anchoredPosition = new Vector2(-10f, -62f);
            prt.sizeDelta = new Vector2(250f, 44f);
            prt.SetSiblingIndex(Mathf.Max(0, rt.GetSiblingIndex()));
            var pimg = pillGo.AddComponent<Image>();
            pimg.sprite = PillSprite();
            pimg.color = Color.white;
            pimg.raycastTarget = false;
        }
    }

    static Sprite s_pill;

    /// <summary>250x44 圆角 12 的深色胶囊（带顶部 1px 高光）。</summary>
    static Sprite PillSprite()
    {
        if (s_pill != null) return s_pill;
        const int W = 250, H = 44;
        var px = new Color32[W * H];
        for (int y = 0; y < H; y++)
        {
            int row = y * W;
            for (int x = 0; x < W; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - W * 0.5f) - (W * 0.5f - 12f);
                float qy = Mathf.Abs(y + 0.5f - H * 0.5f) - (H * 0.5f - 12f);
                float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                float d = -(Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - 12f);
                if (d <= -1.2f) { px[row + x] = new Color32(0, 0, 0, 0); continue; }
                Color c = new Color(0.05f, 0.06f, 0.075f, 0.42f);
                if (y > H - 3.2f && y < H - 1.2f) c = new Color(0.10f, 0.11f, 0.13f, 0.55f);
                px[row + x] = new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(d + 0.6f));
            }
        }
        var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        tex.wrapMode = TextureWrapMode.Clamp;
        s_pill = Sprite.Create(tex, new Rect(0, 0, W, H), new Vector2(0.5f, 0.5f), 100f);
        return s_pill;
    }

    void Update()
    {
        if (scroestext != null)
            scroestext.text = "<color=#8E949E>得分</color>  <size=30>" + scroes.ToString("N0") + "</size>";
    }

    public void AddScore(int value)
    {
        scroes += value;
    }
}
