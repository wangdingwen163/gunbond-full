// 【2026-11-28 · gh24 清账验证】GB_TIMESCALE=1：确认「暂停权只归 PauseHub」之后，
//   开局封面仍然把时间冻住（删掉 legacy 脚本里 Time.timeScale=0 的直写后不能出现「封面下怪物在动」）。
using System.Collections;
using UnityEngine;

public class TimeScaleProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_TIMESCALE") != "1") return;
        var go = new GameObject("TimeScaleProbe");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<TimeScaleProbe>();
    }

    IEnumerator Start()
    {
        for (int i = 1; i <= 6; i++)
        {
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log("[TSCALE] t=" + i + "s timeScale=" + Time.timeScale.ToString("0.00")
                      + " PauseHub=" + PauseHub.Count
                      + " cover=" + PauseHub.Has("cover")
                      + " IsShowing=" + CoverUI.IsShowing
                      + " 状态=" + GameManager.State);
        }
        Application.Quit();
    }
}
