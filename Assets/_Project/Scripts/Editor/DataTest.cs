using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;

/// <summary>
/// 【自测】编辑模式集成测试（不依赖 Play 模式 —— batchmode 下 EnterPlaymode() 会挂）。
///   A) 数据层：10 把枪 / 4 初始枪 / 6 条配方的字段与映射逐项断言
///   B) UI 构建：临时造 Canvas + GunManager + UpgradeManager + GunSelectUI，
///      真的跑一遍 Build() / RebuildFusion()，数卡片数量
/// 跑法：Unity -batchmode -executeMethod DataTest.Run
/// </summary>
public static class DataTest
{
    static int passed;
    static int failed;

    [MenuItem("Tools/GUNBOND/自测（数据层 + UI 构建）", false, 201)]
    public static void Run()
    {
        passed = 0;
        failed = 0;

        StageData();
        StageUi();
        StageSelect();

        Debug.Log("[Test] ===== 通过 " + passed + " · 失败 " + failed + " =====");
        EditorApplication.Exit(failed == 0 ? 0 : 1);
    }

    // ============================================================
    // A) 数据层
    // ============================================================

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

        Check("weapons 数量 = 15", db.weapons.Count == 15, db.weapons.Count.ToString());
        Check("starterWeapons 数量 = 5", db.starterWeapons.Count == 5, db.starterWeapons.Count.ToString());
        Check("recipes 数量 = 10", db.recipes.Count == 10, db.recipes.Count.ToString());

        // 初始枪顺序
        string[] starterIds = { "GL", "SR", "AR", "FT", "SG" };
        for (int i = 0; i < starterIds.Length && i < db.starterWeapons.Count; i++)
        {
            WeaponDefinition d = db.starterWeapons[i];
            Check("starter[" + i + "] = " + starterIds[i],
                  d != null && d.id == starterIds[i],
                  d == null ? "null" : d.id);
        }

        // 每把枪的期望数值： mode / damage / interval / ammo / mergeWindow
        object[,] expect =
        {
            { "GL",    2, 0f,   1f,    0.8f,  0f },
            { "SR",    1, 10f,  1f,    0.4f,  0f },
            { "AR",    0, 5f,   0.2f,  0.1f,  0f },
            { "FT",    3, 1f,   0.05f, 0.05f, 0.4f },
            { "SR+GL", 2, 15f,  2f,    1.2f,  0f },
            { "AR+SR", 1, 15f,  0.8f,  0.3f,  0f },
            { "AR+GL", 2, 0f,   0.5f,  0.6f,  0f },
            { "AR+FT", 0, 7f,   0.2f,  0.2f,  0f },
            { "SR+FT", 1, 12f,  0.25f, 0.8f,  0f },
            { "GL+FT", 3, 2.5f, 0.1f,  0.15f, 0.4f },
            { "SG",    1, 4f,   0.6f,  0.5f,  0f },
            { "AR+SG", 1, 3f,   0.3f,  0.4f,  0f },
            { "FT+SG", 1, 3f,   0.5f,  0.4f,  0f },
            { "GL+SG", 2, 3f,   0.8f,  0.7f,  0f },
            { "SG+SR", 1, 6f,   1.2f,  0.9f,  0f },
        };

        for (int i = 0; i < expect.GetLength(0); i++)
        {
            string id = (string)expect[i, 0];
            WeaponDefinition d = db.Find(id);
            if (d == null)
            {
                Fail("找不到武器 " + id);
                continue;
            }
            int mode = (int)expect[i, 1];
            float dmg = (float)expect[i, 2];
            float interval = (float)expect[i, 3];
            float ammo = (float)expect[i, 4];
            float merge = (float)expect[i, 5];

            string got = "mode=" + (int)d.fireMode + " dmg=" + d.damage + " itv=" + d.fireInterval +
                         " ammo=" + d.ammoCost + " merge=" + d.damageMergeWindow;
            bool ok = (int)d.fireMode == mode
                      && Mathf.Abs(d.damage - dmg) < 0.001f
                      && Mathf.Abs(d.fireInterval - interval) < 0.001f
                      && Mathf.Abs(d.ammoCost - ammo) < 0.001f
                      && Mathf.Abs(d.damageMergeWindow - merge) < 0.001f;
            Check(id + " 数值", ok, got);
        }

        // 每条配方：成分与结果都要存在
        for (int i = 0; i < db.recipes.Count; i++)
        {
            FusionRecipe r = db.recipes[i];
            Check("配方[" + i + "] " + r.ingredientA + "+" + r.ingredientB + "→" + r.resultId,
                  db.Find(r.ingredientA) != null && db.Find(r.ingredientB) != null && db.Find(r.resultId) != null,
                  "");
        }

        // 每个基础枪的合成选项（集合，顺序另报）
        string[,] want =
        {
            { "GL", "AR+GL|GL+FT|GL+SG|SR+GL" },
            { "SR", "AR+SR|SG+SR|SR+FT|SR+GL" },
            { "AR", "AR+FT|AR+GL|AR+SG|AR+SR" },
            { "FT", "AR+FT|FT+SG|GL+FT|SR+FT" },
            { "SG", "AR+SG|FT+SG|GL+SG|SG+SR" },
        };
        for (int i = 0; i < want.GetLength(0); i++)
        {
            string baseId = want[i, 0];
            var opts = db.OptionsFor(baseId);
            StringBuilder sb = new StringBuilder();
            for (int j = 0; j < opts.Count; j++)
            {
                if (j > 0) sb.Append("|");
                sb.Append(opts[j] != null ? opts[j].id : "null");
            }
            string[] gotArr = sb.ToString().Split('|');
            System.Array.Sort(gotArr);
            string[] wantArr = want[i, 1].Split('|');
            System.Array.Sort(wantArr);
            Check("OptionsFor(" + baseId + ") 集合 = " + want[i, 1],
                  string.Join("|", gotArr) == string.Join("|", wantArr),
                  "实得顺序: " + sb.ToString());
        }

