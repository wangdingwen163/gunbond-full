using UnityEngine;

/// <summary>【v0.2dd】临时视觉标记：挂在「运行时才生成、不该被克隆继承」的对象上。
///
/// 背景：以前靠名字列表剥离（`BurnFire` / `RunnerChargeRing` / `CaptainRing` / `SummonSigil`…），
///   每加一个新特效就要回来补一条规则，漏一条就是「分裂体脚下多一圈光」。
///   改成给这些对象挂一个空组件，克隆时按组件一次性清空 —— 新特效只要记得挂标记，不会再漏。
/// </summary>
[DisallowMultipleComponent]
public class TempVisual : MonoBehaviour
{
}
