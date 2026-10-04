using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 武器管理器 —— 负责「当前拿哪把枪」。
///
/// 【P2-B3 · 2026-10-04】现在有两条路，用 <see cref="useDataDriven"/> 切换：
///   * 关（默认）= 旧路径：反射按类名找 10 个硬编码武器类，switch 决定组合
///   * 开         = 数据路径：从 WeaponDatabase 查表，一个 WeaponRuntime 换 def
///
/// 两条路并存是为了「对拍」：同一把枪各开一枪，数值与手感对得上，才允许删旧类（M4）。
/// </summary>
public class GunManager : MonoBehaviour
{
    public static GunManager instance;

    public MonoBehaviour[] allWeapons;
    public MonoBehaviour currentWeapon;

    // Weapon type names are resolved reflectively by GunManager.FindType().
    const string FlameThrower = "WeaponFlamethrower";
    const string FlameMG = "WeaponFlameMG";
    const string FlameSniper = "WeaponFlameSniper";
    const string FlameNade = "WeaponFlameNade";
    const string SniperNade = "WeaponSniperNade";
    const string AssaultNade = "WeaponAssaultNade";
    const string SniperAssault = "WeaponSniperAssault";

    // ============================================================
    // P2-B3 · 数据驱动
    // ============================================================

    [Header("数据驱动（P2-B3 · 2026-10-04）")]
    [Tooltip("关 = 走旧代码（10 个硬编码武器类）；开 = 走 WeaponDatabase。用于新旧对拍，确认一致后再删旧类（M4）。")]
    public bool useDataDriven = false;

    /// <summary>Resources 下的相对路径（不带扩展名）。</summary>
    const string DbResourcePath = "Data/WeaponDatabase";

    WeaponDatabase database;
    WeaponRuntime runtime;
    WeaponDefinition currentDef;

    /// <summary>当前是否走数据路径（UpgradeManager / GunSelectUI 用它决定 UI 走哪套）。</summary>
    public bool UseDataDriven
    {
        get { return useDataDriven; }
    }

    /// <summary>武器总表。懒加载 —— 谁先问谁触发，避免 Awake/Start 顺序问题。</summary>
    public WeaponDatabase Database
    {
        get
        {
            if (database == null && useDataDriven)
            {
                database = Resources.Load<WeaponDatabase>(DbResourcePath);
                if (database != null)
                    database.Rebuild();
            }
            return database;
        }
    }

    readonly List<MonoBehaviour> weapons = new List<MonoBehaviour>();

    void Awake()
    {
        instance = this;
        enabled = true;
        if (allWeapons != null)
        {
            for (int i = 0; i < allWeapons.Length; i++)
            {
                if (allWeapons[i] != null && !weapons.Contains(allWeapons[i]))
                    weapons.Add(allWeapons[i]);
            }
        }
        GunMuzzle.Ensure(Host());
    }

    void Start()
    {
        if (useDataDriven)
        {
            EnsureDataDriven();
        }
        else
        {
            EnsureExtra();
            HideOrphanFlameJets(true);
        }
        DisableAll();
    }

    // ============================================================
    // 数据路径
    // ============================================================

    void EnsureDataDriven()
    {
        WeaponDatabase db = Database;
        if (db == null)
        {
            Debug.LogError("[GunManager] 数据驱动开着，但 Resources/" + DbResourcePath +
                           " 找不到 → 自动退回旧代码路径。跑一次 Tools/GUNBOND/生成武器数据库 即可。");
            useDataDriven = false;
            EnsureExtra();
            HideOrphanFlameJets(true);
            return;
        }

        GameObject host = Host();
        if (host == null)
            host = gameObject;

        runtime = host.GetComponent<WeaponRuntime>();
        if (runtime == null)
            runtime = host.AddComponent<WeaponRuntime>();
        runtime.enabled = false;
    }

    /// <summary>装备第 index 个初始枪（开局四选一）。两种模式都走这里。</summary>
    public void EquipSlot(int index)
    {
        if (useDataDriven)
        {
            EquipStarter(index);
            return;
        }

        switch (index)
        {
            case 0:
                Equip<GrenadeLauncher>();
                break;
            case 1:
                Equip<SniperRifle>();
                break;
            case 2:
                Equip<AssaultRifle>();
                break;
            case 3:
                EquipNamed(FlameThrower);
                break;
        }
    }

    /// <summary>按初始槽位装备（数据路径）。</summary>
    public void EquipStarter(int index)
    {
        WeaponDatabase db = Database;
        if (db == null)
            return;

        WeaponDefinition d = db.Starter(index);
        if (d == null)
        {
            Debug.LogWarning("[GunManager] 初始槽位 " + index + " 没有配武器（检查 WeaponDatabase.starterWeapons）");
            return;
        }
        EquipDefinition(d);
    }

    /// <summary>初始槽位 → 武器 id（给 UI 查「当前枪能合成什么」用）。</summary>
    public string StarterId(int index)
    {
        WeaponDatabase db = Database;
        if (db == null)
            return null;
        WeaponDefinition d = db.Starter(index);
        return d != null ? d.id : null;
    }

    /// <summary>
    /// 按 id 装备（数据路径）。也接受旧的两位代号（"LS"/"AF"…），自动翻译 ——
    /// 这样老的 UI 不改一行也能走数据路径。
    /// </summary>
    public void EquipId(string idOrLegacyCode)
    {
        WeaponDatabase db = Database;
        if (db == null)
            return;

        WeaponDefinition d = db.Find(idOrLegacyCode);
        if (d == null)
            d = db.Find(TranslateLegacy(idOrLegacyCode));
        if (d == null)
        {
            Debug.LogWarning("[GunManager] 找不到武器定义：" + idOrLegacyCode);
            return;
        }
        EquipDefinition(d);
    }

