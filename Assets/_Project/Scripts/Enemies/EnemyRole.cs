using UnityEngine;

/// <summary>【P4-2 · B1】敌人的"行为原型"轴 —— 与 EnemyKind（数值/经济轴）**正交**。
///
/// 为什么分两根轴：
///   `EnemyKind`（Bunny/Bear/Elephant）是**数值槽**：血量桶、骨骼护甲、控制免疫、
///   `BuffRuntime.Enemies[3]` 动态平衡槽全靠它，索引 = (int)kind。扩它等于掀翻进化板 / 强化卡 / 象卡。
///   `EnemyRole` 是**行为槽**：决定"它怎么打你"，不进数值系统、不影响总血量。
///
/// 一个模型对一种行为 —— 玩家靠外形就能认威胁，不用读血条。
/// 本枚举在 B1 只用于"选谁出场"；行为脚本在 B2~B5 逐批接上。
/// </summary>
public enum EnemyRole
{
    Grunt = 0,      // 杂兵：直线追 + 贴脸咬（原行为，SkeletonMinion）
    Runner = 1,     // 突袭兵：冲刺（SkeletonRogue）
    Bulwark = 2,    // 盾兵：正面减伤（SkeletonWarrior）
    Caster = 3,     // 术士：保持距离 + 抛可躲的弹（SkeletonMage）
    Summoner = 4,   // 召唤者：保持距离 + 召唤（Necromancer）
    Behemoth = 5    // 巨像：冲锋 + 落地震荡（SkeletonGolem）
}

/// <summary>【P4-2 · B1】敌人行为原型·显式标记。
///
/// 写法照抄 `EnemyKindTag` 的教训：**绝不靠 GameObject 名字判定**。
///   换素材 / 改名 / 复制 prefab 都会让名字判定静默失效（不报错，只是行为全错）。
///   这里挂在 prefab 上，由 `EnemyRoleSetup`（Editor）一次性写入，运行期只读。
/// </summary>
[DisallowMultipleComponent]
public class EnemyRoleTag : MonoBehaviour
{
    [Tooltip("这只看敌人的行为原型（决定 AI；不改血量、不改颜色）")]
    public EnemyRole role = EnemyRole.Grunt;
}
