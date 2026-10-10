using UnityEngine;

/// <summary>【P2.5-43】洞口张开动画：暗盘由小摊开（快）→ 保持 → 淡出。</summary>
public class HoleOpenFx : MonoBehaviour
{
    Material mat;
    float dur = 0.55f;
    float t;
    const float PeakAlpha = 0.94f;

    public void Setup(Material m, float duration)
    {
        mat = m;
        dur = Mathf.Max(0.05f, duration);
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / dur);

        // 前 45% 快速摊开，后 55% 淡出
        float sc;
        float a;
        if (k < 0.45f)
        {
            float u = k / 0.45f;
            sc = Mathf.Lerp(0.16f, 1f, 1f - Mathf.Pow(1f - u, 3f));   // easeOutCubic
            a = Mathf.Lerp(0f, PeakAlpha, u);
        }
        else
        {
            float u = (k - 0.45f) / 0.55f;
            sc = Mathf.Lerp(1f, 1.06f, u);
            a = Mathf.Lerp(PeakAlpha, 0f, u);
        }

        transform.localScale = new Vector3(sc, 1f, sc);
        if (mat != null && mat.HasProperty("_Color"))
        {
            var c = mat.GetColor("_Color");
            c.a = a;
            mat.SetColor("_Color", c);
        }
    }
}
