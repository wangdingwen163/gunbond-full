using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 【P2-C5】记录「这一次点击的按下时刻」。
///
/// 为什么需要单独一个组件：
///   Button.onClick 是在**指针抬起**时触发，而 BuffChoiceUI.Update() 里读
///   Input.GetMouseButtonDown 记录按下时刻 —— 两者由不同系统驱动，
///   一次很快的点击可能在**同一帧**完成按下+抬起，Update 还没跑到就 onClick 了，
///   于是被误判成「打开面板之前就在按」而被挡掉 → 玩家感觉「点了没反应」。
///   这里由 EventSystem 在指针按下时直接打时间戳，帧序安全。
/// </summary>
public class ClickStamp : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public float downAt = -999f;
    public float upAt = -999f;

    public void OnPointerDown(PointerEventData e)
    {
        downAt = Time.unscaledTime;
    }

    public void OnPointerUp(PointerEventData e)
    {
        upAt = Time.unscaledTime;
    }
}
