using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P2-B 数据层生成/校验工具。
///
/// 【用途】
/// 把「从场景 + 代码提取出的真值」一次性写成 WeaponDefinition / WeaponDatabase 资产，
/// 免去在 Inspector 里手工填 10 把枪 × 十几项。
///
/// 【幂等】
/// 资产已存在时**原地覆盖字段**（保留 GUID），不会删了重建 —— 因为 WeaponDatabase 引用着它们。
/// 所以可以反复跑。
///
/// 【跑法】
///   * 编辑器菜单：Tools / GUNBOND / 生成武器数据库
///   * 无头：Unity -batchmode -executeMethod WeaponDataTools.GenerateBatch
/// </summary>
public static class WeaponDataTools
{
    const string DataRoot = "Assets/_Project/Data";
    const string WeaponDir = DataRoot + "/Weapons";

    // P2-B3：总表放 Resources 下 —— GunManager 用 Resources.Load("Data/WeaponDatabase") 取，免拖引用
    const string ResourcesRoot = "Assets/_Project/Resources";
    const string DbFolder = ResourcesRoot + "/Data";
    const string DbPath = DbFolder + "/WeaponDatabase.asset";

    // 今早第一版把总表写在这里，现已搬走；若还在就删掉，避免两份真相
    const string LegacyDbPath = DataRoot + "/WeaponDatabase.asset";

    // 教程资产（P2.5 会替换）。按 (guid, localFileID) 精确取子资产。
    const string FxPackGuid = "48a2338d5210ccd4b8c42030f6e0356e";
    const long FxGrenadeId = 1137210093971800031L;   // 榴弹爆炸特效
    const long FxSniperNadeId = 1137210093971800029L; // 狙击榴弹用的爆炸预制体
    const string SoundPackGuid = "3a77defcde1caaa40b6f7502547e0c4e";
    const long ExplosionSoundId = 8300000L;

    // ============================================================
    // 菜单
    // ============================================================

