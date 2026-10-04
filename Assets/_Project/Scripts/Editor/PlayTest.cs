using System.Reflection;
using UnityEngine;
using UnityEditor;

/// <summary>
/// 【自测】无头 Play 集成测试：进 Play 模式后程序化驱动
///   开局选枪 → 查合成选项 → 开合成面板 → 装备全部融合结果 → 结算。
/// 只看数据与调用链是否通，不做像素判断。
/// 跑法：Unity -batchmode -executeMethod PlayTest.Run
/// </summary>
public static class PlayTest
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";

    static double deadline;
    static double nextAt;
    static int step;

    public static void Run()
    {
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
            ScenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);

        deadline = EditorApplication.timeSinceStartup + 75.0;
        nextAt = 0.0;
        step = 0;

        Debug.Log("[Play] 进入 Play 模式…");
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Fail(string msg)
    {
        Debug.LogError("[Play] FAIL: " + msg);
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup > deadline)
        {
            Debug.Log("[Play] !! 超时，主动退出");
            EditorApplication.Exit(2);
            return;
        }

        if (!EditorApplication.isPlaying)
            return;

        double now = EditorApplication.timeSinceStartup;
        if (now < nextAt)
            return;
        nextAt = now + 0.6;

        switch (step)
        {
            case 0: Stage_Report("① 启动 0.6s 后"); break;
            case 1: Stage_ChooseGuns(); break;
            case 2: Stage_FusionPanel(); break;
            case 3: Stage_EquipAll(); break;
            case 4: Stage_SecondSelect(); break;
            case 5:
                Debug.Log("[Play] ===== 自测结束 =====");
                EditorApplication.Exit(0);
                break;
        }
        step++;
    }

    // ------------------------------------------------------------

    static void Stage_Report(string tag)
    {
        Debug.Log("[Play] ----- " + tag + " -----");
        Debug.Log("[Play] timeScale=" + Time.timeScale +
                  "  GunSelectUI.IsShowing=" + GunSelectUI.IsShowing +
                  "  CoverUI.isOpen=" + CoverUI.isOpen +
                  "  CoverUI.IsShowing=" + CoverUI.IsShowing);
        Debug.Log("[Play] MaterialWallet.mat=" + MaterialWallet.mat);
    }

    static void Stage_ChooseGuns()
    {
        Debug.Log("[Play] ----- ② 开局四选一 -----");
        UpgradeManager um = Object.FindObjectOfType<UpgradeManager>();
        GunManager gm = GunManager.instance;

        if (um == null) { Fail("场景里没有 UpgradeManager"); return; }
        if (gm == null) { Fail("GunManager.instance 为 null"); return; }

        for (int i = 0; i < 4; i++)
        {
            um.ChooseGun(i);
            string cur = um.CurrentGunId;
            WeaponRuntime wr = gm.currentWeapon as WeaponRuntime;
            string equipped = (wr != null && wr.def != null) ? wr.def.id : "**未装备**";

            int optCount = -1;
            string optIds = "";
            if (gm.Database != null)
            {
                var opts = gm.Database.OptionsFor(cur);
                optCount = opts.Count;
                for (int j = 0; j < opts.Count; j++)
                    optIds += (opts[j] != null ? opts[j].id : "null") + " ";
            }

            Debug.Log("[Play] ChooseGun(" + i + ") → CurrentGunId=" + cur +
                      "  实际装备=" + equipped +
                      "  可合成(" + optCount + ")=" + optIds);

            if (cur == null) Fail("CurrentGunId 为 null（槽位 " + i + "）");
            if (equipped != cur) Fail("装备的 id(" + equipped + ") 与 CurrentGunId(" + cur + ") 不一致");
            if (optCount != 3) Fail("槽位 " + i + " 可合成数应为 3，实为 " + optCount);
        }

        Debug.Log("[Play] timeScale=" + Time.timeScale + "（选枪后应为 1）");
        if (Time.timeScale <= 0f) Fail("选枪后 timeScale 仍为 0 → 会卡死");
    }

    static void Stage_FusionPanel()
    {
        Debug.Log("[Play] ----- ③ 打开合成面板 -----");
        UpgradeManager um = Object.FindObjectOfType<UpgradeManager>();
        if (um == null) { Fail("没有 UpgradeManager"); return; }

        MaterialWallet.mat = 100m;
        um.ChooseGun(2);                 // 突击步枪
        um.OpenFusion();

        GunSelectUI ui = Object.FindObjectOfType<GunSelectUI>();
        int cards = CountFusionCards(ui);
        Debug.Log("[Play] 合成面板 IsShowing=" + GunSelectUI.IsShowing + "  卡片数=" + cards +
                  "  timeScale=" + Time.timeScale);

        if (!GunSelectUI.IsShowing) Fail("合成面板没打开");
        if (cards != 3) Fail("合成卡片应为 3，实为 " + cards);
    }

    static void Stage_EquipAll()
    {
        Debug.Log("[Play] ----- ④ 逐条装备全部 6 条融合 -----");
        GunManager gm = GunManager.instance;
        if (gm == null) { Fail("GunManager.instance 为 null"); return; }

        string[] ids = { "SR+GL", "AR+SR", "AR+GL", "AR+FT", "SR+FT", "GL+FT" };
        for (int i = 0; i < ids.Length; i++)
        {
            gm.EquipId(ids[i]);
            WeaponRuntime wr = gm.currentWeapon as WeaponRuntime;
            string got = (wr != null && wr.def != null) ? wr.def.id : "**未装备**";
            bool ok = got == ids[i];
            string detail = wr != null && wr.def != null
                ? ("mode=" + wr.def.fireMode + " 伤害=" + wr.def.damage + " 间隔=" + wr.def.fireInterval + " 耗材=" + wr.def.ammoCost)
                : "";
            Debug.Log("[Play] EquipId(" + ids[i] + ") → " + got + "  " + (ok ? "OK" : "**不一致**") + "  " + detail);
            if (!ok) Fail("装备 " + ids[i] + " 得到 " + got);
        }

        Debug.Log("[Play] ----- ④b 旧代号翻译 -----");
        string[,] legacy = { { "LS", "SR+GL" }, { "LA", "AR+GL" }, { "AS", "AR+SR" },
                             { "AF", "AR+FT" }, { "SF", "SR+FT" }, { "LF", "GL+FT" } };
        for (int i = 0; i < legacy.GetLength(0); i++)
        {
            gm.EquipId(legacy[i, 0]);
            WeaponRuntime wr = gm.currentWeapon as WeaponRuntime;
            string got = (wr != null && wr.def != null) ? wr.def.id : "**未装备**";
            bool ok = got == legacy[i, 1];
            Debug.Log("[Play] EquipId(旧代号 " + legacy[i, 0] + ") → " + got + "  " + (ok ? "OK" : "**不一致**"));
            if (!ok) Fail("旧代号 " + legacy[i, 0] + " 应译成 " + legacy[i, 1] + "，实得 " + got);
        }
    }

    static void Stage_SecondSelect()
    {
        Debug.Log("[Play] ----- ⑤ 走一次完整合成（SecondSelect：扣料 + 装备）-----");
        UpgradeManager um = Object.FindObjectOfType<UpgradeManager>();
        GunManager gm = GunManager.instance;
        if (um == null || gm == null) { Fail("缺少 UpgradeManager / GunManager"); return; }

        um.ChooseGun(1);                  // 狙击枪
        MaterialWallet.mat = 100m;
        decimal before = MaterialWallet.mat;

        um.SecondSelect("SR+FT");         // 应扣 fusionCost(35) 并装备

        WeaponRuntime wr = gm.currentWeapon as WeaponRuntime;
        string got = (wr != null && wr.def != null) ? wr.def.id : "**未装备**";
        decimal spent = before - MaterialWallet.mat;
        Debug.Log("[Play] SecondSelect(SR+FT) → 装备=" + got +
                  "  扣料=" + spent + "（期望 35）  timeScale=" + Time.timeScale);

        if (got != "SR+FT") Fail("合成后没装备上 SR+FT");
        if (spent != 35m) Fail("扣料应为 35，实为 " + spent);
        if (Time.timeScale <= 0f) Fail("合成后 timeScale 仍为 0 → 会卡死");
    }

    // ------------------------------------------------------------

    static int CountFusionCards(GunSelectUI ui)
    {
        if (ui == null)
            return -1;
        FieldInfo f = typeof(GunSelectUI).GetField("fusionRow", BindingFlags.NonPublic | BindingFlags.Instance);
        if (f == null)
            return -2;
        Transform row = f.GetValue(ui) as Transform;
        return row != null ? row.childCount : -3;
    }
}
