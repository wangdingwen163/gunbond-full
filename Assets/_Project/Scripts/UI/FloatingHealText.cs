using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 【P3-14c】L1 回血飘字：向上飘 + 淡出 + 轻微放大，用 unscaledTime（暂停时也能收干净）。
/// 由 PlayerHealth.ShowHealPopup 动态挂到主画布上。
/// </summary>
public class FloatingHealText : MonoBehaviour
{
    const float Life = 0.9f;

    float t;
    Vector2 startPos;
    RectTransform rt;
    CanvasGroup group;
    Text label;

    void Awake()
    {
        rt = transform as RectTransform;
        label = GetComponent<Text>();
        group = gameObject.AddComponent<CanvasGroup>();
        if (rt != null) startPos = rt.anchoredPosition;
    }

    void Update()
    {
        t += Time.unscaledDeltaTime;
        float k = Mathf.Clamp01(t / Life);

        if (rt != null)
            rt.anchoredPosition = startPos + new Vector2(0f, 48f * k);
        if (group != null)
            group.alpha = 1f - k * k;
        if (label != null)
        {
            Color c = label.color;
            c.a = 1f - k * k;
            label.color = c;
        }
        // 前 0.15s 轻轻放大，抓住眼角
        float pop = 1f + 0.14f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(k * 4f));
        transform.localScale = Vector3.one * pop;

        if (t >= Life)
            Destroy(gameObject);
    }
}
