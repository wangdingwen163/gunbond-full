using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>【P4-13 · 2026-11-09】选中/悬停时显示左侧 3px 金竖条。
///
/// 为什么单独一个组件：
///   PauseMenu / KeyBindUI / ResultScreenUI 的按钮以前只有「底色变亮」一种反馈，
///   手柄选中时几乎看不出来（鼎文在选枪卡上踩过同一个坑：highlightedColor 叠在浅底上等于没变）。
///   这里给所有按钮一个统一的、肉眼可见的选中标记 —— 左侧竖条，不依赖底色差。
///
/// 两路来源：EventSystem 焦点（手柄/键盘导航）与鼠标悬停。
/// 不拦 raycast，不改 Button 的任何行为。
/// </summary>
public class UISelBar : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    GameObject bar;
    bool hover;

    public static void Attach(GameObject go, Color color)
    {
        if (go == null) return;
        var c = go.GetComponent<UISelBar>();
        if (c == null) c = go.AddComponent<UISelBar>();
        c.Build(color);
    }

    void Build(Color color)
    {
        if (bar != null) return;
        bar = new GameObject("SelBar", typeof(RectTransform), typeof(Image));
        bar.layer = gameObject.layer;
        bar.transform.SetParent(transform, false);
        var rt = bar.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f);
        rt.anchorMax = new Vector2(0f, 0.5f);
        rt.pivot = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(4f, 0f);
        rt.sizeDelta = new Vector2(3f, 26f);
        var img = bar.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        bar.SetActive(false);
    }

    public void OnPointerEnter(PointerEventData e) { hover = true; }
    public void OnPointerExit(PointerEventData e) { hover = false; }

    void LateUpdate()
    {
        if (bar == null) return;
        var es = EventSystem.current;
        bool on = hover || (es != null && es.currentSelectedGameObject == gameObject);
        if (bar.activeSelf != on) bar.SetActive(on);
    }
}
