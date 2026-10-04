using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// P2-C1 数据层生成/校验工具。
///
/// 【数据模型】融合 = 基础枪 × 材料 → 结果枪
///   5 基础枪 × 6 材料 = 30 条配方（P2-B 时是「枪 × 枪」，最多只能 10 条）
///
/// 【为什么这里要算而不是手写 30 份表】
/// 30 个结果武器 = 基础枪的 fireMode/数值 + 材料的修饰。
/// 手写 30 份 × 30 个字段 = 900 个数字，必然出错；用代码组合则只有 5+6 份输入。
/// 但**运行时完全不依赖这段代码** —— 生成完之后，游戏只读资产。
///
/// 【幂等】资产已存在则原地覆盖字段（保留 GUID），可反复跑。
/// 不在新集合里的旧 Weapon_*.asset 会被删除（P2-B 的枪×枪结果已作废）。
///
/// 【跑法】菜单 Tools/GUNBOND/生成武器数据库 · 或 -executeMethod WeaponDataTools.GenerateBatch
/// </summary>
public static class WeaponDataTools
{
    const string DataRoot = "Assets/_Project/Data";
    const string WeaponDir = DataRoot + "/Weapons";
    const string MaterialDir = DataRoot + "/Materials";
    const string ResourcesRoot = "Assets/_Project/Resources";
    const string DbFolder = ResourcesRoot + "/Data";
    const string DbPath = DbFolder + "/WeaponDatabase.asset";
    const string LegacyDbPath = DataRoot + "/WeaponDatabase.asset";

    // 教程资产（P2.5 会替换）。按 (guid, localFileID) 精确取子资产。
    const string FxPackGuid = "48a2338d5210ccd4b8c42030f6e0356e";
    const long FxGrenadeId = 1137210093971800031L;
    const long FxSniperNadeId = 1137210093971800029L;
    const string SoundPackGuid = "3a77defcde1caaa40b6f7502547e0c4e";
    const long ExplosionSoundId = 8300000L;

    // ============================================================
    // 基础枪（第一条轴）
    // ============================================================

    struct Base
    {
        public string id, name, suffix, desc;
        public Color color;
        public WeaponFireMode mode;
        public WeaponAimMode aim;
        public float dmg, interval, ammo;
        public int pierce;
        public float expR, expDmg, expY, expLife;
        public ExplosionAnchor anchor;
        public float jetRange, jetR;
        public float merge;
    }

    static Base[] Bases()
    {
        return new[]
        {
            new Base { id = "GL", name = "榴弹发射器", suffix = "榴弹", desc = "命中爆炸，范围伤害",
                       color = new Color(0.72f, 0.42f, 0.12f), mode = WeaponFireMode.Explosion, aim = WeaponAimMode.Forward,
                       dmg = 0f, interval = 1f, ammo = 0.8f, pierce = 0,
                       expR = 3f, expDmg = 10f, expY = 5f, expLife = 0.5f, anchor = ExplosionAnchor.HitPoint },

            new Base { id = "SR", name = "狙击枪", suffix = "狙击", desc = "穿透射击，远程点杀",
                       color = new Color(0.22f, 0.42f, 0.62f), mode = WeaponFireMode.Pierce, aim = WeaponAimMode.Forward,
                       dmg = 10f, interval = 1f, ammo = 0.4f, pierce = 0 },

            new Base { id = "AR", name = "突击步枪", suffix = "步枪", desc = "连射稳定，续航输出",
                       color = new Color(0.28f, 0.55f, 0.32f), mode = WeaponFireMode.Single, aim = WeaponAimMode.Forward,
                       dmg = 5f, interval = 0.2f, ammo = 0.1f, pierce = 0 },

            new Base { id = "FT", name = "火焰喷射器", suffix = "喷射", desc = "按住喷火，近距持续伤害",
                       color = new Color(0.78f, 0.22f, 0.08f), mode = WeaponFireMode.Jet, aim = WeaponAimMode.Forward,
                       dmg = 1f, interval = 0.05f, ammo = 0.05f, pierce = 0, jetRange = 8f, jetR = 0.7f, merge = 0.4f },

            new Base { id = "SG", name = "霰弹枪", suffix = "霰弹", desc = "一次打穿一排，近距爆发",
                       color = new Color(0.62f, 0.52f, 0.20f), mode = WeaponFireMode.Pierce, aim = WeaponAimMode.Forward,
                       dmg = 4f, interval = 0.6f, ammo = 0.5f, pierce = 5 },
        };
    }

    // ============================================================
    // 融合材料（第二条轴）—— 每一条都是「行为」，不是「数值」
    // ============================================================