    [MenuItem("Tools/GUNBOND/生成武器数据库", false, 100)]
    public static void Generate()
    {
        EnsureFolders();

        if (AssetDatabase.LoadAssetAtPath<WeaponDatabase>(LegacyDbPath) != null)
        {
            AssetDatabase.DeleteAsset(LegacyDbPath);
            Debug.Log("[WeaponDataTools] 旧的 " + LegacyDbPath + " 已删除（总表已搬到 Resources 下）");
        }

        GameObject fxGrenade = LoadSub<GameObject>(FxPackGuid, FxGrenadeId);
        ParticleSystem fxGrenadePs = fxGrenade != null ? fxGrenade.GetComponent<ParticleSystem>() : null;
        if (fxGrenadePs == null)
            fxGrenadePs = LoadSub<ParticleSystem>(FxPackGuid, FxGrenadeId);

        GameObject fxSniperNade = LoadSub<GameObject>(FxPackGuid, FxSniperNadeId);
        ParticleSystem fxSniperNadePs = fxSniperNade != null ? fxSniperNade.GetComponent<ParticleSystem>() : null;
        if (fxSniperNadePs == null)
            fxSniperNadePs = LoadSub<ParticleSystem>(FxPackGuid, FxSniperNadeId);

        AudioClip boom = LoadSub<AudioClip>(SoundPackGuid, ExplosionSoundId);

        if (fxGrenadePs == null || fxSniperNadePs == null || boom == null)
        {
            Debug.LogWarning("[WeaponDataTools] 爆炸特效/音效没能按 guid 取到（P2.5 换素材后会变），" +
                             "相关字段留空；运行时会退回程序化爆炸（FlameFx.PlayExplosion）。" +
                             " fxGrenade=" + (fxGrenadePs != null) + " fxSniperNade=" + (fxSniperNadePs != null) + " boom=" + (boom != null));
        }

        // ---------------- 基础枪 ----------------

        var gl = GetOrCreate("GL");
        gl.id = "GL";
        gl.displayName = "榴弹发射器";
        gl.description = "命中爆炸，范围伤害";
        gl.cardColor = new Color(0.72f, 0.42f, 0.12f, 0.95f);
        gl.fireMode = WeaponFireMode.Explosion;
        gl.aimMode = WeaponAimMode.Forward;
        gl.damage = 0f;                 // 只炸，不直伤
        gl.fireInterval = 1f;
        gl.ammoCost = 0.8f;
        gl.pierceLimit = 0;
        gl.explosionAnchor = ExplosionAnchor.HitPoint;
        gl.explosionRadius = 3f;
        gl.explosionDamage = 10f;
        gl.explosionYOffset = 5f;
        gl.explosionFx = fxGrenadePs;
        gl.explosionSound = boom;
        gl.explosionFxLifetime = 0.5f;
        gl.burnDps = 0f;
        gl.fireTrail = false;
        Save(gl);

        var sr = GetOrCreate("SR");
        sr.id = "SR";
        sr.displayName = "狙击枪";
        sr.description = "穿透射击，远程点杀";
        sr.cardColor = new Color(0.22f, 0.42f, 0.62f, 0.95f);
        sr.fireMode = WeaponFireMode.Pierce;
        sr.aimMode = WeaponAimMode.Forward;
        sr.damage = 10f;
        sr.fireInterval = 1f;
        sr.ammoCost = 0.4f;
        sr.pierceLimit = 0;             // 不限（全穿）
        sr.explosionRadius = 0f;
        sr.explosionDamage = 0f;
        sr.burnDps = 0f;
        sr.fireTrail = false;
        Save(sr);

        var ar = GetOrCreate("AR");
        ar.id = "AR";
        ar.displayName = "突击步枪";
        ar.description = "连射稳定，续航输出";
        ar.cardColor = new Color(0.28f, 0.55f, 0.32f, 0.95f);
        ar.fireMode = WeaponFireMode.Single;
        ar.aimMode = WeaponAimMode.Forward;
        ar.damage = 5f;
        ar.fireInterval = 0.2f;
        ar.ammoCost = 0.1f;
        ar.pierceLimit = 0;
        ar.explosionRadius = 0f;
        ar.explosionDamage = 0f;
        ar.burnDps = 0f;
        ar.fireTrail = false;
        Save(ar);

        var ft = GetOrCreate("FT");
        ft.id = "FT";
        ft.displayName = "火焰喷射器";
        ft.description = "按住喷火，近距持续伤害\n射程可调";
        ft.cardColor = new Color(0.78f, 0.22f, 0.08f, 0.95f);
        ft.fireMode = WeaponFireMode.Jet;
        ft.aimMode = WeaponAimMode.Forward;
        ft.damage = 1f;
        ft.fireInterval = 0.05f;
        ft.ammoCost = 0.05f;
        ft.jetRange = 8f;
        ft.jetRadius = 0.7f;
        ft.explosionRadius = 0f;
        ft.explosionDamage = 0f;
        ft.burnDps = 0f;                // 原 WeaponFlamethrower 并没有点燃，只是直伤
        ft.fireTrail = false;
        Save(ft);

        // ---------------- 融合结果 ----------------

        var srGl = GetOrCreate("SR+GL");
        srGl.id = "SR+GL";
        srGl.displayName = "狙击榴弹";
        srGl.description = "指向准心的爆炸激光";
        srGl.cardColor = new Color(0.55f, 0.35f, 0.18f, 0.95f);
        srGl.fireMode = WeaponFireMode.Explosion;
        srGl.aimMode = WeaponAimMode.Mouse;
        srGl.damage = 15f;              // 激光段（沿射线穿透）
        srGl.fireInterval = 2f;
        srGl.ammoCost = 1.2f;
        srGl.pierceLimit = 0;
        srGl.explosionAnchor = ExplosionAnchor.AimPoint;
        srGl.explosionRadius = 4f;
        srGl.explosionDamage = 15f;
        srGl.explosionYOffset = 5f;
        srGl.explosionFx = fxSniperNadePs;
        srGl.explosionSound = boom;
        srGl.explosionFxLifetime = 1f;
        srGl.burnDps = 0f;
        srGl.fireTrail = false;
        Save(srGl);

        var arSr = GetOrCreate("AR+SR");
        arSr.id = "AR+SR";
        arSr.displayName = "狙突击";
        arSr.description = "穿透连射";
        arSr.cardColor = new Color(0.25f, 0.48f, 0.5f, 0.95f);
        arSr.fireMode = WeaponFireMode.Pierce;
        arSr.aimMode = WeaponAimMode.Mouse;
        arSr.damage = 15f;
        arSr.fireInterval = 0.8f;
        arSr.ammoCost = 0.3f;
        arSr.pierceLimit = 0;
        arSr.explosionRadius = 0f;
        arSr.explosionDamage = 0f;
        arSr.burnDps = 0f;
        arSr.fireTrail = false;
        Save(arSr);

        var arGl = GetOrCreate("AR+GL");
        arGl.id = "AR+GL";
        arGl.displayName = "突击榴弹";
        arGl.description = "连射命中爆炸";
        arGl.cardColor = new Color(0.5f, 0.45f, 0.18f, 0.95f);
        arGl.fireMode = WeaponFireMode.Explosion;
        arGl.aimMode = WeaponAimMode.Forward;
        arGl.damage = 0f;
        arGl.fireInterval = 0.5f;
        arGl.ammoCost = 0.6f;
        arGl.pierceLimit = 0;
        arGl.explosionAnchor = ExplosionAnchor.HitPoint;
        arGl.explosionRadius = 2f;
        arGl.explosionDamage = 5f;
        arGl.explosionYOffset = 5f;
        arGl.explosionFx = fxGrenadePs;
        arGl.explosionSound = boom;
        arGl.explosionFxLifetime = 0.5f;
        arGl.burnDps = 0f;
        arGl.fireTrail = false;
        Save(arGl);

        var arFt = GetOrCreate("AR+FT");
        arFt.id = "AR+FT";
        arFt.displayName = "火焰机枪";
        arFt.description = "无喷火，击中点燃\n每秒 3 伤 · 伤害 7\n间隔 0.2 · 耗材 0.2";
        arFt.cardColor = new Color(0.72f, 0.22f, 0.1f, 0.95f);
        arFt.fireMode = WeaponFireMode.Single;
        arFt.aimMode = WeaponAimMode.Forward;
        arFt.damage = 7f;
        arFt.fireInterval = 0.2f;
        arFt.ammoCost = 0.2f;
        arFt.pierceLimit = 0;
        arFt.explosionRadius = 0f;
        arFt.explosionDamage = 0f;
        arFt.burnDps = 3f;
        arFt.burnOnHit = true;
        arFt.fireTrail = false;
        Save(arFt);

        var srFt = GetOrCreate("SR+FT");
        srFt.id = "SR+FT";
        srFt.displayName = "火焰狙击枪";
        srFt.description = "命中 12 伤，留下 2.5 秒火墙\n火墙每秒 3 伤 · 间隔 0.25\n耗材 0.8";
        srFt.cardColor = new Color(0.78f, 0.28f, 0.08f, 0.95f);
        srFt.fireMode = WeaponFireMode.Pierce;
        srFt.aimMode = WeaponAimMode.Mouse;
        srFt.damage = 12f;
        srFt.fireInterval = 0.25f;
        srFt.ammoCost = 0.8f;
        srFt.pierceLimit = 3;
        srFt.explosionRadius = 0f;
        srFt.explosionDamage = 0f;
        srFt.burnDps = 3f;
        srFt.burnOnHit = false;         // 点燃靠火墙，不靠直击
        srFt.fireTrail = true;
        srFt.trailDuration = 2.5f;
        srFt.trailDps = 3f;
        Save(srFt);

        var glFt = GetOrCreate("GL+FT");
        glFt.id = "GL+FT";
        glFt.displayName = "喷火榴弹";
        glFt.description = "喷火伤害 2.5，烧死爆炸\n半径 3 · 爆炸伤 7\n间隔 0.1 · 耗材 0.15";
        glFt.cardColor = new Color(0.7f, 0.18f, 0.08f, 0.95f);
        glFt.fireMode = WeaponFireMode.Jet;
        glFt.aimMode = WeaponAimMode.Forward;
        glFt.damage = 2.5f;
        glFt.fireInterval = 0.1f;
        glFt.ammoCost = 0.15f;
        glFt.jetRange = 8f;
        glFt.jetRadius = 0.75f;
        glFt.explosionAnchor = ExplosionAnchor.KillPoint;
        glFt.explosionRadius = 3f;
        glFt.explosionDamage = 7f;
        glFt.explosionYOffset = 0f;
        glFt.burnDps = 3f;
        glFt.burnOnHit = false;
        glFt.fireTrail = false;
        Save(glFt);

        // ---------------- 总表 ----------------

        WeaponDatabase db = AssetDatabase.LoadAssetAtPath<WeaponDatabase>(DbPath);
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<WeaponDatabase>();
            AssetDatabase.CreateAsset(db, DbPath);
        }