    void EquipDefinition(WeaponDefinition d)
    {
        if (d == null)
            return;

        GameObject host = Host();
        if (host == null)
            host = gameObject;

        if (runtime == null)
        {
            runtime = host.GetComponent<WeaponRuntime>();
            if (runtime == null)
                runtime = host.AddComponent<WeaponRuntime>();
        }

        // 关掉所有旧武器组件（它们和 WeaponRuntime 是同一 GameObject 上的兄弟）
        for (int i = 0; i < weapons.Count; i++)
        {
            if (weapons[i] != null)
                weapons[i].enabled = false;
        }

        currentDef = d;
        currentWeapon = runtime;
        runtime.Configure(d);
        runtime.enabled = true;
    }

    /// <summary>旧的两位融合代号 → 数据 id。</summary>
    public static string TranslateLegacy(string code)
    {
        switch (code)
        {
            case "LS":
            case "SL":
                return "SR+GL";
            case "LA":
            case "AL":
                return "AR+GL";
            case "AS":
            case "SA":
                return "AR+SR";
            case "AF":
            case "FA":
                return "AR+FT";
            case "SF":
            case "FS":
                return "SR+FT";
            case "LF":
            case "FL":
                return "GL+FT";
        }
        return code;
    }

    // ============================================================
    // 旧路径
    // ============================================================

    GameObject Host()
    {
        var shoot = GetComponentInChildren<AssaultRifle>(true);
        if (shoot != null)
            return shoot.gameObject;
        return gameObject;
    }

    void EnsureExtra()
    {
        var host = Host();
        RegisterNamed(host, FlameThrower);
        RegisterNamed(host, FlameMG);
        RegisterNamed(host, FlameSniper);
        RegisterNamed(host, FlameNade);
    }

    void RegisterNamed(GameObject host, string typeName)
    {
        Type t = FindType(typeName);
        if (t == null)
            return;

        var c = host.GetComponent(t) as MonoBehaviour;
        if (c == null)
            c = host.AddComponent(t) as MonoBehaviour;
        if (c == null)
            return;

        c.enabled = false;
        if (!weapons.Contains(c))
            weapons.Add(c);
    }

    public void DisableAll()
    {
        for (int i = 0; i < weapons.Count; i++)
        {
            if (weapons[i] != null)
                weapons[i].enabled = false;
        }

        if (runtime != null)
            runtime.enabled = false;

        currentWeapon = null;
        currentDef = null;
        HideOrphanFlameJets(false);

        var host = Host();
        if (host != null)
        {
            GunMuzzle fx = host.GetComponent<GunMuzzle>();
            if (fx != null)
                fx.HideNow();
            else
            {
                var lr = host.GetComponent<LineRenderer>();
                if (lr != null)
                    lr.enabled = false;
            }
        }
    }

    void HideOrphanFlameJets(bool destroy)
    {
        var host = Host();
        if (host == null)
            return;

        Transform t = host.transform;
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            Transform child = t.GetChild(i);
            if (child == null || child.name != "FlameJet")
                continue;

            if (destroy)
                Destroy(child.gameObject);
            else
                child.gameObject.SetActive(false);
        }
    }

    public void EquipWeapon(MonoBehaviour weapon)
    {
        if (weapon == null)
            return;
        DisableAll();
        currentWeapon = weapon;
        currentWeapon.enabled = true;
    }

    public void Equip<T>() where T : MonoBehaviour
    {
        if (useDataDriven)
        {
            // 数据路径下不该再按类型装备；给出提示，避免静默失效
            Debug.LogWarning("[GunManager] 数据驱动模式下请用 EquipId/EquipSlot，等价调用被忽略：" + typeof(T).Name);
            return;
        }

        EnsureExtra();
        T w = Host().GetComponent<T>();
        if (w == null)
            w = GetComponentInChildren<T>(true);
        EquipWeapon(w);
    }

    public void EquipNamed(string typeName)
    {
        if (useDataDriven)
        {
            EquipId(typeName);
            return;
        }

        EnsureExtra();
        Type t = FindType(typeName);
        if (t == null)
            return;

        var w = Host().GetComponent(t) as MonoBehaviour;
        if (w == null)
            w = GetComponentInChildren(t, true) as MonoBehaviour;
        EquipWeapon(w);
    }

    public void EquipCombo(string id)
    {
        if (useDataDriven)
        {
            EquipId(id);
            return;
        }

        switch (id)
        {
            case "LS":
            case "SL":
                EquipNamed(SniperNade);
                break;
            case "LA":
            case "AL":
                EquipNamed(AssaultNade);
                break;
            case "AS":
            case "SA":
                EquipNamed(SniperAssault);
                break;
            case "AF":
            case "FA":
                EquipNamed(FlameMG);
                break;
            case "SF":
            case "FS":
                EquipNamed(FlameSniper);
                break;
            case "LF":
            case "FL":
                EquipNamed(FlameNade);
                break;
        }
    }

    static Type FindType(string name)
    {
        Type t = Type.GetType(name + ", Assembly-CSharp");
        if (t != null)
            return t;

        var asms = AppDomain.CurrentDomain.GetAssemblies();
        for (int i = 0; i < asms.Length; i++)
        {
            t = asms[i].GetType(name);
            if (t != null)
                return t;
        }
        return null;
    }
}
