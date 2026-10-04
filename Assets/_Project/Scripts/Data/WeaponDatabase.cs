using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一条融合配方：结果枪 = 成分 A + 成分 B。P2-B2。
/// 【验收口径】新增一条融合只需要往表里加一行，不需要写任何代码。
/// 配方按「无序」匹配：A+B 与 B+A 视为同一条（见 WeaponDatabase.ResolveFusion）。
/// </summary>
[Serializable]
public class FusionRecipe
{
    [Tooltip("结果武器的 id（要在 weapons 列表里存在）")]
    public string resultId;

    [Tooltip("成分一（材料 1 的 id）")]
    public string ingredientA;

    [Tooltip("成分二（材料 2 的 id）")]
    public string ingredientB;
}

/// <summary>
/// 武器总表 —— P2-B 的唯一数据源（ScriptableObject 资产）。
///
/// 【放在哪】
/// 必须能 Resources.Load 到：`Assets/_Project/Resources/Data/WeaponDatabase.asset`
/// （GunManager 用 Resources.Load("Data/WeaponDatabase") 取，因此**不需要在场景里拖引用**）。
///
/// 【怎么新增一条融合】
/// 加一条 FusionRecipe（+ 一条 WeaponDefinition）→ 菜单 Tools/GUNBOND/生成武器数据库
/// 或直接在 Inspector 里加 → **不用改任何代码**。
/// </summary>
[CreateAssetMenu(fileName = "WeaponDatabase", menuName = "GUNBOND/Weapon Database", order = 1)]
public class WeaponDatabase : ScriptableObject
{
    [Tooltip("全部武器定义（含基础枪与融合结果）")]
    public List<WeaponDefinition> weapons = new List<WeaponDefinition>();

    [Tooltip("开局可选的基础枪，顺序 = 开局 UI 从左到右")]
    public List<WeaponDefinition> starterWeapons = new List<WeaponDefinition>();

    [Tooltip("融合配方表")]
    public List<FusionRecipe> recipes = new List<FusionRecipe>();

    [NonSerialized] Dictionary<string, WeaponDefinition> map;

    /// <summary>重建 id → 定义 的索引。运行时改过 assets 后调用一次即可。</summary>
    public void Rebuild()
    {
        map = new Dictionary<string, WeaponDefinition>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < weapons.Count; i++)
        {
            WeaponDefinition w = weapons[i];
            if (w == null || string.IsNullOrEmpty(w.id))
                continue;
            if (map.ContainsKey(w.id))
            {
                Debug.LogWarning("[WeaponDatabase] 重复的武器 id：" + w.id + "，后一个被忽略");
                continue;
            }
            map[w.id] = w;
        }
    }

    void EnsureMap()
    {
        if (map == null)
            Rebuild();
    }

    /// <summary>按 id 取武器定义；找不到返回 null。</summary>
    public WeaponDefinition Find(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;
        EnsureMap();
        WeaponDefinition w;
        return map.TryGetValue(id, out w) ? w : null;
    }

    /// <summary>第 index 个初始枪（越界返回 null）。</summary>
    public WeaponDefinition Starter(int index)
    {
        if (index < 0 || index >= starterWeapons.Count)
            return null;
        return starterWeapons[index];
    }

    /// <summary>
    /// 取「两把枪合成什么」。顺序无关：ResolveFusion("SR","GL") == ResolveFusion("GL","SR")。
    /// 找不到返回 null。
    /// </summary>
    public WeaponDefinition ResolveFusion(string a, string b)
    {
        if (string.IsNullOrEmpty(a) || string.IsNullOrEmpty(b))
            return null;

        for (int i = 0; i < recipes.Count; i++)
        {
            FusionRecipe r = recipes[i];
            if (r == null)
                continue;

            bool direct = Eq(r.ingredientA, a) && Eq(r.ingredientB, b);
            bool flipped = Eq(r.ingredientA, b) && Eq(r.ingredientB, a);
            if (direct || flipped)
                return Find(r.resultId);
        }
        return null;
    }

    /// <summary>某个基础枪能合成出的全部结果（UI 用，顺序 = recipes 表里的顺序）。</summary>
    public List<WeaponDefinition> OptionsFor(string baseId)
    {
        var list = new List<WeaponDefinition>();
        if (string.IsNullOrEmpty(baseId))
            return list;

        for (int i = 0; i < recipes.Count; i++)
        {
            FusionRecipe r = recipes[i];
            if (r == null)
                continue;
            if (!Eq(r.ingredientA, baseId) && !Eq(r.ingredientB, baseId))
                continue;

            WeaponDefinition w = Find(r.resultId);
            if (w != null && !list.Contains(w))
                list.Add(w);
        }
        return list;
    }

    static bool Eq(string x, string y)
    {
        return string.Equals(x, y, StringComparison.OrdinalIgnoreCase);
    }
}
