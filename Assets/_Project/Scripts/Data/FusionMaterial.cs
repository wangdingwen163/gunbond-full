using UnityEngine;

/// <summary>
/// 融合材料 —— P2-C1 引入的第二条轴。
///
/// 【为什么需要它】
/// 原来融合是「枪 × 枪」，5 把枪最多 C(5,2)=10 条，做不出 30 条。
/// 改成「基础枪 × 材料」后 = 5 × 6 = 30 条。
///
/// 【手感差异从哪来】
/// 材料 = 行为修饰。同一个材料配不同基础枪，玩法完全不同：
///   灼焰核心 + 突击步枪(Single) = 每次点射点燃一只
///   灼焰核心 + 霰弹枪(Pierce5) = 一次点燃一整排
///   灼焰核心 + 火焰喷射器(Jet) = 持续覆盖，变成烧穿流
///   灼焰核心 + 榴弹(Explosion) = 爆炸后留燃烧区
///
/// 【本类不存数值】
/// 数值在 30 个结果武器的 WeaponDefinition 上。这里只用于 UI 与配方校验。
/// </summary>
[CreateAssetMenu(fileName = "Material_", menuName = "GUNBOND/Fusion Material", order = 2)]
public class FusionMaterial : ScriptableObject
{
    [Tooltip("唯一 id，配方按它查。约定纯大写英文：BURN / PIERCE / BLAST / FRAG / FROST / SIPHON")]
    public string id = "BURN";

    [Tooltip("UI 上显示的名字")]
    public string displayName = "灼焰核心";

    [TextArea(2, 4)]
    [Tooltip("UI 卡片上的说明")]
    public string description = "";

    [Tooltip("UI 卡片描边色")]
    public Color cardColor = Color.white;
}
