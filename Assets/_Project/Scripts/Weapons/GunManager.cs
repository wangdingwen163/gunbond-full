using UnityEngine;

/// <summary>
/// 武器管理器 —— 只负责「现在拿哪把枪」。
///
/// 【P2-B · M4 之后】只剩一条路：数据驱动。
///   数值 = WeaponDatabase（Resources/Data/WeaponDatabase.asset）
///   执行 = WeaponRuntime（一个类吃下原来 10 个武器类）
///   新增一条融合 = 改数据表，不改代码。
///
/// 原来的旧路径（反射按类名找 10 个硬编码武器类 + 两套 switch）已随 M4 删除。
/// 【执行顺序】设为 -100，保证 GunManager.Awake() 比同物体上的其他组件（尤其 MaterialWallet，
/// 它会在 Awake 里创建 GunSelectUI）更早跑 —— 否则 instance 还没赋值，UI 会拿不到数据表。
/// </summary>
[DefaultExecutionOrder(-100)]
public class GunManager : MonoBehaviour
{
    public static GunManager instance;

    [Tooltip("当前生效的武器执行器（运行时自动填）")]
    public MonoBehaviour currentWeapon;

    /// <summary>Resources 下的相对路径（不带扩展名）。</summary>
    const string DbResourcePath = "Data/WeaponDatabase";

    WeaponDatabase database;
    WeaponRuntime runtime;
    WeaponDefinition currentDef;

    /// <summary>武器总表。懒加载 —— 谁先问谁触发，避免 Awake/Start 顺序问题。</summary>
    /// <summary>【P4-12 ①】当前武器定义（HUD 显示枪名用）。</summary>
    public WeaponDefinition CurrentDef { get { return currentDef; } }

    /// <summary>【P4-12 ①】换枪广播：参数为新的武器定义（卸枪时为 null）。</summary>
    public static event System.Action<WeaponDefinition> OnWeaponChanged;

    public WeaponDatabase Database
    {
        get
        {
            if (database == null)
            {
                database = Resources.Load<WeaponDatabase>(DbResourcePath);
                if (database != null)
                    database.Rebuild();
                else
                    Debug.LogError("[GunManager] 取不到 Resources/" + DbResourcePath +
                                   " → 跑一次菜单 Tools/GUNBOND/生成武器数据库");
            }
            return database;
        }
    }

    static WeaponDatabase fallbackDb;

    /// <summary>
    /// 【P2-C2b 修复】**不依赖 GunManager 实例是否已 Awake** 的数据表入口。
    /// 背景：重开一局时 MaterialWallet 在自己的 Awake 里创建 GunSelectUI，
    ///   而 GunSelectUI 要立刻查数据表才能建卡；此时 GunManager.Awake 可能还没跑。
    ///   原来 GunSelectUI 走 `GunManager.instance.Database` → instance 为 null → 献不到表
    ///   → 建不出开局面板 → “找不到点开始的地方”（鼎文实测）。
    /// 数据表本身就是 Resources 资源，根本不需要等任何实例。
    /// </summary>
    public static WeaponDatabase DatabaseAny
    {
        get
        {
            if (instance != null)
                return instance.Database;

            if (fallbackDb == null)
            {
                fallbackDb = Resources.Load<WeaponDatabase>(DbResourcePath);
                if (fallbackDb != null)
                    fallbackDb.Rebuild();
                else
                    Debug.LogError("[GunManager] 取不到 Resources/" + DbResourcePath +
                                   " → 跑一次菜单 Tools/GUNBOND/生成武器数据库");
            }
            return fallbackDb;
        }
    }

    void Awake()
    {
        instance = this;
        enabled = true;
        GunMuzzle.Ensure(Host());
    }

    void Start()
    {
        EnsureRuntime();
        DisableAll();
    }

    /// <summary>武器所在的那个子物体（射击原点，M4 迁移时确认叫 GunBarrelEnd）。</summary>
    GameObject Host()
    {
        if (runtime != null)
            return runtime.gameObject;

        WeaponRuntime r = GetComponentInChildren<WeaponRuntime>(true);
        if (r != null)
            return r.gameObject;

        return gameObject;
    }

    void EnsureRuntime()
    {
        GameObject host = Host();
        runtime = host.GetComponent<WeaponRuntime>();
        if (runtime == null)
            runtime = host.AddComponent<WeaponRuntime>();
        runtime.enabled = false;
    }

    // ============================================================
    // 装备
    // ============================================================

    /// <summary>装备第 index 个初始枪（开局四选一）。</summary>
    public void EquipSlot(int index)
    {
        EquipStarter(index);
    }

    /// <summary>按初始槽位装备。</summary>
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
    /// 按 id 装备。也接受旧的两位代号（"LS"/"AF"…），会自动翻译 ——
    /// 保留是为了兼容还没改完的老调用点。
    /// </summary>
    public void EquipId(string idOrLegacyCode)
    {
        WeaponDatabase db = Database;
        if (db == null)
            return;

        WeaponDefinition d = db.Find(idOrLegacyCode);
        if (d == null)
        {
            Debug.LogWarning("[GunManager] 找不到武器定义：" + idOrLegacyCode);
            return;
        }
        EquipDefinition(d);
    }

    /// <summary>等价于 EquipId（语义：融合出一把枪）。</summary>
    public void EquipCombo(string id)
    {
        EquipId(id);
    }

    void EquipDefinition(WeaponDefinition d)
    {
        if (d == null)
            return;

        EnsureRuntime();
        runtime.Configure(d);
        runtime.enabled = true;
        currentWeapon = runtime;
        currentDef = d;
        // 【4a③】融合件保底 +8%：只要 id 里带 '+' 就算融合件
        CombatUtil.fusedDamageMul = (d != null && d.id != null && d.id.Contains("+")) ? 1.08f : 1f;
        Debug.Log("[FUSED] " + (d != null ? d.id : "null") + " 伤害乘区 ×" + CombatUtil.fusedDamageMul.ToString("F2"));

        // 【P4-12 ①】广播给 HUD —— 换枪提示要能立刻看见，不能等玩家自己发现
        var cb = OnWeaponChanged;
        if (cb != null) cb(d);
    }

    public void DisableAll()
    {
        if (runtime != null)
            runtime.enabled = false;

        currentWeapon = null;
        currentDef = null;
        CombatUtil.fusedDamageMul = 1f;
        var cbClear = OnWeaponChanged;
        if (cbClear != null) cbClear(null);
        HideOrphanFlameJets(false);

        GameObject host = Host();
        if (host == null)
            return;

        GunMuzzle fx = host.GetComponent<GunMuzzle>();
        if (fx != null)
        {
            fx.HideNow();
            return;
        }

        LineRenderer lr = host.GetComponent<LineRenderer>();
        if (lr != null)
            lr.enabled = false;
    }

    void HideOrphanFlameJets(bool destroy)
    {
        GameObject host = Host();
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

    /// <summary>【P2-C1】按「基础枪 × 材料」装备。</summary>
    public void EquipFusion(string baseGunId, string materialId)
    {
        WeaponDatabase db = Database;
        if (db == null)
            return;

        WeaponDefinition d = db.ResolveFusion(baseGunId, materialId);
        if (d == null)
        {
            Debug.LogWarning("[GunManager] 没有配方：" + baseGunId + " × " + materialId);
            return;
        }
        EquipDefinition(d);
    }
}
