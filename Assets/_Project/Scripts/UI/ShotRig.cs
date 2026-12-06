// GUNBOND · 商店图拍摄装置（ShotRig）
//   作用：一个环境变量就能批量拍「无 HUD」的干净战斗帧，跨关卡、跨光照。
//   只在 GUNBOND_SHOTRIG=1 时激活；正常游戏零影响（不挂组件、不开物体）。
//
// 环境变量（全部可选，都有默认值）：
//   GUNBOND_SHOTRIG=1        总开关
//   GUNBOND_LOOK=warm|cool|neutral|current   光照方案（复用 DebugPanel 的 look 语义由外部设置）
//   GUNBOND_SHOT_N=12        拍几张
//   GUNBOND_SHOT_T=4.5       第一张的延迟（秒）
//   GUNBOND_SHOT_DT=2.5      间隔（秒）
//   GUNBOND_SHOT_DIR=...     输出目录（默认 <exe>/shots_cap）
//   GUNBOND_SHOT_GUN=2       初始武器索引
//   GUNBOND_SHOT_GOD=1       无敌（默认开，避免中途死亡）
//   GUNBOND_SHOT_ADV=1       每次间隔清场推进波次（默认开，能拍到后续关卡）
//   GUNBOND_SHOT_KEEPUI=0    1=保留 Overlay（默认关掉，出干净图）
//   GUNBOND_SHOT_PLAY=1      【人肉试玩模式】保留 HUD / 不锁武器 / 不动 timeScale / 拍满不退出
//   GUNBOND_SHOT_HIDEFRAME=1 【单帧隐身】只在快门那一帧关掉所有 Canvas（含敌人血条层），下一帧恢复
//                            —— 玩家几乎看不到闪，但拍出来是 100% 无 UI 的干净图（试玩模式默认开）
//   GUNBOND_SHOT_HIDEHUD=1   【只关主 HUD】战斗中每帧压住 Hud / HpHud（血条、弹药、波次提示）
//                            —— 面板（升级/暂停/选枪/结算）照常工作，可玩且录出来的视频干净
//   GUNBOND_SHOT_AUTOSTART=1 【自动开局】试玩模式也自动跳过封面/选枪直接进战斗（人只管打）
using System;
using System.IO;
using System.Reflection;
using UnityEngine;