    struct Mat
    {
        public string id, prefix, name, desc;
        public Color color;
        public float burnDps; public bool burnOnHit;
        public int pierceAdd;
        public float expR, expDmg;
        public bool frost; public float frostDur, frostSlow, frostVuln;
        public int siphonHp; public float siphonMat;
    }

    static Mat[] Mats()
    {
        return new[]
        {
            new Mat { id = "BURN", prefix = "灼焰", name = "灼焰核心", desc = "命中后持续燃烧",
                      color = new Color(0.85f, 0.35f, 0.10f), burnDps = 4f, burnOnHit = true },

            new Mat { id = "PIERCE", prefix = "穿甲", name = "穿甲核心", desc = "一条线打穿一整排",
                      color = new Color(0.55f, 0.60f, 0.65f), pierceAdd = 3 },

            new Mat { id = "BLAST", prefix = "爆裂", name = "爆裂核心", desc = "命中点球形爆炸",
                      color = new Color(0.80f, 0.55f, 0.15f), expR = 2.5f, expDmg = 8f },

            new Mat { id = "FRAG", prefix = "破片", name = "破片核心", desc = "击杀时炸开并向溅射目标点火",
                      color = new Color(0.70f, 0.30f, 0.15f), expR = 3f, expDmg = 7f, burnDps = 3f, burnOnHit = false },

            new Mat { id = "FROST", prefix = "霜冻", name = "霜冻核心", desc = "命中减速并提高其受到的伤害",
                      color = new Color(0.35f, 0.60f, 0.95f), frost = true, frostDur = 2.5f, frostSlow = 0.5f, frostVuln = 0.3f },

            new Mat { id = "SIPHON", prefix = "噬血", name = "噬血核心", desc = "命中回复生命与材料",
                      color = new Color(0.65f, 0.20f, 0.35f), siphonHp = 2, siphonMat = 1.5f },
        };
    }

    // ============================================================

