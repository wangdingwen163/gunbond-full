using UnityEngine;

/// <summary>
/// 【P2.5-S7】敌人种类·显式标记。
///
/// 背景（换素材必炸的雷）：
///   `BuffRuntime.DetectKind()` 原先**靠 GameObject 名字**判定种类
///   （含 "bear"→熊 / "elephant"或"helle"→象 / 否则→兔）。
///   一旦换成 Kenney 的 `animal-polar` / `animal-bunny` / `animal-elephant`，
///   预制体名字全变 → 动态平衡的成长曲线会**静默全废**（不报错，只是数值全错）。
///
/// 所以改为：**优先读本组件**；老预制体（Zombunny/ZomBear/Hellephant）没有本组件时，
///   仍走原来的名字兜底 —— 前后兼容，不需要一次性换完。
/// </summary>
[DisallowMultipleComponent]
public class EnemyKindTag : MonoBehaviour
{
    [Tooltip("这只敌人的种类（决定动态平衡的成长曲线）")]
    public EnemyKind kind = EnemyKind.Bunny;
}
