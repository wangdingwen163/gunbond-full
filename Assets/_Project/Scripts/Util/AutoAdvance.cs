using System.Collections;
using UnityEngine;

/// <summary>【2026-10-31 · P4-4 自测】`GB_AUTOADV=1`：一局自动打通 5 层 + 首领，用来验收结构。
///
/// 做法：自动开局 → 把每波窗口压到 2.5s、波间隔 0.1s → 每 0.2s 把所有敌人打到 9999 伤害
///      → 休整面板自动选「补给」→ 直到结算。
/// 目的**只验结构**（5 层是否都在跑 / 守卫长是否每层一只 / 精英几只 / 首领有没有到），
/// 不验手感与难度。所有改动都在内存里，不写盘、不影响正常游玩。
/// </summary>
public class AutoAdvance : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_AUTOADV") == null) return;
        var go = new GameObject("AutoAdvance");
        go.AddComponent<AutoAdvance>();
    }

    static void L(string s) { Debug.Log("[AUTOADV] " + s); }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(3f);
        var cover = Object.FindObjectOfType<CoverUI>(true);
        if (cover != null) cover.StartGameSkipTutorial();
        yield return new WaitForSecondsRealtime(1f);
        var gs = Object.FindObjectOfType<GunSelectUI>(true);
        if (gs != null) gs.Hide();
        if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);
        PauseHub.ForceResume("自动验收·开局");

        var ld = LevelDirector.instance;
        if (ld == null) { L("LevelDirector 为空"); yield break; }

        yield return new WaitForSecondsRealtime(0.5f);
        if (ld.waves != null)
        {
            for (int i = 0; i < ld.waves.Length; i++)
                if (ld.waves[i] != null) ld.waves[i].window = 2.5f;
            L("已把 " + ld.waves.Length + " 波窗口压到 2.5s");
        }
        ld.betweenWaveGap = 0.1f;
        ld.prepareTime = 0.1f;
        ld.waveClearDelay = 0.1f;

        // 【v0.2dm 自测】GB_BUFFSHOT=1：自动跑局不会拾取材料，直接发一张卡以验版式
        if (System.Environment.GetEnvironmentVariable("GB_BUFFSHOT") == "1")
        {
            BuffRuntime.GrantOffer();
            L("已发一张增益卡（版式验收）");
        }

        bool shotInter = false;
        bool shotBuff = false;
        float buffSeenAt = -1f;
        string shotsDir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "shots");
        int killedWaves = 0;
        int lastWave = -1;
        float t0 = Time.realtimeSinceStartup;

        while (Time.realtimeSinceStartup - t0 < 200f)
        {
            yield return new WaitForSecondsRealtime(0.2f);

            // 休整 / 强化面板：一律选「补给」，避免卡住；首次打开先抓一张图（验收过场文案）
            if (IntermissionUI.IsOpen && ld != null)
            {
                if (!shotInter)
                {
                    shotInter = true;
                    System.IO.Directory.CreateDirectory(shotsDir);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotsDir, "inter_L" + (ld.WaveIndexNow < 0 ? 1 : 1) + ".png"));
                    L("出图 休整面板");
                }
                ld.ChooseIntermission(1);
            }
            if (BuffChoiceUI.instance != null && BuffRuntime.uiOpen)
            {
                // 【v0.2dm 自测】等防误触解锁（ArmDelay 0.8s）后再拍，否则卡片是压暗态
                if (buffSeenAt < 0f) buffSeenAt = Time.realtimeSinceStartup;
                if (!shotBuff && Time.realtimeSinceStartup - buffSeenAt > 1.1f)
                {
                    shotBuff = true;
                    System.IO.Directory.CreateDirectory(shotsDir);
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(shotsDir, "buff_cards.png"));
                    L("出图 增益卡面板");
                    yield return new WaitForSecondsRealtime(0.3f);
                }
                if (shotBuff) BuffChoiceUI.instance.AutoChoose(0);
            }

            // 【v0.2cy】融合教学会自己弹面板；无头验收里要能关掉，否则 timeScale=0 会卡住整局
            if (GunSelectUI.IsShowing)
            {
                var gsel = Object.FindObjectOfType<GunSelectUI>(true);
                if (gsel != null) gsel.CancelFusion();
                PauseHub.ForceResume("自动验收·关融合面板");
            }

            // 把场上所有敌人打掉
            // 【v0.2dd · 自测】GB_SPLITKEEP=1 时不清场，让怪物活到分裂计时（验收 TempVisual 剥离）
            if (System.Environment.GetEnvironmentVariable("GB_SPLITKEEP") != "1")
            {
                // 【v0.2ei】GB_KEEPBOSS=1：自动跑只清小怪、不清首领，
                //   否则首领登场那一帧就被 9999 打死，血条/三阶段根本没法验收。
                bool keepBoss = System.Environment.GetEnvironmentVariable("GB_KEEPBOSS") == "1";
                foreach (var eh in Object.FindObjectsOfType<EnemyHealth>())
                {
                    if (eh == null) continue;
                    if (keepBoss && eh.GetComponent<BossPhase>() != null) continue;
                    eh.takedamage(9999, eh.transform.position, 0f, false);
                }
            }

            // 别死：每 0.2s 回满
            var ph = Object.FindObjectOfType<PlayerHealth>();
            if (ph != null && ph.starthealth < ph.OverhealHpMax) ph.starthealth = ph.OverhealHpMax;

            int wi = ld.WaveIndexNow;
            if (wi != lastWave)
            {
                lastWave = wi;
                killedWaves++;
            }

            if (ResultScreenUI.isOpen)
            {
                L("到达结算（用时 " + (Time.realtimeSinceStartup - t0).ToString("F1") + "s，经过 " + killedWaves + " 个波位）");
                yield break;
            }
        }
        L("超时 200s 未结算（经过 " + killedWaves + " 个波位）");
    }
}