        // ResolveFusion 顺序无关
        Check("ResolveFusion(SR,GL) = SR+GL", IdOf(db.ResolveFusion("SR", "GL")) == "SR+GL", IdOf(db.ResolveFusion("SR", "GL")));
        Check("ResolveFusion(GL,SR) = SR+GL（反序）", IdOf(db.ResolveFusion("GL", "SR")) == "SR+GL", IdOf(db.ResolveFusion("GL", "SR")));
        Check("ResolveFusion(SR,AR) = AR+SR", IdOf(db.ResolveFusion("SR", "AR")) == "AR+SR", IdOf(db.ResolveFusion("SR", "AR")));
        Check("ResolveFusion(GL,AR) = AR+GL", IdOf(db.ResolveFusion("GL", "AR")) == "AR+GL", IdOf(db.ResolveFusion("GL", "AR")));

        // 旧代号翻译（UI 仍可能传旧代号）
        string[,] legacy = { { "LS", "SR+GL" }, { "SL", "SR+GL" }, { "LA", "AR+GL" }, { "AL", "AR+GL" },
                             { "AS", "AR+SR" }, { "SA", "AR+SR" }, { "AF", "AR+FT" }, { "FA", "AR+FT" },
                             { "SF", "SR+FT" }, { "FS", "SR+FT" }, { "LF", "GL+FT" }, { "FL", "GL+FT" } };
        for (int i = 0; i < legacy.GetLength(0); i++)
        {
            string got = GunManager.TranslateLegacy(legacy[i, 0]);
            Check("TranslateLegacy(" + legacy[i, 0] + ") = " + legacy[i, 1], got == legacy[i, 1], got);
        }
    }

    static string IdOf(WeaponDefinition d)
    {
        return d == null ? "null" : d.id;
    }

    // ============================================================
    // B) UI 构建（编辑模式）
    // ============================================================

    static void StageUi()
    {
        Debug.Log("[Test] ----- B UI 构建 -----");

        // 干净的空场景，避免和已有 Canvas 互相干扰
        Scene scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
            UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,
            UnityEditor.SceneManagement.NewSceneMode.Single);

        var canvasGo = new GameObject("TestCanvas", typeof(Canvas));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

        // 编辑模式下 AddComponent 不会跑 Awake → 手动把单例填上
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
            Debug.Log("[Test] 开局卡片数 = " + firstCards + "（期望 5；面板另有 Title/Hint 两个子物体不算）");
            Check("开局卡片 = 5", firstCards == 5, firstCards.ToString());
        }
        catch (System.Exception e)
        {
            Fail("ShowFirst 抛异常: " + e.GetType().Name + " " + e.Message);
        }

        // 逐把基础枪打开合成面板，数卡片
        for (int i = 0; i < 5; i++)
        {
            um.selectedGun = i;
            try
            {
                // 编辑模式没有帧循环，Destroy() 不会生效 → 手动清一次，
                // 模拟 Play 模式下「旧卡在本帧末被销毁」后的状态。
                ClearChildren(ui, "fusionRow");
                ui.ShowFusion();
                int fusionCards = CountCards(ui, "fusionRow", false);
                Debug.Log("[Test] 槽位 " + i + "（" + um.CurrentGunId + "）合成卡片数 = " + fusionCards + "（期望 4）");
                Check("槽位 " + i + " 合成卡片 = 4", fusionCards == 4, fusionCards.ToString());
            }
            catch (System.Exception e)
            {
                Fail("槽位 " + i + " ShowFusion 抛异常: " + e.GetType().Name + " " + e.Message);
            }
        }

        Time.timeScale = 1f;   // ShowFirst/ShowFusion 会把它设成 0，编辑模式里恢复
    }

    static void StageSelect()
    {
        Debug.Log("[Test] ----- C 合成落地（SecondSelect）-----");

        UpgradeManager um = UpgradeManager.instance;
        GunManager gm = GunManager.instance;
        if (um == null || gm == null)
        {
            Fail("缺少 UpgradeManager / GunManager 单例");
            return;
        }

        string[] ids = { "SR+GL", "AR+SR", "AR+GL", "AR+FT", "SR+FT", "GL+FT",
                         "AR+SG", "FT+SG", "GL+SG", "SG+SR" };
        for (int i = 0; i < ids.Length; i++)
        {
            MaterialWallet.mat = 100m;
            decimal before = MaterialWallet.mat;
            um.SecondSelect(ids[i]);
            decimal spent = before - MaterialWallet.mat;

            WeaponRuntime wr = gm.currentWeapon as WeaponRuntime;
            string got = (wr != null && wr.def != null) ? wr.def.id : "null";

            Check("SecondSelect(" + ids[i] + ") 装备", got == ids[i], got);
            Check("SecondSelect(" + ids[i] + ") 扣料 35", spent == 35m, spent.ToString());
        }

        MaterialWallet.mat = 25m;
    }

    static int CountCards(GunSelectUI ui, string fieldName, bool skipLabels)
    {
        Transform t = GetTransformField(ui, fieldName);
        if (t == null)
            return -100;
        if (!skipLabels)
            return t.childCount;

        // firstPanel 上有 Title / Hint 两个标签，只数真正的卡片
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

    // ============================================================

    static void Check(string name, bool ok, string detail)
    {
        if (ok)
        {
            passed++;
            Debug.Log("[Test] OK   " + name + (string.IsNullOrEmpty(detail) ? "" : "   (" + detail + ")"));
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