public class ShotRig : MonoBehaviour
{
    static ShotRig inst;
    bool armed, ready;
    float t0, nextAt;
    int shot;
    int total = 1;
    float dt = 2.5f;
    float firstDelay = 4.5f;
    string outDir;
    string tagName = "shot";   // 【S3·B17】原名 tag 会遮住 Component.tag（CS0108）
    bool god = true, adv = true, keepUi = false, play = false;
    bool hideFrame = false, hideHud = false, autoStart = false;
    float gunFixUntil;
    int gunFixTick;
    readonly System.Collections.Generic.List<GameObject> hudList = new System.Collections.Generic.List<GameObject>();
    GameObject hudGo, hpHudGo;
    int hudProbe = 119;
    float hudLogAt;
    int hudLogTick;
    int hudDumpTick;
    bool hudDumped;
    Canvas[] cans;
    readonly System.Collections.Generic.List<Canvas> hiddenCans = new System.Collections.Generic.List<Canvas>();
    int sinceCache = 999;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GUNBOND_SHOTRIG") != "1") return;
        if (inst != null) return;
        var go = new GameObject("__ShotRig");
        DontDestroyOnLoad(go);
        inst = go.AddComponent<ShotRig>();
        Debug.Log("[SHOTRIG] armed");
    }

    static int EnvInt(string k, int d)
    {
        string v = System.Environment.GetEnvironmentVariable(k);
        if (string.IsNullOrEmpty(v)) return d;
        int r;
        return int.TryParse(v, out r) ? r : d;
    }

    static float EnvFloat(string k, float d)
    {
        string v = System.Environment.GetEnvironmentVariable(k);
        if (string.IsNullOrEmpty(v)) return d;
        float r;
        return float.TryParse(v, System.Globalization.NumberStyles.Float,
                              System.Globalization.CultureInfo.InvariantCulture, out r) ? r : d;
    }

    void Start()
    {
        total = Mathf.Max(1, EnvInt("GUNBOND_SHOT_N", 1));
        dt = EnvFloat("GUNBOND_SHOT_DT", 2.5f);
        firstDelay = EnvFloat("GUNBOND_SHOT_T", 4.5f);
        play = EnvInt("GUNBOND_SHOT_PLAY", 0) == 1;
        god = EnvInt("GUNBOND_SHOT_GOD", play ? 0 : 1) == 1;
        adv = EnvInt("GUNBOND_SHOT_ADV", play ? 0 : 1) == 1;
        keepUi = EnvInt("GUNBOND_SHOT_KEEPUI", play ? 1 : 0) == 1;
        hideFrame = EnvInt("GUNBOND_SHOT_HIDEFRAME", play ? 1 : 0) == 1;
        hideHud = EnvInt("GUNBOND_SHOT_HIDEHUD", 0) == 1;
        autoStart = EnvInt("GUNBOND_SHOT_AUTOSTART", 0) == 1;

        string look = System.Environment.GetEnvironmentVariable("GUNBOND_LOOK");
        tag = string.IsNullOrEmpty(look) ? "current" : look;

        outDir = System.Environment.GetEnvironmentVariable("GUNBOND_SHOT_DIR");
        if (string.IsNullOrEmpty(outDir))
            outDir = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "shots_cap");
        try { Directory.CreateDirectory(outDir); } catch { }

        // 失焦不停跑（Unity 默认 runInBackground=false，后台会冻结画面 -> 拍到同一帧）
        Application.runInBackground = true;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        t0 = Time.realtimeSinceStartup;
        Debug.Log("[SHOTRIG] n=" + total + " dt=" + dt + " t0=" + firstDelay
                  + " play=" + (play ? 1 : 0) + " hideFrame=" + (hideFrame ? 1 : 0)
                  + " hideHud=" + (hideHud ? 1 : 0) + " dir=" + outDir);
    }

    // ---------- 单帧隐身：只在快门那一帧关 Canvas，下一帧立刻恢复 ----------
    void CacheCans()
    {
        cans = UnityEngine.Object.FindObjectsOfType<Canvas>(true);
        sinceCache = 0;
        int on = 0;
        for (int i = 0; i < cans.Length; i++)
            if (cans[i] != null && cans[i].enabled && cans[i].gameObject.activeInHierarchy) on++;
        Debug.Log("[SHOTRIG] hideFrame 缓存 canvas=" + cans.Length + " 可隐藏=" + on);
    }

    void HideUiForShot()
    {
        hiddenCans.Clear();
        if (cans == null) return;
        for (int i = 0; i < cans.Length; i++)
        {
            Canvas c = cans[i];
            if (c == null) continue;
            if (!c.enabled) continue;
            if (!c.gameObject.activeInHierarchy) continue;
            c.enabled = false;
            hiddenCans.Add(c);
        }
    }

    void RestoreUi()
    {
        for (int i = 0; i < hiddenCans.Count; i++)
            if (hiddenCans[i] != null) hiddenCans[i].enabled = true;
        hiddenCans.Clear();
    }

    static void KillAllQuiet()
    {
        // DebugPanel.KillAll 是私有实例方法；Mono 构建可反射调用（IL2CPP 下失败也不影响）
        try
        {
            var dp = DebugPanel.instance;
            if (dp == null) return;
            var m = typeof(DebugPanel).GetMethod("KillAll",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (m != null) m.Invoke(dp, null);
        }
        catch (Exception e) { Debug.Log("[SHOTRIG] KillAll 失败 " + e.Message); }
    }

    void Update()
    {
        if (!armed)
        {
            armed = true;
            return;   // 让 Boot 先跑完一帧
        }

        // 上一帧快门用过隐身 -> 先恢复
        if (hiddenCans.Count > 0) RestoreUi();

        // 只压主 HUD：面板不受影响，录屏全程干净
        if (hideHud)
        {
            if (hudList.Count == 0 || (++hudProbe % 60) == 0)
            {
                var names = System.Environment.GetEnvironmentVariable("GUNBOND_SHOT_HIDEHUD_NAMES");
                if (string.IsNullOrEmpty(names))
                    names = "LevelHud,PadHintBar,GunHudCanvas,EnemyBarCanvas,healthUI,ScorePlate,material,damim,DamageCanvas,CrosshairCanvas,TipRoot,BannerRoot,EnemyBuffBoardRoot";
                string[] want = names.Split(',');
                hudList.Clear();
                string miss = "";
                var trs = UnityEngine.Object.FindObjectsOfType<Transform>(true);
                for (int i = 0; i < trs.Length; i++)
                {
                    if (trs[i] == null) continue;
                    for (int k = 0; k < want.Length; k++)
                        if (trs[i].name == want[k].Trim() && !hudList.Contains(trs[i].gameObject))
                            hudList.Add(trs[i].gameObject);
                }
                for (int k = 0; k < want.Length; k++)
                {
                    bool found = false;
                    for (int i = 0; i < hudList.Count; i++)
                        if (hudList[i] != null && hudList[i].name == want[k].Trim()) { found = true; break; }
                    if (!found) miss += want[k].Trim() + ",";
                }
                Debug.Log("[SHOTRIG] HIDEHUD 命中 " + hudList.Count + " / " + want.Length + " 缺:" + miss);
            }
            for (int i = 0; i < hudList.Count; i++)
            {
                if (hudList[i] == null) continue;
                if (hudList[i].activeSelf) hudList[i].SetActive(false);
                // 有些 UI 自己会每帧把 Canvas 打开；额外压 Canvas.enabled
                Canvas cc = hudList[i].GetComponent<Canvas>();
                if (cc != null && cc.enabled) cc.enabled = false;
            }
            if (hudLogTick < 8f && Time.realtimeSinceStartup - hudLogAt > 1f)
            {
                hudLogAt = Time.realtimeSinceStartup;
                hudLogTick++;
                string st = "";
                for (int i = 0; i < hudList.Count; i++)
                    st += (hudList[i] == null ? "null" : hudList[i].name + "=" + (hudList[i].activeSelf ? "ON" : "off")) + " ";
                Debug.Log("[HIDEHUD-STATE] " + st);
            }
        }

        float el = Time.realtimeSinceStartup - t0;

        if (!ready)
        {
            if (el < 1.2f) return;
            var um = UpgradeManager.instance;
            if (um == null) return;                 // 等 Boot 建好
            CoverUI.isOpen = false;
            if (play && autoStart)
            {
                // 自动开局：跳过封面 + 定枪 + 关选枪页（人只需动手打）
                try
                {
                    var cu = UnityEngine.Object.FindObjectOfType<CoverUI>();
                    if (cu != null)
                    {
                        var m = typeof(CoverUI).GetMethod("StartGameSkipTutorial",
                            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                        if (m != null) { m.Invoke(cu, null); Debug.Log("[SHOTRIG] 已调 StartGameSkipTutorial"); }
                        else Debug.Log("[SHOTRIG] 找不到 StartGameSkipTutorial");
                    }
                }
                catch (Exception e) { Debug.Log("[SHOTRIG] 自动开局失败 " + e.Message); }
            }
            if (!play)
            {
                var gsu = UnityEngine.Object.FindObjectOfType<GunSelectUI>();
                if (gsu != null) { try { gsu.Hide(); } catch { } }
                try { um.selectedGun = EnvInt("GUNBOND_SHOT_GUN", 2); } catch { }
            }

            if (!keepUi)
            {
                var cans = UnityEngine.Object.FindObjectsOfType<Canvas>(true);
                for (int i = 0; i < cans.Length; i++)
                    if (cans[i] != null && cans[i].renderMode == RenderMode.ScreenSpaceOverlay)
                        cans[i].gameObject.SetActive(false);
            }
            if (god) { try { DebugPanel.GodMode = true; } catch { } }
            if (hideFrame) CacheCans();
            if (play && autoStart)
            {
                // 等一下让选枪页刷出来，再定枪 + 关掉
                try { if (UpgradeManager.instance != null) UpgradeManager.instance.selectedGun = EnvInt("GUNBOND_SHOT_GUN", 2); } catch { }
                var gsu2 = UnityEngine.Object.FindObjectOfType<GunSelectUI>();
                if (gsu2 != null) { try { gsu2.Hide(); Debug.Log("[SHOTRIG] 已关选枪页"); } catch { } }
                CoverUI.isOpen = false;
                Debug.Log("[SHOTRIG] autostart: 应该已经进战斗了");
                gunFixUntil = el + 8f;   // 选枪页/教程弹窗可能后到，盯 8 秒
            }
            ready = true;
            nextAt = el + firstDelay;
            Debug.Log("[SHOTRIG] in battle, first shot at +" + firstDelay + "s");
            return;
        }

        // 面板可能把 timeScale 归零（休整/升级），拍摄期间强制恢复；试玩模式不管，交给玩家
        if (!play && Time.timeScale == 0f) Time.timeScale = 1f;

        if (!hudDumped && EnvInt("GUNBOND_SHOT_HUDDUMP", 0) == 1)
        {
            hudDumped = true;
            var cv = UnityEngine.Object.FindObjectsOfType<Canvas>(true);
            for (int i = 0; i < cv.Length; i++)
            {
                if (cv[i] == null) continue;
                string line = "[HUDDUMP] canvas='" + cv[i].gameObject.name + "' mode=" + cv[i].renderMode + " active=" + cv[i].gameObject.activeSelf + " children=";
                for (int k = 0; k < cv[i].transform.childCount; k++)
                {
                    var ch = cv[i].transform.GetChild(k);
                    line += ch.name + (ch.gameObject.activeSelf ? "+ " : "- ");
                }
                Debug.Log(line);
            }
        }

        // 自动开局后 8 秒内持续清掉可能又弹出来的选枪页
        if (play && autoStart && el < gunFixUntil && (gunFixTick++ % 6) == 0)
        {
            var gs = UnityEngine.Object.FindObjectsOfType<GunSelectUI>(true);
            for (int i = 0; i < gs.Length; i++)
                if (gs[i] != null && gs[i].isActiveAndEnabled) { try { gs[i].Hide(); Debug.Log("[SHOTRIG] 清掉迟到的选枪页"); } catch { } }
            CoverUI.isOpen = false;
        }

        if (el < nextAt) return;

        if (shot >= total)
        {
            Debug.Log("[SHOTRIG] done" + (play ? " (play mode, keep running)" : ""));
            if (play) { enabled = false; return; }
            Application.Quit();
            return;
        }


        // 清场推进波次（拍到后续关卡）
        if (adv && shot > 0) KillAllQuiet();

        int lv = 1;
        try { if (LevelDirector.instance != null) lv = LevelDirector.instance.WaveLevel; } catch { }

        shot++;
        string p = Path.Combine(outDir, string.Format("{0}_{1:00}_L{2}.png", tagName, shot, lv));
        if (hideFrame)
        {
            if (cans == null || ++sinceCache >= 30) CacheCans();
            HideUiForShot();
        }
        try
        {
            ScreenCapture.CaptureScreenshot(p);
            Debug.Log("[SHOTRIG] capture -> " + p + (hideFrame ? " (hid " + hiddenCans.Count + " canvas)" : ""));
        }
        catch (Exception e) { Debug.Log("[SHOTRIG] capture fail " + e.Message); }

        nextAt = el + dt;
    }
}
