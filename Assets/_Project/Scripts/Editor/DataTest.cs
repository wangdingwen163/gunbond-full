using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEditor;

/// <summary>
/// 【自测】编辑模式集成测试（不依赖 Play 模式 —— batchmode 下 EnterPlaymode() 会挂）。
///   A) 数据层：5 基础枪 + 6 材料 + 30 配方 的字段与映射逐项断言
///   B) UI 构建：临时造 Canvas + 单例，真跑 Build() / RebuildFusion()，数卡片
///   C) 合成落地：逐条走 SecondSelect（扣料 + 装备）
/// 跑法：Unity -batchmode -executeMethod DataTest.Run
/// </summary>
public static class DataTest
{
    static int passed;
    static int failed;

    /// <summary>菜单入口（编辑器内手跑）。
    ///   ⚠️ 会临时创建 Canvas / 单例对象，跑完场景可能被标记为「已修改」——
    ///   如果不想存，关掉时选「不保存」即可。</summary>
    [MenuItem("Tools/GUNBOND/自测（数据 + UI + 合成）", false, 102)]
    public static void RunFromMenu()
    {
        Execute();
        string s = "[Test] ===== 通过 " + passed + " · 失败 " + failed + " =====";
        if (failed == 0)
            Debug.Log(s);
        else
            Debug.LogError(s + "   ← 有失败项，往上翻红色行");
    }

