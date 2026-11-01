using System.Collections;
using UnityEngine;

/// <summary>【P4-5d · 2026-11-01】自测：复现「教程 → 跳过教程 → 关间休整」这条链，
/// 验证主画布子节点是否被还原、休整面板是否真的在屏上。
///
/// 为什么要有它：11-01 实机卡死的根因是 **父画布被整块关掉** ——
/// 光看 `panel.activeSelf` 永远是 true，日志也说"面板打开了"，但屏幕上什么都没有。
/// 只有真的走一遍这条链、再看 activeInHierarchy，才算验过。
///
/// 只在 env GB_IMTEST=1 时启动（真机发布不会触发）。
/// </summary>
public class P45d_ImTest : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_IMTEST") != "1")
            return;
        if (Object.FindObjectOfType<P45d_ImTest>() != null)
            return;
        var go = new GameObject("P45d_ImTest");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<P45d_ImTest>();
    }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(2.0f);

        Canvas main = UiScaler.Main();
        Dump("① 初始", main);

        if (CoverUI.instance == null)
        {
            Debug.Log("[IMTEST] FAIL 没有 CoverUI");
            Application.Quit();
            yield break;
        }

        CoverUI.instance.EnterTutorial();
        yield return new WaitForSecondsRealtime(0.4f);
        Dump("② 教程打开后", main);

        CoverUI.instance.StartGameSkipTutorial();
        yield return new WaitForSecondsRealtime(0.6f);
        Dump("③ 跳过教程后", main);

        IntermissionUI.EnsureExists();
        yield return null;
        if (IntermissionUI.instance == null)
        {
            Debug.Log("[IMTEST] FAIL 没有 IntermissionUI");
            Application.Quit();
            yield break;
        }

        IntermissionUI.instance.Open(0, 5);
        yield return new WaitForSecondsRealtime(0.4f);

        GameObject ic = GameObject.Find("IntermissionCanvas");
        bool icActive = ic != null && ic.activeInHierarchy;
        Debug.Log("[IMTEST] ④ 休整打开：canvas=" + (ic != null ? ic.name : "<null>")
            + " activeInHierarchy=" + icActive
            + " IsLive=" + IntermissionUI.IsLive
            + " uiOpen=" + BuffRuntime.uiOpen);
        Debug.Log((icActive && IntermissionUI.IsLive) ? "[IMTEST] PASS" : "[IMTEST] FAIL");

        yield return new WaitForSecondsRealtime(0.3f);
        Application.Quit();
    }

    void Dump(string tag, Canvas main)
    {
        if (main == null)
        {
            Debug.Log("[IMTEST] " + tag + " 主画布 null");
            return;
        }
        var sb = new System.Text.StringBuilder();
        sb.Append("[IMTEST] ").Append(tag).Append(" 主画布子节点 ")
          .Append(main.transform.childCount).Append(" 个·");
        int off = 0;
        for (int i = 0; i < main.transform.childCount; i++)
        {
            Transform t = main.transform.GetChild(i);
            if (!t.gameObject.activeSelf)
                off++;
            sb.Append(' ').Append(t.name).Append(t.gameObject.activeSelf ? "=on" : "=OFF");
        }
        sb.Append(" ｜ 关着 ").Append(off);
        Debug.Log(sb.ToString());
    }
}
