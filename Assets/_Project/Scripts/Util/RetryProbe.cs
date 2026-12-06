// 【v0.2gh · 取证】GB_H_RETRY=1：自动模拟一次「再战一局」，把暂停持有链打进日志。
//   为什么需要：这条 bug 必须打到结算页点「再战」才触发，不能每次都让鼎文陪我复现。
//   ⚠ RuntimeInitializeOnLoadMethod 每次进程启动只跑一次（不是每次场景加载），
//     所以"第二次加载"必须靠 SceneManager.sceneLoaded 事件抓，不能靠 static 计数。
//   流程：启动 3s 后复刻 ResultScreenUI.Restart() 三步（skipToGunSelect / ForceResume / LoadScene(0)）
//         → 新场景 2.5s 后打印持有者 → 模拟选枪 → 1.2s 后打印 → 再等 4s（看门狗窗口）→ 判定并退出
//   判定：选枪后必须「0 个持有者 ｜ 无」、timeScale=1、封面不弹回。
//   只在 GB_H_RETRY=1 时挂载，正常游戏零影响。
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class RetryProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_H_RETRY") != "1") return;
        var go = new GameObject("RetryProbe");
        DontDestroyOnLoad(go);
        go.AddComponent<RetryProbe>();
    }

    static void L(string s) { Debug.Log("[RETRY] " + s); }

    bool armed;      // 只有我们自己触发的那次 LoadScene 才算第二阶段
    bool taken;

    void OnEnable() { SceneManager.sceneLoaded += OnSceneLoaded; }
    void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    void Start() { StartCoroutine(Phase1()); }

    IEnumerator Phase1()
    {
        yield return new WaitForSecondsRealtime(3.0f);
        L("① 模拟「再战一局」：加载前 holders=" + PauseHub.Count + " cover=" + PauseHub.Has("cover"));
        CoverUI.isOpen = false;
        CoverUI.skipToGunSelect = true;
        PauseHub.ForceResume("探针·模拟再战");
        armed = true;
        SceneManager.LoadScene(0);
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (!armed || taken) return;
        taken = true;
        StartCoroutine(Phase2());
    }

    IEnumerator Phase2()
    {
        yield return new WaitForSecondsRealtime(2.5f);
        L("② 第二次加载后：holders=" + PauseHub.Count
            + " cover=" + PauseHub.Has("cover")
            + " gunselect=" + PauseHub.Has("gunselect")
            + " 选枪面板=" + GunSelectUI.IsShowing
            + " 封面=" + CoverUI.IsShowing
            + " timeScale=" + Time.timeScale.ToString("0.##"));

        L("③ 模拟选枪（ChooseGun + Hide）");
        if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(2);
        if (GunSelectUI.instance != null) GunSelectUI.instance.Hide();

        yield return new WaitForSecondsRealtime(1.2f);
        L("④ 选枪后：holders=" + PauseHub.Count
            + " cover=" + PauseHub.Has("cover")
            + " 封面=" + CoverUI.IsShowing
            + " timeScale=" + Time.timeScale.ToString("0.##"));

        yield return new WaitForSecondsRealtime(4.0f);
        bool pass = Time.timeScale > 0f && !CoverUI.IsShowing && PauseHub.Count == 0;
        L("⑤ 看门狗窗口过后：holders=" + PauseHub.Count
            + " 封面=" + CoverUI.IsShowing
            + " timeScale=" + Time.timeScale.ToString("0.##")
            + "  → 判定 " + (pass ? "PASS" : "FAIL"));
        yield return new WaitForSecondsRealtime(0.5f);
        Application.Quit();
    }
}
