using UnityEngine;

/// <summary>
/// 开火方式。P2-B 把原来 10 个硬编码武器类（AssaultRifle / SniperRifle /
/// GrenadeLauncher / WeaponFlamethrower / WeaponFlameMG / WeaponFlameSniper /
/// WeaponFlameNade / WeaponAssaultNade / WeaponSniperNade / WeaponSniperAssault）
/// 归并成 4 种行为 + 若干修饰字段。
/// </summary>
public enum WeaponFireMode
{
    /// <summary>单发命中：一条射线打一个目标。原 AssaultRifle。</summary>
    Single = 0,
    /// <summary>穿透直线：一条射线命中路径上多个目标。原 SniperRifle / WeaponSniperAssault。</summary>
    Pierce = 1,
    /// <summary>命中点球形爆炸。原 GrenadeLauncher / WeaponAssaultNade / WeaponSniperNade。</summary>
    Explosion = 2,
    /// <summary>持续喷射锥（按住喷火）。原 WeaponFlamethrower / WeaponFlameNade。</summary>
    Jet = 3
}

/// <summary>枪口朝向还是指向鼠标命中点。原代码两者混用，故显式建模。</summary>
public enum WeaponAimMode
{
    /// <summary>沿 transform.forward（原 AssaultRifle / GrenadeLauncher / WeaponFlameMG）。</summary>
    Forward = 0,
    /// <summary>指向鼠标在场景里的命中点（原 WeaponSniperAssault / WeaponSniperNade / WeaponFlameSniper）。</summary>
    Mouse = 1
}

/// <summary>爆炸落点。原代码三种都有，故显式建模。KillPoint 即"原来那个 explodeOnKill"。</summary>
public enum ExplosionAnchor
{
    /// <summary>射线命中点。原 GrenadeLauncher / WeaponAssaultNade。</summary>
    HitPoint = 0,
    /// <summary>鼠标瞄准点。原 WeaponSniperNade。</summary>
    AimPoint = 1,
    /// <summary>敌人死亡位置（烧死也炸）。原 WeaponFlameNade。</summary>
    KillPoint = 2
}

/// <summary>
/// 一把武器（含融合结果）的全部可调数值 —— P2-B1。
///
/// 【为什么要有这个类】
/// 原来数值散落在场景/预制体的 Inspector 里（且部分武器是运行时 AddComponent，
/// 值等于代码默认值），改一个数字要开 Unity 找组件；新增一条融合组合要写一个新类。
/// 集中到这里后：新增一条融合 = 加一条数据，不写代码。
///
/// 【口径】
/// 本类只存「基值」。伤害 / 射速 / 耗材 / 弹道半径会再由 CombatUtil 用
/// BuffRuntime.Player.{damageMul, fireRateMul, costMul, projectileMul} 缩放 —— 不要在这里重复乘。
///
/// 【Unity 序列化限制】
/// decimal 不被序列化，故 ammoCost 用 float 存，运行时转 decimal。
/// </summary>
[CreateAssetMenu(fileName = "Weapon_", menuName = "GUNBOND/Weapon Definition", order = 0)]
public class WeaponDefinition : ScriptableObject
{
    [Header("身份")]
    [Tooltip("唯一 id，融合表按它查。约定：基础枪 AR/SR/GL/FT；融合结果用字母序拼接，如 SR+GL")]
    public string id = "AR";

    [Tooltip("UI 上显示的名字")]
    public string displayName = "突击步枪";

    [TextArea(2, 4)]
    [Tooltip("UI 卡片上的说明文案")]
    public string description = "";

    [Tooltip("UI 卡片描边色")]
    public Color cardColor = Color.white;

    [Header("开火")]
    public WeaponFireMode fireMode = WeaponFireMode.Single;
    public WeaponAimMode aimMode = WeaponAimMode.Forward;

