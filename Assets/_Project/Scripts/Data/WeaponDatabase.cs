using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一条融合配方：结果枪 = 基础枪 + 融合材料。P2-C1。
///
/// 【验收口径】新增一条融合只需要往表里加一行，不需要写任何代码。
/// 注意：**不再是无序匹配**了 —— 基础枪与材料是两个不同的 id 空间，
/// A+B 与 B+A 是不同含义（且材料不可能出现在基础枪位）。
/// </summary>
[Serializable]
public class FusionRecipe
{
    [Tooltip("结果武器的 id（要在 weapons 列表里存在）")]
    public string resultId;

    [Tooltip("基础枪的 id（要在 starterWeapons 里存在）")]
    public string baseGunId;

    [Tooltip("融合材料的 id（要在 materials 列表里存在）")]
    public string materialId;
}

/// <summary>
/// 武器总表 —— P2-B/P2-C 的唯一数据源（ScriptableObject 资产）。
///
/// 【放在哪】
/// 必须能 Resources.Load 到：`Assets/_Project/Resources/Data/WeaponDatabase.asset`
/// （GunManager 用 Resources.Load("Data/WeaponDatabase") 取，因此**不需要在场景里拖引用**）。
///
/// 【怎么新增一条融合】
/// 加一条 FusionRecipe（+ 一条 WeaponDefinition）→ 菜单 Tools/GUNBOND/生成武器数据库
/// → **不用改任何代码**。
/// </summary>
[CreateAssetMenu(fileName = "WeaponDatabase", menuName = "GUNBOND/Weapon Database", order = 1)]
public class WeaponDatabase : ScriptableObject
{
    [Tooltip("全部武器定义（含基础枪与 30 个融合结果）")]
    public List<WeaponDefinition> weapons = new List<WeaponDefinition>();

    [Tooltip("开局可选的基础枪，顺序 = 开局 UI 从左到右")]
    public List<WeaponDefinition> starterWeapons = new List<WeaponDefinition>();

    [Tooltip("融合材料（第二条轴）")]
    public List<FusionMaterial> materials = new List<FusionMaterial>();

    [Tooltip("融合配方表：基础枪 × 材料 → 结果枪")]
    public List<FusionRecipe> recipes = new List<FusionRecipe>();

    [NonSerialized] Dictionary<string, WeaponDefinition> map;
    [NonSerialized] Dictionary<string, FusionMaterial> matMap;

    /// <summary>重建索引。运行时改过 assets 后调用一次即可。</summary>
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

        matMap = new Dictionary<string, FusionMaterial>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < materials.Count; i++)
        {
            FusionMaterial m = materials[i];
            if (m == null || string.IsNullOrEmpty(m.id))
                continue;
            if (matMap.ContainsKey(m.id))
            {
                Debug.LogWarning("[WeaponDatabase] 重复的材料 id：" + m.id + "，后一个被忽略");
                continue;
            }
            matMap[m.id] = m;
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

    /// <summary>按 id 取材料；找不到返回 null。</summary>
    public FusionMaterial FindMaterial(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;
        EnsureMap();
        FusionMaterial m;
        return matMap.TryGetValue(id, out m) ? m : null;
    }

    /// <summary>第 index 个初始枪（越界返回 null）。</summary>
    public WeaponDefinition Starter(int index)
    {
        if (index < 0 || index >= starterWeapons.Count)
            return null;
        return starterWeapons[index];
    }

    /// <summary>基础枪 × 材料 → 结果武器。找不到返回 null。</summary>
    public WeaponDefinition ResolveFusion(string baseGunId, string materialId)
    {
        if (string.IsNullOrEmpty(baseGunId) || string.IsNullOrEmpty(materialId))
            return null;

        for (int i = 0; i < recipes.Count; i++)
        {
            FusionRecipe r = recipes[i];
            if (r == null)
                continue;
            if (Eq(r.baseGunId, baseGunId) && Eq(r.materialId, materialId))
                return Find(r.resultId);
        }
        return null;
    }

    /// <summary>某个基础枪能合成出的全部结果（UI 用，顺序 = recipes 表里的顺序）。</summary>
    public List<WeaponDefinition> OptionsFor(string baseGunId)
    {
        var list = new List<WeaponDefinition>();
        if (string.IsNullOrEmpty(baseGunId))
            return list;

        for (int i = 0; i < recipes.Count; i++)
        {
            FusionRecipe r = recipes[i];
            if (r == null || !Eq(r.baseGunId, baseGunId))
                continue;

            WeaponDefinition w = Find(r.resultId);
            if (w != null && !list.Contains(w))
                list.Add(w);
        }
        return list;
    }

    /// <summary>某个基础枪可用的材料（与 OptionsFor 同序，UI 画卡片用）。</summary>
    public List<FusionMaterial> MaterialsFor(string baseGunId)
    {
        var list = new List<FusionMaterial>();
        if (string.IsNullOrEmpty(baseGunId))
            return list;

        for (int i = 0; i < recipes.Count; i++)
        {
            FusionRecipe r = recipes[i];
            if (r == null || !Eq(r.baseGunId, baseGunId))
                continue;

            FusionMaterial m = FindMaterial(r.materialId);
            if (m != null && !list.Contains(m))
                list.Add(m);
        }
        return list;
    }

    static bool Eq(string x, string y)
    {
        return string.Equals(x, y, StringComparison.OrdinalIgnoreCase);
    }
}
