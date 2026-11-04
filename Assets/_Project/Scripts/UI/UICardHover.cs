using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>【v0.2dn】卡片悬停探针：只负责把指针进入/离开转成回调，
///   选中态（上浮 + 放大 + 外发光）统一由 BuffChoiceUI 施加。</summary>
public class UICardHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    public System.Action<int> onHover;
    public int index;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (onHover != null) onHover(index);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (onHover != null) onHover(-1);
    }
}