    [Tooltip("单发伤害；Jet 模式下 = 每次 tick 的伤害。爆炸类若为 0 表示「只炸、不直伤」（原 GrenadeLauncher）")]
    public float damage = 5f;

    [Tooltip("两次开火的最小间隔（秒）。原 timebetween")]
    public float fireInterval = 0.2f;

    [Tooltip("每次开火消耗的材料。float 存 decimal 用（Unity 不序列化 decimal）")]
    public float ammoCost = 0.1f;

    [Tooltip("<= 0 = 不限（打穿路径上所有目标）；> 0 = 最多命中几个。仅 Pierce 模式生效")]
    public int pierceLimit = 0;

    [Tooltip("弹丸数：> 1 = 霰弹，每次开火打这么多条散射射线；<= 1 = 旧的单射线")]
    public int pelletCount = 0;

    [Tooltip("弹丸散射半角（度），pelletCount > 1 时生效")]
    public float spreadDeg = 0f;

    [Header("爆炸（fireMode = Explosion，或 explosionAnchor = KillPoint）")]
    public ExplosionAnchor explosionAnchor = ExplosionAnchor.HitPoint;
    public float explosionRadius = 0f;
    public float explosionDamage = 0f;
    public float explosionYOffset = 0f;
    public ParticleSystem explosionFx;
    public AudioClip explosionSound;

    [Tooltip("特效销毁时间；<= 0 表示按粒子时长自动算")]
    public float explosionFxLifetime = 0f;

    [Tooltip("命中引爆的最小间隔（秒）；0 = 每次命中都炸。喷火这类高频武器要设 > 0")]
    public float hitExplosionCooldown = 0f;

    [Header("喷射（fireMode = Jet）")]
    public float jetRange = 8f;
    public float jetRadius = 0.7f;

    [Header("点燃 / 灼烧")]
    [Tooltip("> 0 表示会造成灼烧，每秒掉这么多血")]
    public float burnDps = 0f;

    [Tooltip("灼烧是否在「直接命中」时附加。原 WeaponFlameNade = false（只在爆炸溅射时点燃）")]
    public bool burnOnHit = true;

    [Tooltip("高频命中的伤害合并窗口（秒）：> 0 = 每这么多秒把累计伤害合成一个大数字（火焰类专用，0 = 不合并）")]
    public float damageMergeWindow = 0f;

    [Tooltip("命中后留一条灼烧弹道（原 WeaponFlameSniper）。只有 Pierce 模式用")]
    public bool fireTrail = false;
    public float trailDuration = 0f;
    public float trailDps = 0f;

    [Header("霜冻（FROST 材料）")]
    [Tooltip("命中时冻结目标：减速 + 易伤")]
    public bool frostOnHit = false;
    [Tooltip("冻结时长（秒）")]
    public float frostDuration = 2.5f;
    [Tooltip("减速比例 0~1（0.5 = 速度砍一半）")]
    public float frostSlow = 0.5f;
    [Tooltip("冻结中的易伤加成（0.3 = +30%）")]
    public float frostVulnerability = 0.3f;

    [Header("噬血（SIPHON 材料）")]
    [Tooltip("每次命中回复的生命")]
    public int siphonHealth = 0;
    [Tooltip("每次命中回复的材料")]
    public float siphonMaterial = 0f;

    [Header("定位修正（2026-11-14 · 4a）")]
    [Tooltip("命中时无视骨甲（狙击定位：专破大体型）")]
    public bool ignoreBoneArmor = false;

    [Tooltip("近距增伤：命中点距玩家 ≤ 此值（米）时伤害 × closeBonusMul；0 = 不启用（霰弹定位）")]
    public float closeBonusRange = 0f;
    [Tooltip("近距增伤倍率")]
    public float closeBonusMul = 1f;

    [Header("音效")]
    [Tooltip("开火音效；留空则用 AudioSource 自己的 clip")]
    public AudioClip fireSound;
}
