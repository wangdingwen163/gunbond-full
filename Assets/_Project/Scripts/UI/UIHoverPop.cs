using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>【P4-13 · 2026-11-09】「高光可弹出感」的位移那一半。
///
/// 只有底色变亮（Unity 默认 highlightedColor）在深底上几乎看不出来，
/// 鼎文要的是「框像从面板上浮起来一点」。做法：选中/悬停时
///   ① 放大到 1.03   ② 上浮 2px   ③ 缓动 0.12s（不突然跳）
/// 与 UITheme.TopHighline 的顶部 1px 高光配合，形成「打光 + 浮起」。
///
/// 只改 localScale 与 anchoredPosition，不动布局、不动 Button 逻辑。
/// </summary>
public class UIHoverPop : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    bool hover;
    float baseY;
    bool inited;
    Vector3 baseScale = Vector3.one;
    float t;

    public float scaleTo = 1.03f;
    public float liftY = 2f;

    public static void Attach(GameObject go)
    {
        if (go == null) return;
        if (go.GetComponent<UIHoverPop>() == null) go.AddComponent<UIHoverPop>();
    }

    void Init()
    {
        if (inited) return;
        inited = true;
        baseScale = transform.localScale;
        var rt = transform as RectTransform;
        if (rt != null) baseY = rt.anchoredPosition.y;
    }

    public void OnPointerEnter(PointerEventData e) { hover = true; }
    public void OnPointerExit(PointerEventData e) { hover = false; }

    void LateUpdate()
    {
        Init();
        var es = EventSystem.current;
        bool on = hover || (es != null && es.currentSelectedGameObject == gameObject);

        t = Mathf.MoveTowards(t, on ? 1f : 0f, Time.unscaledDeltaTime / 0.12f);
        float k = Mathf.SmoothStep(0f, 1f, t);

        transform.localScale = baseScale * (1f + (scaleTo - 1f) * k);
        var rt = transform as RectTransform;
        if (rt != null)
        {
            var p = rt.anchoredPosition;
            p.y = baseY + liftY * k;
            rt.anchoredPosition = p;
        }
    }
}