    /// <summary>batchmode 入口：跑完按失败数退出。</summary>
    public static void Run()
    {
        Execute();
        Debug.Log("[Test] ===== 通过 " + passed + " · 失败 " + failed + " =====");
        EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    static void Execute()
    {
        passed = 0;
        failed = 0;

        StageData();
        StageUi();
        StageSelect();
        StageCodex();
        StageEnemyBuff();
    }

    // ============================================================
    // A) 数据层
    // ============================================================

    /// <summary>【P2-C3】融合图鉴：清空 / 计数 / 全 30 条标记 / 去重 / Has。</summary>
    static void StageCodex()
    {
        Debug.Log("[Test] ----- D 融合图鉴 -----");

        WeaponDatabase db = Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
        if (db == null)
        {
            Fail("图鉴：取不到 WeaponDatabase");
            return;
        }
        db.Rebuild();

        FusionCodex.Reset();
        Check("图鉴 清空后 = 0", FusionCodex.Count == 0, "count=" + FusionCodex.Count);

        Check("图鉴 总数 = 配方数 " + db.recipes.Count,
              FusionCodex.Total(db) == db.recipes.Count, "total=" + FusionCodex.Total(db));

        int firstTrue = 0;
        for (int i = 0; i < db.recipes.Count; i++)
        {
            WeaponDefinition w = db.Find(db.recipes[i].resultId);
            if (w == null)
            {
                Fail("配方结果不存在：" + db.recipes[i].resultId);
                continue;
            }
            if (FusionCodex.Mark(w.id))
                firstTrue++;
        }
        Check("图鉴 全部首次标记都返回 true", firstTrue == db.recipes.Count, "true=" + firstTrue);
        Check("图鉴 标记后计数 = 配方数", FusionCodex.Count == db.recipes.Count, "count=" + FusionCodex.Count);

        int secondTrue = 0;
        for (int i = 0; i < db.recipes.Count; i++)
            if (FusionCodex.Mark(db.recipes[i].resultId))
                secondTrue++;
        Check("图鉴 重复标记不再增加", secondTrue == 0 && FusionCodex.Count == db.recipes.Count,
              "dupTrue=" + secondTrue + " count=" + FusionCodex.Count);

        int hasAll = 0;
        for (int i = 0; i < db.recipes.Count; i++)
            if (FusionCodex.Has(db.recipes[i].resultId))
                hasAll++;
        Check("图鉴 Has 全命中", hasAll == db.recipes.Count, "has=" + hasAll);

        Check("图鉴 未标记的 id 返回 false", !FusionCodex.Has("NOT_A_REAL_ID"), "Has(NOT_A_REAL_ID)=false");

        FusionCodex.Reset();
        Check("图鉴 复位后 = 0（自测不留脏数据）", FusionCodex.Count == 0, "count=" + FusionCodex.Count);
    }

    /// <summary>【P2-C2】敌人进化显示：明细层数 / 一行摘要 / 倍率反推文案。
    ///   ⚠️ 本阶段会重置动态平衡状态（等同重开一局）。</summary>
    static void StageEnemyBuff()
    {
        Debug.Log("[Test] ----- E 敌人进化显示（会重置平衡状态）-----");

        BuffRuntime.Reset();

        // 【S2-c】断言走 L.T：函数已本地化，硬编码中文在英文存档下会假红。
        //   数值（82 / 18 / 60）仍是测试独立给出的期望值 —— 不是在拿函数输出自证。
        Check("熊 初始：尚未被强化",
              BuffRuntime.EnemyBuffSummary(EnemyKind.Bear) == L.T("尚未被强化"),
              BuffRuntime.EnemyBuffSummary(EnemyKind.Bear));
        Check("熊 初始：明细为空", BuffRuntime.EnemyBuffLines(EnemyKind.Bear).Length == 0,
              "n=" + BuffRuntime.EnemyBuffLines(EnemyKind.Bear).Length);

        BuffRuntime.ApplyEnemy(EnemyKind.Bear, EnemyBuffId.Hp, 35f);
        BuffRuntime.ApplyEnemy(EnemyKind.Bear, EnemyBuffId.Hp, 35f);
        BuffRuntime.ApplyEnemy(EnemyKind.Bear, EnemyBuffId.Speed, 18f);

        var s = BuffRuntime.Get(EnemyKind.Bear);
        Check("熊 buffLayers = 3", s.buffLayers == 3, "layers=" + s.buffLayers);
        Check("熊 生命明细 = 2 层", s.layers[(int)EnemyBuffId.Hp] == 2, "hp=" + s.layers[(int)EnemyBuffId.Hp]);
        Check("熊 速度明细 = 1 层", s.layers[(int)EnemyBuffId.Speed] == 1, "sp=" + s.layers[(int)EnemyBuffId.Speed]);
        Check("熊 伤害明细 = 0 层", s.layers[(int)EnemyBuffId.Damage] == 0, "dmg=" + s.layers[(int)EnemyBuffId.Damage]);
        Check("熊 生命倍率 = 1.35 × 1.35", Mathf.Abs(s.hpMul - 1.35f * 1.35f) < 0.0001f, s.hpMul.ToString());

        string[] lines = BuffRuntime.EnemyBuffLines(EnemyKind.Bear);
        Check("熊 明细 2 行（只列叠过的）", lines.Length == 2, "n=" + lines.Length);
        Check("熊 第 1 行 = 生命 +82% ×2", lines.Length > 0 && lines[0] == L.T("生命 +{0}% ×{1}", 82, 2),
              lines.Length > 0 ? lines[0] : "(空)");
        Check("熊 第 2 行 = 速度 +18% ×1", lines.Length > 1 && lines[1] == L.T("速度 +{0}% ×{1}", 18, 1),
              lines.Length > 1 ? lines[1] : "(空)");

        Check("熊 一行摘要",
              BuffRuntime.EnemyBuffSummary(EnemyKind.Bear)
                  == L.T("生命 +{0}% ×{1}", 82, 2) + " · " + L.T("速度 +{0}% ×{1}", 18, 1),
              BuffRuntime.EnemyBuffSummary(EnemyKind.Bear));

        // 未被动过的敌人不能因为别人变强而跟着变
        Check("兔子 仍未被强化（隔离）",
              BuffRuntime.EnemyBuffSummary(EnemyKind.Bunny) == L.T("尚未被强化"),
              BuffRuntime.EnemyBuffSummary(EnemyKind.Bunny));

        // 染色：0 层 = 白；层数越多越红
        var t0 = BuffRuntime.EnemyTint(EnemyKind.Bunny);
        var t3 = BuffRuntime.EnemyTint(EnemyKind.Bear);
        Check("兔子（0 层）染色 = 白", Mathf.Abs(t0.r - 1f) < 0.001f && Mathf.Abs(t0.g - 1f) < 0.001f,
              t0.ToString());
        Check("熊（3 层）染色更红（g < 1）", t3.g < 0.99f && t3.r > 0.99f, t3.ToString());

        // 首击减伤是叠乘且封顶 0.95，文本要跟着走
        BuffRuntime.ApplyEnemy(EnemyKind.Elephant, EnemyBuffId.FirstHit, 60f);
        Check("大象 首击文案",
              BuffRuntime.EnemyBuffLines(EnemyKind.Elephant).Length == 1 &&
              BuffRuntime.EnemyBuffLines(EnemyKind.Elephant)[0] == L.T("首击减伤 {0}% ×{1}", 60, 1),
              BuffRuntime.EnemyBuffLines(EnemyKind.Elephant).Length > 0
                  ? BuffRuntime.EnemyBuffLines(EnemyKind.Elephant)[0] : "(空)");

        BuffRuntime.Reset();
        Check("重置后兔子仍为 0 层（不留脏数据）",
              BuffRuntime.Get(EnemyKind.Bear).buffLayers == 0,
              "layers=" + BuffRuntime.Get(EnemyKind.Bear).buffLayers);
    }

    static void StageData()
    {
        Debug.Log("[Test] ----- A 数据层 -----");

        WeaponDatabase db = Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
        if (db == null)
        {
            Fail("Resources.Load 取不到 WeaponDatabase");
            return;
        }
        db.Rebuild();

        Check("weapons = 35（5 基础 + 30 结果）", db.weapons.Count == 35, db.weapons.Count.ToString());
        Check("starterWeapons = 5", db.starterWeapons.Count == 5, db.starterWeapons.Count.ToString());
        Check("materials = 6", db.materials.Count == 6, db.materials.Count.ToString());
        Check("recipes = 30", db.recipes.Count == 30, db.recipes.Count.ToString());

        string[] starterIds = { "GL", "SR", "AR", "FT", "SG" };
        for (int i = 0; i < starterIds.Length && i < db.starterWeapons.Count; i++)
        {
            WeaponDefinition d = db.starterWeapons[i];
            Check("starter[" + i + "] = " + starterIds[i], d != null && d.id == starterIds[i], d == null ? "null" : d.id);
        }

        string[] matIds = { "BURN", "PIERCE", "BLAST", "FRAG", "FROST", "SIPHON" };
        for (int i = 0; i < matIds.Length && i < db.materials.Count; i++)
        {
            FusionMaterial m = db.materials[i];
            Check("materials[" + i + "] = " + matIds[i], m != null && m.id == matIds[i], m == null ? "null" : m.id);
        }

        // ---- 5 把基础枪的数值 ----
        object[,] bases =
        {
            { "GL", 2, 0f,   1f,    0.8f,  0, 3f,   10f },
            { "SR", 1, 10f,  1f,    0.4f,  0, 0f,   0f },
            { "AR", 0, 5f,   0.2f,  0.1f,  0, 0f,   0f },
            { "FT", 3, 1f,   0.05f, 0.05f, 0, 0f,   0f },
            { "SG", 1, 4f,   0.6f,  0.5f,  5, 0f,   0f },
        };
        for (int i = 0; i < bases.GetLength(0); i++)
        {
            string id = (string)bases[i, 0];
            WeaponDefinition d = db.Find(id);
            if (d == null) { Fail("找不到基础枪 " + id); continue; }
            bool ok = (int)d.fireMode == (int)bases[i, 1]
                      && Near(d.damage, (float)bases[i, 2])
                      && Near(d.fireInterval, (float)bases[i, 3])
                      && Near(d.ammoCost, (float)bases[i, 4])
                      && d.pierceLimit == (int)bases[i, 5]
                      && Near(d.explosionRadius, (float)bases[i, 6])
                      && Near(d.explosionDamage, (float)bases[i, 7]);
            Check("基础枪 " + id + " 数值", ok, Dump(d));
        }

        // ---- 抽样断言 30 个结果（覆盖 6 种材料）----
        CheckResult(db, "GL+BURN", 2, 3f, 10f, -1, 4f, false, false, 0f);     // 灼焰不碰爆炸，只加点燃
        CheckResult(db, "GL+BLAST", 2, 3f, 18f, -1, 0f, false, false, 0f);
        CheckResult(db, "SR+PIERCE", 1, 0f, 0f, 3, 0f, false, false, 0f);      // 穿甲 +3
        // 【P2-C5b】材料爆炸按「基础枪射速」缩放：射速越快，圆越小
        //   SG 1.67 发/秒 → x0.7746；FT 20 发/秒 → x0.35 下限；AR 5 发/秒 → x0.4472
        CheckResult(db, "SG+FRAG", 1, 2.32379f, 5.42218f, 5, 3f, false, false, 0f);  // 破片：击杀点爆炸 + 溅射点燃
        CheckResult(db, "AR+FROST", 0, 0f, 0f, -1, 0f, true, false, 0f);
        CheckResult(db, "AR+SIPHON", 0, 0f, 0f, -1, 0f, false, true, 0f);
        CheckResult(db, "AR+BLAST", 0, 1.11803f, 3.57771f, -1, 0f, false, false, 0f); // 连发步枪不该有 2.5 的圈
        CheckResult(db, "FT+BLAST", 3, 0.875f, 2.8f, -1, 0f, false, false, 0.5f);  // 喷火上的爆炸要节流

        // ---- 结构断言：每条配方都能正反查得到 ----
        int unresolved = 0;
        for (int i = 0; i < db.recipes.Count; i++)
        {
            FusionRecipe r = db.recipes[i];
            if (db.Find(r.resultId) == null) { Fail("配方结果不存在：" + r.resultId); continue; }
            if (db.Find(r.baseGunId) == null) { Fail("配方基础枪不存在：" + r.baseGunId); continue; }
            if (db.FindMaterial(r.materialId) == null) { Fail("配方材料不存在：" + r.materialId); continue; }
            WeaponDefinition back = db.ResolveFusion(r.baseGunId, r.materialId);
            if (back == null || back.id != r.resultId) unresolved++;
        }
        Check("30 条配方都能 ResolveFusion 回查", unresolved == 0, "失败 " + unresolved + " 条");

        // ---- 每把基础枪：6 个选项 / 6 种材料 ----
        for (int i = 0; i < starterIds.Length; i++)
        {
            var opts = db.OptionsFor(starterIds[i]);
            var mats = db.MaterialsFor(starterIds[i]);
            Check("OptionsFor(" + starterIds[i] + ") = 6", opts.Count == 6, opts.Count.ToString());
            Check("MaterialsFor(" + starterIds[i] + ") = 6", mats.Count == 6, mats.Count.ToString());
        }
    }

    /// <summary>resultId / 期望 fireMode / expR / expDmg / pierce / burnDps / frost / siphon / hitExplosionCooldown</summary>
    static void CheckResult(WeaponDatabase db, string id, int mode, float expR, float expDmg,
                            int pierce, float burn, bool frost, bool siphon, float cooldown)
    {
        WeaponDefinition d = db.Find(id);
        if (d == null) { Fail("找不到结果武器 " + id); return; }

        bool ok = (int)d.fireMode == mode
                  && Near(d.explosionRadius, expR)
                  && Near(d.explosionDamage, expDmg)
                  && (pierce < 0 || d.pierceLimit == pierce)
                  && Near(d.burnDps, burn)
                  && d.frostOnHit == frost
                  && (d.siphonHealth > 0) == siphon
                  && Near(d.hitExplosionCooldown, cooldown);
        Check(id, ok, Dump(d));
    }

    static string Dump(WeaponDefinition d)
    {
        return "mode=" + (int)d.fireMode + " dmg=" + d.damage + " itv=" + d.fireInterval +
               " ammo=" + d.ammoCost + " pierce=" + d.pierceLimit +
               " exp=" + d.explosionRadius + "/" + d.explosionDamage +
               " burn=" + d.burnDps + " frost=" + d.frostOnHit + " siphon=" + d.siphonHealth +
               " cool=" + d.hitExplosionCooldown;
    }

    static bool Near(float a, float b)
    {
        return Mathf.Abs(a - b) < 0.001f;
    }

    // ============================================================
    // B) UI 构建
    // ============================================================

    static void StageUi()
    {
        Debug.Log("[Test] ----- B UI 构建 -----");

        UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);

        var canvasGo = new GameObject("TestCanvas", typeof(Canvas));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

        var gmGo = new GameObject("TestGunManager");
        GunManager gm = gmGo.AddComponent<GunManager>();
        GunManager.instance = gm;

        var umGo = new GameObject("TestUpgradeManager");
        UpgradeManager um = umGo.AddComponent<UpgradeManager>();
        UpgradeManager.instance = um;

        var uiGo = new GameObject("TestGunSelectUI");
        GunSelectUI ui = uiGo.AddComponent<GunSelectUI>();

        try
        {
            ui.ShowFirst();
            int firstCards = CountCards(ui, "firstPanel", true);
            Debug.Log("[Test] 开局卡片数 = " + firstCards + "（期望 5）");
            Check("开局卡片 = 5", firstCards == 5, firstCards.ToString());
        }
        catch (System.Exception e)
        {
            Fail("ShowFirst 抛异常: " + e.GetType().Name + " " + e.Message);
        }

        GunManager gm2 = GunManager.instance;
        for (int i = 0; i < 5; i++)
        {
            um.selectedGun = i;
            string gid = gm2.StarterId(i);
            try
            {
                ClearChildren(ui, "fusionRow");
                ui.ShowFusion();
                int fusionCards = CountCards(ui, "fusionRow", false);
                var opts = gm2.Database.OptionsFor(gid);
                Debug.Log("[Test] 槽位 " + i + "（" + gid + "）合成卡片数 = " + fusionCards + "（期望 " + opts.Count + "）");
                Check("槽位 " + i + " 合成卡片 = " + opts.Count, fusionCards == opts.Count, fusionCards.ToString());
            }
            catch (System.Exception e)
            {
                Fail("槽位 " + i + " ShowFusion 抛异常: " + e.GetType().Name + " " + e.Message);
            }
        }

        Time.timeScale = 1f;
    }