        db.weapons = new List<WeaponDefinition> { gl, sr, ar, ft, srGl, arSr, arGl, arFt, srFt, glFt };
        db.starterWeapons = new List<WeaponDefinition> { gl, sr, ar, ft };
        db.recipes = new List<FusionRecipe>
        {
            new FusionRecipe { resultId = "SR+GL", ingredientA = "SR", ingredientB = "GL" },
            new FusionRecipe { resultId = "AR+SR", ingredientA = "AR", ingredientB = "SR" },
            new FusionRecipe { resultId = "AR+GL", ingredientA = "AR", ingredientB = "GL" },
            new FusionRecipe { resultId = "AR+FT", ingredientA = "AR", ingredientB = "FT" },
            new FusionRecipe { resultId = "SR+FT", ingredientA = "SR", ingredientB = "FT" },
            new FusionRecipe { resultId = "GL+FT", ingredientA = "GL", ingredientB = "FT" },
        };
        db.Rebuild();
        EditorUtility.SetDirty(db);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[WeaponDataTools] 生成完成：" + db.weapons.Count + " 把武器 / " + db.recipes.Count + " 条配方 → " + DbPath);
        CountProblems();
    }

    /// <summary>无头入口：生成 → 有问题就非零退出码。</summary>
    public static void GenerateBatch()
    {
        int before = CountProblems();
        Generate();
        int after = CountProblems();
        AssetDatabase.SaveAssets();

        if (after > 0)
        {
            Debug.LogError("[WeaponDataTools] 批处理结束，校验有 " + after + " 个问题（之前 " + before + "）");
            EditorApplication.Exit(1);
        }
        Debug.Log("[WeaponDataTools] 批处理结束，校验 0 问题");
    }

    [MenuItem("Tools/GUNBOND/校验武器数据库", false, 101)]
    public static void ValidateMenu()
    {
        int n = CountProblems();
        if (n == 0)
            Debug.Log("[WeaponDataTools] 校验通过：融合表引用齐全，id 无重复。");
    }

    /// <summary>对拍用：一键切换 GunManager.useDataDriven。</summary>
    [MenuItem("Tools/GUNBOND/切换数据驱动（对拍用）", false, 102)]
    public static void ToggleDataDriven()
    {
        GunManager gm = UnityEngine.Object.FindObjectOfType<GunManager>(true);
        if (gm == null)
        {
            Debug.LogError("[WeaponDataTools] 当前场景里找不到 GunManager（先打开 Gunbond_Main 场景）");
            return;
        }

        gm.useDataDriven = !gm.useDataDriven;
        EditorUtility.SetDirty(gm);
        UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gm.gameObject.scene);
        Debug.Log("[WeaponDataTools] useDataDriven = " + gm.useDataDriven +
                  "（对象：" + gm.gameObject.name + "）→ 按 Ctrl+S 保存场景后进 Play");
    }

    static int CountProblems()
    {
        WeaponDatabase db = AssetDatabase.LoadAssetAtPath<WeaponDatabase>(DbPath);
        if (db == null)
        {
            Debug.LogError("[WeaponDataTools] 找不到 " + DbPath);
            return 1;
        }

        var problems = new List<string>();
        var seen = new HashSet<string>();

        for (int i = 0; i < db.weapons.Count; i++)
        {
            WeaponDefinition w = db.weapons[i];
            if (w == null) { problems.Add("weapons[" + i + "] 是空引用"); continue; }
            if (string.IsNullOrEmpty(w.id)) { problems.Add("weapons[" + i + "] 没有 id（" + w.name + "）"); continue; }
            if (!seen.Add(w.id)) problems.Add("武器 id 重复：" + w.id);
        }

        for (int i = 0; i < db.recipes.Count; i++)
        {
            FusionRecipe r = db.recipes[i];
            if (r == null) { problems.Add("recipes[" + i + "] 是空引用"); continue; }
            if (db.Find(r.resultId) == null) problems.Add("配方 " + r.ingredientA + "+" + r.ingredientB + " 的结果 " + r.resultId + " 不在武器表里");
            if (db.Find(r.ingredientA) == null) problems.Add("配方 " + r.resultId + " 的成分 " + r.ingredientA + " 不在武器表里");
            if (db.Find(r.ingredientB) == null) problems.Add("配方 " + r.resultId + " 的成分 " + r.ingredientB + " 不在武器表里");
        }

        for (int i = 0; i < problems.Count; i++)
            Debug.LogError("[WeaponDataTools] " + problems[i]);

        return problems.Count;
    }

    // ============================================================
    // 小工具
    // ============================================================

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(DataRoot))
            AssetDatabase.CreateFolder("Assets/_Project", "Data");
        if (!AssetDatabase.IsValidFolder(WeaponDir))
            AssetDatabase.CreateFolder(DataRoot, "Weapons");
        if (!AssetDatabase.IsValidFolder(ResourcesRoot))
            AssetDatabase.CreateFolder("Assets/_Project", "Resources");
        if (!AssetDatabase.IsValidFolder(DbFolder))
            AssetDatabase.CreateFolder(ResourcesRoot, "Data");
    }

    static WeaponDefinition GetOrCreate(string id)
    {
        string path = WeaponDir + "/Weapon_" + id.Replace('+', '_') + ".asset";
        WeaponDefinition w = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
        if (w == null)
        {
            w = ScriptableObject.CreateInstance<WeaponDefinition>();
            AssetDatabase.CreateAsset(w, path);
        }
        return w;
    }

    static void Save(WeaponDefinition w)
    {
        EditorUtility.SetDirty(w);
    }

    /// <summary>按 (guid, localFileID) 精确取子资产。找不到返回 null。</summary>
    static T LoadSub<T>(string guid, long localId) where T : Object
    {
        string path = AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(path))
            return null;

        Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] == null || !(all[i] is T))
                continue;

            string g;
            long id;
            if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(all[i], out g, out id) && id == localId)
                return all[i] as T;
        }
        return null;
    }
}