    [MenuItem("Tools/GUNBOND/生成武器数据库", false, 100)]
    public static void Generate()
    {
        EnsureFolders();

        if (AssetDatabase.LoadAssetAtPath<WeaponDatabase>(LegacyDbPath) != null)
            AssetDatabase.DeleteAsset(LegacyDbPath);

        ParticleSystem fxGrenade = SubFx(FxGrenadeId);
        ParticleSystem fxSniperNade = SubFx(FxSniperNadeId);
        AudioClip boom = LoadSub<AudioClip>(SoundPackGuid, ExplosionSoundId);
        if (fxGrenade == null || boom == null)
            Debug.LogWarning("[WeaponDataTools] 爆炸特效/音效没能按 guid 取到（P2.5 换素材后会变），留空即可。");

        Base[] bases = Bases();
        Mat[] mats = Mats();

        // ---- 基础枪 ----
        var baseDefs = new List<WeaponDefinition>();
        for (int i = 0; i < bases.Length; i++)
        {
            Base b = bases[i];
            WeaponDefinition w = GetOrCreate(b.id);
            Reset(w);
            w.id = b.id;
            w.displayName = b.name;
            w.description = b.desc;
            w.cardColor = b.color;
            w.fireMode = b.mode;
            w.aimMode = b.aim;
            w.damage = b.dmg;
            w.fireInterval = b.interval;
            w.ammoCost = b.ammo;
            w.pierceLimit = b.pierce;
            w.explosionAnchor = b.anchor;
            w.explosionRadius = b.expR;
            w.explosionDamage = b.expDmg;
            w.explosionYOffset = b.expY;
            w.explosionFx = fxGrenade;
            w.explosionSound = boom;
            w.explosionFxLifetime = b.expLife;
            w.jetRange = b.jetRange > 0f ? b.jetRange : 8f;
            w.jetRadius = b.jetR > 0f ? b.jetR : 0.7f;
            w.damageMergeWindow = b.merge;
            Save(w);
            baseDefs.Add(w);
        }

        // ---- 材料 ----
        var matDefs = new List<FusionMaterial>();
        for (int i = 0; i < mats.Length; i++)
        {
            Mat m = mats[i];
            FusionMaterial fm = GetOrCreateMat(m.id);
            fm.id = m.id;
            fm.displayName = m.name;
            fm.description = m.desc;
            fm.cardColor = m.color;
            EditorUtility.SetDirty(fm);
            matDefs.Add(fm);
        }

        // ---- 30 个结果 = 基础枪 × 材料 ----
        var results = new List<WeaponDefinition>();
        var recipes = new List<FusionRecipe>();

        for (int bi = 0; bi < bases.Length; bi++)
        {
            Base b = bases[bi];
            for (int mi = 0; mi < mats.Length; mi++)
            {
                Mat m = mats[mi];
                string id = b.id + "+" + m.id;

                WeaponDefinition w = GetOrCreate(id);
                Reset(w);
                w.id = id;
                w.displayName = m.prefix + b.suffix;
                w.description = m.desc + "\n" + b.name + "基底";
                w.cardColor = Color.Lerp(b.color, m.color, 0.5f);
                w.fireMode = b.mode;
                w.aimMode = b.aim;
                w.damage = b.dmg;
                w.fireInterval = b.interval;
                w.ammoCost = b.ammo;
                w.pierceLimit = b.pierce + m.pierceAdd;

                // 爆炸：半径取较大者，伤害相加（结果既能保留基础枪的爆炸，又叠加材料的）
                // 【P2-C5b】材料带来的爆炸要按「基础枪射速」缩放：
                //   原来 r = Max(b.expR, m.expR) —— 突击步枪（5 发/秒）也能吃到 r=2.5 的圈，
                //   每发都炸 → 鼎文反馈「周边爆裂范围较大，有些夸张」。
                //   现在：射速越快，材料爆炸越小
                //   （SR/GL 1 发/秒 → 不变；AR 5 发/秒 → x0.45；FT 20 发/秒 → x0.35 下限）
                float sps = b.interval > 0f ? 1f / b.interval : 1f;
                float mScale = Mathf.Clamp(Mathf.Sqrt(1f / Mathf.Max(0.05f, sps)), 0.35f, 1f);
                float r = Mathf.Max(b.expR, m.expR * mScale);
                float d = b.expDmg + m.expDmg * mScale;
                w.explosionRadius = r;
                w.explosionDamage = d;
                w.explosionYOffset = b.expY > 0f ? b.expY : 5f;
                w.explosionFx = r > 0f ? fxGrenade : null;
                w.explosionSound = r > 0f ? boom : null;
                w.explosionFxLifetime = b.expLife;
                if (m.expR > 0f)
                    w.explosionAnchor = m.id == "FRAG" ? ExplosionAnchor.KillPoint : ExplosionAnchor.HitPoint;
                else
                    w.explosionAnchor = b.anchor;

                // 高频武器（喷火）上的「命中爆炸」要节流，否则 20 次/秒全图爆炸
                if (b.mode == WeaponFireMode.Jet && w.explosionRadius > 0f
                    && w.explosionAnchor == ExplosionAnchor.HitPoint)
                    w.hitExplosionCooldown = 0.5f;

                w.jetRange = b.jetRange > 0f ? b.jetRange : 8f;
                w.jetRadius = b.jetR > 0f ? b.jetR : 0.7f;

                w.burnDps = m.burnDps;
                w.burnOnHit = m.burnOnHit;

                w.frostOnHit = m.frost;
                w.frostDuration = m.frostDur > 0f ? m.frostDur : 2.5f;
                w.frostSlow = m.frostSlow > 0f ? m.frostSlow : 0.5f;
                w.frostVulnerability = m.frostVuln > 0f ? m.frostVuln : 0.3f;

                w.siphonHealth = m.siphonHp;
                w.siphonMaterial = m.siphonMat;

                w.damageMergeWindow = b.merge;

                Save(w);
                results.Add(w);

                recipes.Add(new FusionRecipe { resultId = id, baseGunId = b.id, materialId = m.id });
            }
        }

        // ---- 总表 ----
        WeaponDatabase db = AssetDatabase.LoadAssetAtPath<WeaponDatabase>(DbPath);
        if (db == null)
        {
            db = ScriptableObject.CreateInstance<WeaponDatabase>();
            AssetDatabase.CreateAsset(db, DbPath);
        }

        db.weapons = new List<WeaponDefinition>(baseDefs);
        db.weapons.AddRange(results);
        db.starterWeapons = new List<WeaponDefinition>(baseDefs);
        db.materials = new List<FusionMaterial>(matDefs);
        db.recipes = recipes;
        db.Rebuild();
        EditorUtility.SetDirty(db);

        PruneOldWeapons(db);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[WeaponDataTools] 生成完成：" + db.weapons.Count + " 把武器 / " +
                  db.materials.Count + " 种材料 / " + db.recipes.Count + " 条配方 → " + DbPath);
        CountProblems();
    }

    /// <summary>删掉不在总表里的旧 Weapon_*.asset（P2-B 的枪×枪结果已作废）。</summary>
    static void PruneOldWeapons(WeaponDatabase db)
    {
        var keep = new HashSet<string>();
        for (int i = 0; i < db.weapons.Count; i++)
            if (db.weapons[i] != null)
                keep.Add("Weapon_" + db.weapons[i].id.Replace('+', '_') + ".asset");

        string[] guids = AssetDatabase.FindAssets("t:WeaponDefinition", new[] { WeaponDir });
        int removed = 0;
        for (int i = 0; i < guids.Length; i++)
        {
            string p = AssetDatabase.GUIDToAssetPath(guids[i]);
            string f = System.IO.Path.GetFileName(p);
            if (keep.Contains(f))
                continue;
            AssetDatabase.DeleteAsset(p);
            Debug.Log("[WeaponDataTools] 删除作废资产 " + f);
            removed++;
        }
        if (removed > 0)
            Debug.Log("[WeaponDataTools] 共删除 " + removed + " 个作废武器资产");
    }

    /// <summary>无头入口：生成 → 有问题就非零退出码。</summary>
    public static void GenerateBatch()
    {
        Generate();
        AssetDatabase.SaveAssets();
        int n = CountProblems();
        if (n > 0)
        {
            Debug.LogError("[WeaponDataTools] 批处理结束，校验有 " + n + " 个问题");
            EditorApplication.Exit(1);
        }
        Debug.Log("[WeaponDataTools] 批处理结束，校验 0 问题");
    }

    [MenuItem("Tools/GUNBOND/校验武器数据库", false, 101)]
    public static void ValidateMenu()
    {
        if (CountProblems() == 0)
            Debug.Log("[WeaponDataTools] 校验通过：武器/材料 id 无重复，配方引用齐全。");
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

        var seenMat = new HashSet<string>();
        for (int i = 0; i < db.materials.Count; i++)
        {
            FusionMaterial m = db.materials[i];
            if (m == null) { problems.Add("materials[" + i + "] 是空引用"); continue; }
            if (string.IsNullOrEmpty(m.id)) { problems.Add("materials[" + i + "] 没有 id（" + m.name + "）"); continue; }
            if (!seenMat.Add(m.id)) problems.Add("材料 id 重复：" + m.id);
        }

        var pairs = new HashSet<string>();
        for (int i = 0; i < db.recipes.Count; i++)
        {
            FusionRecipe r = db.recipes[i];
            if (r == null) { problems.Add("recipes[" + i + "] 是空引用"); continue; }
            if (db.Find(r.resultId) == null) problems.Add("配方 " + r.baseGunId + "+" + r.materialId + " 的结果 " + r.resultId + " 不在武器表里");
            if (db.Find(r.baseGunId) == null) problems.Add("配方的成分枪 " + r.baseGunId + " 不在武器表里");
            if (db.FindMaterial(r.materialId) == null) problems.Add("配方的材料 " + r.materialId + " 不在材料表里");
            string key = r.baseGunId + "+" + r.materialId;
            if (!pairs.Add(key)) problems.Add("重复配方：" + key);
        }

        for (int i = 0; i < problems.Count; i++)
            Debug.LogError("[WeaponDataTools] " + problems[i]);

        return problems.Count;
    }

    // ============================================================

    /// <summary>把可选字段清零 —— 资产是原地覆盖的，上一种组合的残留值必须清掉。</summary>
    static void Reset(WeaponDefinition w)
    {
        w.explosionAnchor = ExplosionAnchor.HitPoint;
        w.explosionRadius = 0f;
        w.explosionDamage = 0f;
        w.explosionYOffset = 0f;
        w.explosionFx = null;
        w.explosionSound = null;
        w.explosionFxLifetime = 0f;
        w.hitExplosionCooldown = 0f;
        w.burnDps = 0f;
        w.burnOnHit = true;
        w.frostOnHit = false;
        w.frostDuration = 2.5f;
        w.frostSlow = 0.5f;
        w.frostVulnerability = 0.3f;
        w.siphonHealth = 0;
        w.siphonMaterial = 0f;
        w.fireTrail = false;
        w.trailDuration = 0f;
        w.trailDps = 0f;
        w.damageMergeWindow = 0f;
        w.fireSound = null;
    }

    static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(DataRoot))
            AssetDatabase.CreateFolder("Assets/_Project", "Data");
        if (!AssetDatabase.IsValidFolder(WeaponDir))
            AssetDatabase.CreateFolder(DataRoot, "Weapons");
        if (!AssetDatabase.IsValidFolder(MaterialDir))
            AssetDatabase.CreateFolder(DataRoot, "Materials");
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

    static FusionMaterial GetOrCreateMat(string id)
    {
        string path = MaterialDir + "/Material_" + id + ".asset";
        FusionMaterial m = AssetDatabase.LoadAssetAtPath<FusionMaterial>(path);
        if (m == null)
        {
            m = ScriptableObject.CreateInstance<FusionMaterial>();
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    static void Save(WeaponDefinition w)
    {
        EditorUtility.SetDirty(w);
    }

    static ParticleSystem SubFx(long localId)
    {
        GameObject go = LoadSub<GameObject>(FxPackGuid, localId);
        if (go != null)
        {
            ParticleSystem ps = go.GetComponent<ParticleSystem>();
            if (ps != null)
                return ps;
        }
        return LoadSub<ParticleSystem>(FxPackGuid, localId);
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
