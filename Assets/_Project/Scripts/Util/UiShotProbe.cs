// 【v0.2fm · 取证】GB_UISHOT=1：一个进程里把 9 个面板依次摆到屏幕上截图。
//   目的：鼎文不想自己开游戏一处处找问题 —— 我出图，他看图说话。
//   出图目录：<exe 同级>/uishop/*.png，然后 Quit。
//   只在 GB_UISHOT=1 时挂载，正常游戏零影响。
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public class UiShotProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_UISHOT") != "1") return;
        var go = new GameObject("UiShotProbe");
        DontDestroyOnLoad(go);
        go.AddComponent<UiShotProbe>();
    }

    static void L(string s) { Debug.Log("[UISHOT] " + s); }

    static string Dir
    {
        get
        {
            string d = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "uishop");
            if (!Directory.Exists(d)) Directory.CreateDirectory(d);
            return d;
        }
    }

    IEnumerator Start()
    {
        PadHintBar.ForceShow = true;     // 让底部提示带一定可见（正常游戏要手柄输入才淡入）
        // 【S3·N2】探针全程无敌：整条序列要跑 3~4 分钟，玩家站着不动会被打死 →
        //   死亡→结算→回封面，最后那张 `10_combat` 拍到的就是封面（日志「战斗页敌人数=0」）。
        //   只影响探针，`DebugPanel.GodMode` 本来就是 F3 调试开关。
        try { DebugPanel.GodMode = true; } catch { }
        yield return new WaitForSecondsRealtime(2.0f);

        // 【S3·B06】GB_FUSESFX=1：把 30 条融合配方的「成功音选择」逐条打日志后退出（不拍照）
        if (System.Environment.GetEnvironmentVariable("GB_FUSESFX") == "1")
        {
            var dbf = Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
            if (dbf == null) Debug.Log("[FUSE-SFX] 数据库没加载");
            else
            {
                for (int i = 0; i < dbf.recipes.Count; i++)
                {
                    string rid = dbf.recipes[i].resultId;
                    Debug.Log("[FUSE-SFX] " + rid + " -> " + UpgradeManager.FusionSfxOf(rid));
                }
                Debug.Log("[FUSE-SFX] 共 " + dbf.recipes.Count + " 条");
            }
            Application.Quit();
            yield break;
        }

        // 【S3·语言 A】GB_COVERONLY=1：只拍封面，配 GB_COVERONLY_SWAP=1 再切一次语言拍第二张
        if (System.Environment.GetEnvironmentVariable("GB_COVERONLY") == "1")
        {
            CoverUI.EnsureExists();
            yield return Wait(1.2f);
            yield return Shot("01_cover");
            if (System.Environment.GetEnvironmentVariable("GB_COVERONLY_SWAP") == "1"
                && CoverUI.instance != null)
            {
                CoverUI.instance.DebugToggleLanguage();   // 走芯片同一条路径
                yield return Wait(0.8f);
                yield return Shot("01b_cover_swapped");
            }
            L("cover lang=" + global::L.Current + " 缺译=" + global::L.MissingCount + " 英文表=" + global::L.TableCount);
            Application.Quit();
            yield break;
        }

        // 【P4-13】GB_TUTONLY=1：只拍操作说明页（6 版式快速出图，不用跑完整序列）
        if (System.Environment.GetEnvironmentVariable("GB_TUTONLY") == "1")
        {
            CoverUI.EnsureExists();
            if (CoverUI.instance != null) CoverUI.instance.EnterTutorial();
            yield return Wait(1.0f);
            yield return Shot("02_tutorial");
            Application.Quit();
            yield break;
        }
        // 【S2-a · 2026-11-25】GB_PAUSEONLY=1：只拍暂停面板（验语言开关布局与切换）
        //   配 GB_LANG=en 拍英文；再配 GB_PAUSEONLY_SWAP=1 切一次语言拍第二张（验即时重刷）
        if (System.Environment.GetEnvironmentVariable("GB_PAUSEONLY") == "1")
        {
            var covP = Object.FindObjectOfType<CoverUI>(true);
            if (covP != null) covP.StartGameSkipTutorial();
            yield return Wait(1.0f);
            var selP = Object.FindObjectOfType<GunSelectUI>(true);
            if (selP != null) selP.Hide();
            if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);
            yield return Wait(1.2f);

            PauseMenu.EnsureExists();
            yield return null;
            if (PauseMenu.instance != null) PauseMenu.instance.Pause();
            yield return Wait(0.8f);
            yield return Shot("08_pause");

            if (System.Environment.GetEnvironmentVariable("GB_PAUSEONLY_SWAP") == "1" && PauseMenu.instance != null)
            {
                PauseMenu.instance.DebugToggleLanguage();
                yield return Wait(0.6f);
                yield return Shot("08b_pause_swapped");
            }

            L("lang=" + global::L.Current + " 缺译=" + global::L.MissingCount + " 英文表=" + global::L.TableCount);
            Application.Quit();
            yield break;
        }

        // 【S3·#2 · 2026-11-27】GB_STARTJITTER=1：量「点开始」那一瞬间的相机抖动。
        //   做法：像正常开局一样 Hide 选枪面板 → ChooseGun，然后连续 180 帧记录
        //   dt 与相机位移；只打「dt > 1/50」或「相机一帧位移 > 0.05m」的帧。
        if (System.Environment.GetEnvironmentVariable("GB_STARTJITTER") == "1")
        {
            var covJ = Object.FindObjectOfType<CoverUI>(true);
            if (covJ != null) covJ.StartGameSkipTutorial();
            yield return Wait(0.8f);
            var gsJ = Object.FindObjectOfType<GunSelectUI>(true);
            if (gsJ != null) gsJ.Hide();
            if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);

            var cam = Camera.main;
            Vector3 prevCam = cam != null ? cam.transform.position : Vector3.zero;
            float prevT = Time.realtimeSinceStartup;
            float maxDt = 0f, maxMove = 0f;
            int bigFrames = 0, moveFrames = 0;
            for (int f = 0; f < 180; f++)
            {
                yield return null;
                float now = Time.realtimeSinceStartup;
                float dt = now - prevT;
                prevT = now;
                Vector3 cp = cam != null ? cam.transform.position : Vector3.zero;
                float mv = Vector3.Distance(cp, prevCam);
                prevCam = cp;
                if (dt > maxDt) maxDt = dt;
                if (mv > maxMove) maxMove = mv;
                if (dt > 0.02f) { bigFrames++; if (bigFrames <= 12) L("jitter frame=" + f + " dt=" + dt.ToString("F3") + "s 相机移=" + mv.ToString("F3") + "m"); }
                if (mv > 0.05f) moveFrames++;
            }
            L("jitter 汇总：180 帧 · maxDt=" + maxDt.ToString("F3") + "s · dt>20ms " + bigFrames
              + " 帧 · 相机单帧位移>5cm " + moveFrames + " 帧 · 最大单帧位移=" + maxMove.ToString("F3") + "m");
            Application.Quit();
            yield break;
        }

        // 【M12 · 2026-11-27】GB_RESULTTEST=1：用假数据摆一次结算屏，验「成就三行 + 累计」排版与英文
        if (System.Environment.GetEnvironmentVariable("GB_RESULTTEST") == "1")
        {
            var st = new ResultScreenUI.RunStats();
            st.win = true;
            st.subtitle = global::L.T("全部波次清除");
            st.kills = 128;
            st.seconds = 512.4f;
            st.upgrades = 6;
            st.newFusions = 2;
            st.fusionsThisRun = 3;
            st.codexFound = 18;
            st.codexTotal = 30;
            st.peakMaterial = 238;
            st.echo = 120;
            st.tier = 1;
            st.achNew = new int[] { 0, 11, 13 };
            st.achTotal = 7;
            ResultScreenUI.EnsureExists();
            yield return Wait(0.9f);
            if (ResultScreenUI.instance != null) ResultScreenUI.instance.Show(st);
            yield return Wait(0.7f);
            yield return Shot("15_result_ach");
            Application.Quit();
            yield break;
        }

        // 【S3·B03e · 2026-11-26】GB_ARENAPROBE=1：量四周墙的实际内面（只打日志）。
        //   第一版用 y=1.2 的射线被桌子挡住了（table_long@29.4 / table_medium@17.0），
        //   改成多条高度 + 直接枚举 Boundary* 碰撞体。
        if (System.Environment.GetEnvironmentVariable("GB_ARENAPROBE") == "1")
        {
            var cols = Object.FindObjectsOfType<Collider>(true);
            int nB = 0;
            for (int i = 0; i < cols.Length; i++)
            {
                var c = cols[i];
                if (c == null) continue;
                string nm = c.gameObject.name;
                if (nm.ToLowerInvariant().IndexOf("boundary") < 0 && nm.ToLowerInvariant().IndexOf("wall") < 0) continue;
                nB++;
                Bounds b = c.bounds;
                L("arena col " + nm + " | x " + b.min.x.ToString("F2") + " .. " + b.max.x.ToString("F2")
                  + " | z " + b.min.z.ToString("F2") + " .. " + b.max.z.ToString("F2")
                  + " | y " + b.min.y.ToString("F2") + " .. " + b.max.y.ToString("F2"));
            }
            L("arena Boundary 碰撞体 " + nB + " 个");

            string[] dirs = { "+x", "-x", "+z", "-z" };
            Vector3[] vs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            float[] hts = { 2.5f, 5f, 9f };
            for (int h = 0; h < hts.Length; h++)
            {
                for (int d = 0; d < 4; d++)
                {
                    RaycastHit hh;
                    if (Physics.Raycast(new Vector3(0f, hts[h], 0f), vs[d], out hh, 90f, ~0, QueryTriggerInteraction.Ignore))
                        L("arena ray y=" + hts[h] + " " + dirs[d] + " 命中 " + hh.collider.name + " @" + hh.distance.ToString("F2") + "m");
                    else
                        L("arena ray y=" + hts[h] + " " + dirs[d] + " 未命中");
                }
            }
            Application.Quit();
            yield break;
        }

        // 【S3·B03d · 2026-11-26】GB_WALLTEST=1：把玩家钉在东墙边，边跑边报「怪到底在哪 / 目标点在哪」。
        //   上一版探针只报结束汇总，结果怪还在路上就把 0 当成"通过了"，白跑一轮。
        if (System.Environment.GetEnvironmentVariable("GB_WALLTEST") == "1")
        {
            var covW = Object.FindObjectOfType<CoverUI>(true);
            if (covW != null) covW.StartGameSkipTutorial();
            yield return Wait(1.0f);
            var gsW = Object.FindObjectOfType<GunSelectUI>(true);
            if (gsW != null) gsW.Hide();
            if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);
            yield return Wait(1.5f);

            // 【S3·B03d】选枪后可能又一次 Acquire("gunselect")（合成面板自动弹），
            //   探针上一轮就是这样被冻了 62s、敌人在原地不动、所有指标全 0（假通过）。
            foreach (var g in Object.FindObjectsOfType<GunSelectUI>(true)) if (g != null) g.Hide();
            yield return Wait(0.4f);
            if (Time.timeScale <= 0.01f)
            {
                L("walltest 时间被冻结 → 强制恢复");
                PauseHub.ForceResume("探针·walltest");
                yield return Wait(0.4f);
            }
            L("walltest timeScale=" + Time.timeScale.ToString("F2") + " · 暂停持有者=" + ("Count=" + PauseHub.Count + " paused=" + PauseHub.IsPaused));

            var plW = GameObject.FindGameObjectWithTag("Player");
            L("walltest player=" + (plW != null));
            float durW = 90f;
            string durEnv = System.Environment.GetEnvironmentVariable("GB_WALLTEST_DUR");
            if (!string.IsNullOrEmpty(durEnv)) float.TryParse(durEnv, out durW);

            float tw0 = Time.unscaledTime;
            float nextLog = 0f;
            int peakW = 0;
            float maxAbs = 0f;
            while (Time.unscaledTime - tw0 < durW)
            {
                if (plW != null)
                    plW.transform.position = new Vector3(38.5f, plW.transform.position.y, 0f);

                if (Time.unscaledTime - tw0 >= nextLog)
                {
                    nextLog += 10f;
                    var allN = EnemyHealth.All;
                    int n = allN != null ? allN.Count : 0;
                    if (n > peakW) peakW = n;
                    float near = 999f; int nearIdx = -1;
                    for (int i = 0; i < n; i++)
                    {
                        if (allN[i] == null) continue;
                        Vector3 q = allN[i].transform.position;
                        float a = Mathf.Max(Mathf.Abs(q.x), Mathf.Abs(q.z));
                        if (a > maxAbs) maxAbs = a;
                        if (plW != null)
                        {
                            float d = Vector3.Distance(q, plW.transform.position);
                            if (d < near) { near = d; nearIdx = i; }
                        }
                    }
                    string extra = "";
                    if (nearIdx >= 0 && allN[nearIdx] != null)
                    {
                        var navN = allN[nearIdx].GetComponent<UnityEngine.AI.NavMeshAgent>();
                        Vector3 q = allN[nearIdx].transform.position;
                        extra = " 最近怪=" + allN[nearIdx].gameObject.name.Replace("(Clone)", "")
                              + " pos(" + q.x.ToString("F1") + "," + q.z.ToString("F1") + ")"
                              + " dest=" + (navN != null ? "(" + navN.destination.x.ToString("F1") + "," + navN.destination.z.ToString("F1") + ")" : "-")
                              + " rem=" + (navN != null ? navN.remainingDistance.ToString("F1") : "-")
                              + " hasPath=" + (navN != null && navN.hasPath);
                    }
                    L("walltest t=" + (Time.unscaledTime - tw0).ToString("F0") + "s 敌=" + n
                      + " 最近=" + (near > 900f ? "无" : near.ToString("F1") + "m")
                      + " 越界累计=" + EnemyMovement.ClampCount + extra
                      + " 玩家(" + (plW != null ? plW.transform.position.x.ToString("F1") : "?") + ")");
                }
                yield return null;
            }
            L("walltest 结束 · 存活峰值=" + peakW + " · 敌人最远坐标=" + maxAbs.ToString("F2")
              + " · 越界累计=" + EnemyMovement.ClampCount);
            yield return Shot("14_walltest");
            Application.Quit();
            yield break;
        }

        // 【P4-13 · B4】GB_CODEXONLY=1：只拍图鉴 tab0（融合页第一页）
        if (System.Environment.GetEnvironmentVariable("GB_CODEXONLY") == "1")
        {
            // 图鉴依赖 WeaponDatabase：封面阶段数据库未初始化 → 先按 LayerShot 的路子进一次战斗
            var cov = Object.FindObjectOfType<CoverUI>(true);
            if (cov != null) cov.StartGameSkipTutorial();
            yield return Wait(1.0f);
            var gsx = Object.FindObjectOfType<GunSelectUI>(true);
            if (gsx != null) gsx.Hide();
            // 真正开局（LayerShot 同款路径）：不给枪就不初始化武器库
            if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);
            yield return Wait(1.2f);

            CodexUI.EnsureExists();
            // 等数据库就绪后图鉴才能建（grid 非空）
            float t0 = Time.unscaledTime;
            while (CodexUI.instance != null && !CodexUI.instance.IsBuilt && Time.unscaledTime - t0 < 8f)
                yield return null;
            L("codex built=" + (CodexUI.instance != null && CodexUI.instance.IsBuilt) + " t=" + (Time.unscaledTime - t0).ToString("F1"));
            // GB_CODEXTAB 可指定拍哪一页（0 枪械 / 1 融合 / 2 材料 / 3 战绩），默认 0
            int ctab = 0;
            string cts = System.Environment.GetEnvironmentVariable("GB_CODEXTAB");
            if (!string.IsNullOrEmpty(cts)) int.TryParse(cts, out ctab);
            if (CodexUI.instance != null && !CodexUI.instance.IsBuilt) CodexUI.instance.Show();
            yield return Wait(0.6f);
            if (CodexUI.instance != null) CodexUI.instance.ShowTab(ctab);
            yield return Wait(0.9f);
            yield return Shot("13_codex_tab" + ctab);

            // 【i18n-2 · 2026-11-26】GB_CODEXMAT=1：选中第 0 个材料，拍「3 行详情 + 右下关闭提示」
            if (System.Environment.GetEnvironmentVariable("GB_CODEXMAT") == "1" && CodexUI.instance != null)
            {
                CodexUI.instance.DebugSelectMaterial(0);
                yield return Wait(0.5f);
                yield return Shot("13b_mat_detail");
            }

            // 【S2-c · 2026-11-25】GB_CODEXLANG=1：切一次语言，验「图鉴整只重建」路径。
            //   图鉴是建一次常驻的，切语言靠 OnLangChanged 销毁重建；不验这条就只能靠以后偶然发现。
            if (System.Environment.GetEnvironmentVariable("GB_CODEXLANG") == "1")
            {
                global::L.SetLang(global::L.Current == global::L.Lang.EN ? global::L.Lang.ZH : global::L.Lang.EN);
                L("切语言 -> " + global::L.Current + " 缺译=" + global::L.MissingCount);
                yield return Wait(0.8f);
                if (CodexUI.instance != null) { CodexUI.instance.Show(); CodexUI.instance.ShowTab(ctab); }
                yield return Wait(0.9f);
                yield return Shot("13b_codex_after_lang");
            }
            Application.Quit();
            yield break;
        }

        // 【P4-13 · B6】GB_STATSONLY=1：只拍档案页
        if (System.Environment.GetEnvironmentVariable("GB_STATSONLY") == "1")
        {
            StatsUI.EnsureExists();          // StatsUI 不在场景里，必须先 EnsureExists 才能拿到 instance
            if (StatsUI.instance != null) StatsUI.instance.Show();
            yield return Wait(0.8f);
            yield return Shot("12_stats");
            Application.Quit();
            yield break;
        }

        // 【P4-13 · B7】GB_BANNERONLY=1：只拍关卡横幅
        if (System.Environment.GetEnvironmentVariable("GB_BANNERONLY") == "1")
        {
            // 【S2-c】改用真实关卡表里最长的一条（弩廊），英文副标题最长，用来验自动撑宽
            LevelBannerUI.Show(2, 5, "弩廊", "术士在后排抛弹：不推进就会被耗死", new Color(0.35f, 0.55f, 0.75f));
            yield return Wait(0.55f);
            yield return Shot("11_banner");
            Application.Quit();
            yield break;
        }

        // 【B2】GB_CARDSHOT=1：只拍选枪页 —— 配合 GB_CARDSTYLE=V1..V6 出 6 套设计图
        if (System.Environment.GetEnvironmentVariable("GB_CARDSHOT") == "1")
        {
            CoverUI.EnsureExists();
            var cv2 = CoverUI.instance;
            if (cv2 != null) cv2.StartGameSkipTutorial();
            yield return Wait(1.6f);
            yield return Shot("03_gunselect");
            Application.Quit();
            yield break;
        }

        L("env: MATSTYLE=" + System.Environment.GetEnvironmentVariable("GB_MATSTYLE")
          + " MATSHOT=" + System.Environment.GetEnvironmentVariable("GB_MATSHOT"));
        L("start");

        // 【2026-11-13】GB_HOTKEYSHOT=1：只拍战斗 HUD 右上角的暂停键（强制显示，避免被状态机藏掉）
        if (System.Environment.GetEnvironmentVariable("GB_HOTKEYSHOT") == "1")
        {
            PauseMenu.EnsureExists();
            if (PauseMenu.instance != null) PauseMenu.instance.DebugShowHotkey();
            yield return Wait(1.0f);
            yield return Shot("00c_hotkey");
            Debug.Log("[HOTKEYTEST] 暂停键已截图");
            Application.Quit();
            yield break;
        }

        // ① 封面
        CoverUI.EnsureExists();
        var cover = CoverUI.instance;
        if (cover != null) cover.ShowCover();
        yield return Wait(0.7f);
        yield return Shot("01_cover");

        // 【C4 自证】GB_TIPDEMO=1 时单独拍一张「敌人名牌」（它 2600 层，封面上拍得到）
        if (System.Environment.GetEnvironmentVariable("GB_TIPDEMO") == "1")
        {
            yield return Wait(2.6f);
            yield return Shot("00b_tip");
            Debug.Log("[C4TEST] 名牌截图 00b_tip");
        }

        // 【C2 自证】深色封面上三连发：普通 / 易伤 / 重击包（战斗页太花，颜色没法核）
        if (System.Environment.GetEnvironmentVariable("GB_DMGTEST") == "1")
        {
            var dn = DamageNumberUI.instance;
            if (dn != null)
            {
                dn.DebugShowScreen(new Vector2(620f, 540f), 37, false, false);
                dn.DebugShowScreen(new Vector2(960f, 540f), 58, true, false);
                dn.DebugShowScreen(new Vector2(1300f, 540f), 128, false, true);
                yield return Wait(0.18f);
                yield return Shot("01b_dmg");
                Debug.Log("[C2TEST] 普通37 / 易伤58 / 重击128 已发（封面）");
            }
        }

        // ② 操作说明
        if (cover != null) cover.EnterTutorial();
        yield return Wait(0.9f);
        yield return Shot("02_tutorial");

        // ③ 选枪
        if (cover != null) cover.StartGameSkipTutorial();
        yield return Wait(1.2f);
        yield return Shot("03_gunselect");

        // ④ 合成页（先真正开局选一把枪，否则 OptionsFor(null) → 一条路线都不出）
        if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);
        yield return Wait(0.8f);
        GunSelectUI.EnsureExists();
        if (GunSelectUI.instance != null) GunSelectUI.instance.ShowFusion();
        yield return Wait(0.9f);
        yield return Shot("04_fusion");
        if (GunSelectUI.instance != null) GunSelectUI.instance.Hide();

        // ⑤ 增益卡
        BuffChoiceUI.EnsureExists();
        if (BuffChoiceUI.instance != null) BuffChoiceUI.instance.DebugShowOffers();
        yield return Wait(1.1f);
        yield return Shot("05_buff");
        if (BuffChoiceUI.instance != null) BuffChoiceUI.instance.HideImmediate();
        yield return Wait(0.4f);

        // 【C3 实拍 · 2026-11-13】休整面板（IntermissionUI）—— 这条以前只做了代码接线，探针从没开过它。
        //   Open(no, total, allowUpgrade)：no 从 0 起；allowUpgrade=false 时强化卡是灰的（超时分支同款）。
        IntermissionUI.EnsureExists();
        if (IntermissionUI.instance != null)
        {
            IntermissionUI.instance.Open(0, 5, true);
            yield return Wait(1.2f);
            yield return Shot("05b_intermission");
            Debug.Log("[C3TEST] 休整面板已截图 isOpen=" + IntermissionUI.IsOpen);
            IntermissionUI.instance.Close();
            yield return Wait(0.5f);
        }

        // ⑥ 图鉴（融合页 = tab 1）—— 必须先 Show()：面板只在 Show() 里 Collect+TryBuild
        CodexUI.EnsureExists();
        if (CodexUI.instance != null && !CodexUI.instance.IsBuilt) CodexUI.instance.Show();
        yield return Wait(0.6f);
        if (CodexUI.instance != null) CodexUI.instance.ShowTab(1);
        yield return Wait(0.9f);
        yield return Shot("06_codex_fusion");
        // 【B4】同一处再拍 tab0（枪械页），顺序与已跑通的一样，避免单开分支进不去
        if (CodexUI.instance != null) CodexUI.instance.ShowTab(0);
        yield return Wait(0.7f);
        yield return Shot("06b_codex_tab0");
        // 【B3】材料页（tab 2）—— 必须复用已建好的图鉴实例，单开分支时数据库未就绪会拍成游戏画面
        if (System.Environment.GetEnvironmentVariable("GB_MATSHOT") == "1")
        {
            if (CodexUI.instance != null && !CodexUI.instance.IsBuilt) CodexUI.instance.Show();
            if (CodexUI.instance != null) CodexUI.instance.ShowTab(2);
            yield return Wait(0.8f);
            if (System.Environment.GetEnvironmentVariable("GB_CODEXCLICK") == "1" && CodexUI.instance != null)
                CodexUI.instance.DebugClickAll();
            yield return Wait(0.5f);
            if (CodexUI.instance != null) CodexUI.instance.ShowTab(2);
            yield return Wait(0.4f);
            yield return Shot("06c_mat_tab2");
        }
        if (CodexUI.instance != null) CodexUI.instance.Hide();

        // ⑦ 军械库
        ArmoryUI.EnsureExists();
        if (ArmoryUI.instance != null) ArmoryUI.instance.Show();
        yield return Wait(0.9f);
        yield return Shot("07_armory");
        if (ArmoryUI.instance != null) ArmoryUI.instance.Hide();

        // ⑧ 暂停
        PauseMenu.EnsureExists();
        // 【C4 实拍 · 2026-11-13】先放一条敌人名牌，再开暂停面板 → 名牌应被「互斥」淡出。
        //   这样一张图能同时证明两件事：名牌本体长什么样、面板打开时它真的让位了。
        if (System.Environment.GetEnvironmentVariable("GB_TIPDEMO") == "1")
        {
            TipToast.Show("突袭兵 · 面板互斥自测", new Color(0.93f, 0.30f, 0.26f));
            yield return Wait(0.5f);
            yield return Shot("08_tip_before_panel");
            Debug.Log("[C4TEST] 面板前名牌已发");
        }
        if (PauseMenu.instance != null) PauseMenu.instance.Pause();
        yield return Wait(0.9f);
        yield return Shot("08_pause");
        if (PauseMenu.instance != null) PauseMenu.instance.Resume();
        yield return Wait(0.4f);

        // ⑧b 按键设置（P4-13 A5）
        KeyBindUI.Show();
        yield return Wait(0.8f);
        yield return Shot("08b_keybind");
        KeyBindUI.Hide();
        yield return Wait(0.4f);

        // ⑨ 结算（战报卡）
        ResultScreenUI.EnsureExists();
        if (ResultScreenUI.instance != null)
        {
            var st = new ResultScreenUI.RunStats();
            st.win = true;
            st.subtitle = "首领已被击杀";
            st.kills = 218;
            // GB_SECS=642 → 10:42，用来验「用时变长会不会挤」
            float secs = 432f;
            string es = System.Environment.GetEnvironmentVariable("GB_SECS");
            if (!string.IsNullOrEmpty(es)) float.TryParse(es, out secs);
            st.seconds = secs;
            st.upgrades = 7;
            st.newFusions = 2;
            st.codexFound = 11;
            st.codexTotal = 30;
            st.peakMaterial = 64;
            st.echo = 18;
            ResultScreenUI.instance.Show(st);
        }
        yield return Wait(0.9f);
        yield return Shot("09_result");

        // 【C3 实拍 · 2026-11-13】档案页（StatsUI）—— 同样是「只接了代码、从没拍过」的一条。
        ResultScreenUI.instance.gameObject.SetActive(false);
        StatsUI.EnsureExists();
        if (StatsUI.instance != null)
        {
            StatsUI.instance.Show();
            yield return Wait(1.2f);
            yield return Shot("12_stats");
            Debug.Log("[C3TEST] 档案页已截图 isOpen=" + StatsUI.isOpen);
            StatsUI.instance.Hide();
            yield return Wait(0.4f);
        }
        ResultScreenUI.instance.gameObject.SetActive(true);

        // ⑩ 战斗内（鼎文：图鉴那张只有玩家、看不到敌人血条 → 这里把时间放开、
        //    并强制「满血也显示」血条，保证画面里一定有敌人 + 血条 + HUD）
        if (ResultScreenUI.instance != null) ResultScreenUI.instance.gameObject.SetActive(false);   // 探针：结算面板让位给战斗画面
        // 【S3·N2】拍前先把「为什么没敌人」的现场记下来（timeScale / 暂停持有者 / run 是否在跑）
        Debug.Log("[S3] 10_combat 前置：timeScale=" + Time.timeScale
            + " pauseHolders=" + PauseHub.Count
            + " ld=" + (LevelDirector.instance != null)
            + " enemies=" + (EnemyHealth.All != null ? EnemyHealth.All.Count : -1));

        // 【S3·N2 根因】实测拍前 timeScale=0 / pauseHolders=3，`ForceResume` 打出被清掉的是
        //   `buff , tutorial , result` —— 探针把面板 `SetActive(false)` 直接关掉，没人调 Release
        //   ⇒ 时间永久停 0 ⇒ 敌人不生成 ⇒ 等 30s 也拍不到战斗（旧图拍到的是封面）。
        //   顺序很关键：**先恢复时间、再重开一局**（暂停中起点开始按钮不会推进 run）。
        if (Time.timeScale == 0f || PauseHub.Count > 0)
            PauseHub.ForceResume("探针 10_combat 前置");
        Time.timeScale = 1f;

        // 兜底：若此刻仍在封面（run 已结束），重开一局，否则等 30s 也等不到敌人。
        var covC = Object.FindObjectOfType<CoverUI>(true);
        if (covC != null && covC.gameObject.activeInHierarchy)
        {
            covC.StartGameSkipTutorial();
            yield return Wait(0.8f);
            // 【S3·N2 补】重开后「选择初始枪械」面板会挡住战场 —— 必须先关面板再选枪，
            //   否则拍到的还是选枪界面（实测敌人数 11 但画面全是卡片）。
            if (GunSelectUI.instance != null) GunSelectUI.instance.Hide();
            yield return Wait(0.2f);
            if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);
            yield return Wait(1.2f);
            if (GunSelectUI.instance != null) GunSelectUI.instance.Hide();   // 有些路径会再弹一次
            yield return Wait(1.2f);
            Debug.Log("[S3] 10_combat 前发现仍在封面 → 已重开一局（已关选枪面板）");
        }
        // 【A2b】原来死等 6s —— 实测那时场上还没敌人，拍出来是空场（血条/伤害数字全没有）。
        //   改成「等到真的有敌人再拍」，最多等 30s。
        float wt0 = Time.unscaledTime;
        while (Time.unscaledTime - wt0 < 30f
               && (EnemyHealth.All == null || EnemyHealth.All.Count == 0))
            yield return Wait(0.5f);
        yield return Wait(2.0f);
        if (EnemyHealthBarUI.instance != null) EnemyHealthBarUI.instance.showWhenFull = true;
        yield return Wait(1.2f);
        Debug.Log("[SHOT] 战斗页敌人数=" + (EnemyHealth.All != null ? EnemyHealth.All.Count : -1));
        yield return Shot("10_combat");


        L("done");
        yield return new WaitForSecondsRealtime(0.6f);
        Application.Quit();
    }

    static IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }

    IEnumerator Shot(string name)
    {
        yield return null;
        yield return null;
        // 【P4-13】文件名带档位前缀：A_/B_/C_，方便同面板三档横排比对
        string v = System.Environment.GetEnvironmentVariable("GB_THEME");
        if (string.IsNullOrEmpty(v)) v = "B";
        string p = Path.Combine(Dir, v.ToUpper() + "_" + name + ".png");
        ScreenCapture.CaptureScreenshot(p);
        L("shot " + name);
        yield return new WaitForSecondsRealtime(0.5f);
    }
}