    // ============================================================
    // C) 合成落地
    // ============================================================

    static void StageSelect()
    {
        Debug.Log("[Test] ----- C 合成落地（逐条 SecondSelect）-----");

        UpgradeManager um = UpgradeManager.instance;
        GunManager gm = GunManager.instance;
        if (um == null || gm == null)
        {
            Fail("缺少 UpgradeManager / GunManager 单例");
            return;
        }

        int bad = 0;
        for (int i = 0; i < gm.Database.recipes.Count; i++)
        {
            FusionRecipe r = gm.Database.recipes[i];
            MaterialWallet.mat = 100m;
            decimal before = MaterialWallet.mat;
            um.SecondSelect(r.resultId);
            decimal spent = before - MaterialWallet.mat;

            WeaponRuntime wr = gm.currentWeapon as WeaponRuntime;
            string got = (wr != null && wr.def != null) ? wr.def.id : "null";
            if (got != r.resultId || spent != 35m)
            {
                bad++;
                Fail("SecondSelect(" + r.resultId + ") → 装备=" + got + " 扣料=" + spent);
            }
        }
        Check("30 条融合都能合成（装备正确 + 扣料 = EconomyTuning.FusionCost）", bad == 0, "失败 " + bad + " 条");

        MaterialWallet.mat = 25m;
    }

    // ============================================================

    static int CountCards(GunSelectUI ui, string fieldName, bool skipLabels)
    {
        Transform t = GetTransformField(ui, fieldName);
        if (t == null)
            return -100;
        if (!skipLabels)
            return t.childCount;

        int n = 0;
        for (int i = 0; i < t.childCount; i++)
        {
            string nm = t.GetChild(i).name;
            if (nm == "Title" || nm == "Hint")
                continue;
            n++;
        }
        return n;
    }

    static void ClearChildren(GunSelectUI ui, string fieldName)
    {
        Transform t = GetTransformField(ui, fieldName);
        if (t == null)
            return;
        for (int i = t.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(t.GetChild(i).gameObject);
    }

    static Transform GetTransformField(GunSelectUI ui, string fieldName)
    {
        FieldInfo f = typeof(GunSelectUI).GetField(fieldName, BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null)
            return null;
        object v = f.GetValue(ui);
        Transform t = v as Transform;
        if (t != null)
            return t;
        GameObject go = v as GameObject;
        return go != null ? go.transform : null;
    }

    static void Check(string name, bool ok, string detail)
    {
        if (ok)
        {
            passed++;
            Debug.Log("[Test] OK   " + name);
        }
        else
        {
            failed++;
            Debug.LogError("[Test] FAIL " + name + "   实得: " + detail);
        }
    }

    static void Fail(string msg)
    {
        failed++;
        Debug.LogError("[Test] FAIL " + msg);
    }
}
