// 【2026-11-28 · 取证】两个独立探针（环境变量开关，正常游戏零影响）：
//   GB_TEXTTEST=1  验证「英文建面板 → 切回中文」后教学页 4 条提示是否真的变回中文。
//   GB_CREDITTEST=1 诊断致谢页返回按钮（原有逻辑保留）。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class CreditsProbe : MonoBehaviour
{
    static readonly string TAG = "[CREDTEST] ";
    static readonly string TAG2 = "[TEXTTEST] ";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        bool t = System.Environment.GetEnvironmentVariable("GB_TEXTTEST") == "1";
        bool c = System.Environment.GetEnvironmentVariable("GB_CREDITTEST") == "1";
        if (!t && !c) return;
        var go = new GameObject("GunbondProbe");
        Object.DontDestroyOnLoad(go);
        var p = go.AddComponent<CreditsProbe>();
        p.mode = t ? 1 : 2;
    }

    int mode;

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(2.5f);
        if (mode == 1) yield return TextTest();
        else yield return CreditTest();
        Application.Quit();
    }

    // ---------------- 语言往返：EN 建面板 → 切 ZH ----------------
    IEnumerator TextTest()
    {
        L.SetLang(L.Lang.EN);
        yield return new WaitForSecondsRealtime(0.4f);
        if (CoverUI.instance != null) CoverUI.instance.EnterTutorial();
        yield return new WaitForSecondsRealtime(1.0f);
        DumpTutorial("建面板时是 EN");

        L.SetLang(L.Lang.ZH);
        yield return new WaitForSecondsRealtime(1.2f);
        DumpTutorial("切到 ZH 之后");
    }

    void DumpTutorial(string when)
    {
        var go = GameObject.Find("TutorialPanel");
        if (go == null) { Debug.Log(TAG2 + when + "：找不到 TutorialPanel"); return; }
        var ts = go.GetComponentsInChildren<Text>(true);
        int latin = 0;
        Debug.Log(TAG2 + "=== " + when + "（" + ts.Length + " 个 Text）===");
        foreach (var t in ts)
        {
            if (t == null || string.IsNullOrEmpty(t.text)) continue;
            bool hasLatinWord = LTexts.LatinWord(t.text) != null;
            if (hasLatinWord) latin++;
            Debug.Log(TAG2 + (hasLatinWord ? "  [EN残留] " : "  ") + t.name + "｜" + t.text.Replace("\n", "⏎"));
        }
        Debug.Log(TAG2 + when + " → 含英文单词的 Text = " + latin + " 条");
    }

    // ---------------- 致谢页按钮 ----------------
    IEnumerator CreditTest()
    {
        if (!CreditsUI.IsOpen) { CreditsUI.OpenCredits(); Debug.Log(TAG + "调用 OpenCredits()"); }
        yield return new WaitForSecondsRealtime(0.8f);
        Debug.Log(TAG + "IsOpen=" + CreditsUI.IsOpen + " EventSystem=" + (EventSystem.current != null));

        var canvasGo = GameObject.Find("CreditsCanvas");
        if (canvasGo == null) { Debug.Log(TAG + "!! 找不到 CreditsCanvas"); yield break; }

        Button back = null;
        foreach (var b in canvasGo.GetComponentsInChildren<Button>(true))
            if (b.name != null && b.name.IndexOf("Back") >= 0) { back = b; break; }
        if (back == null) { Debug.Log(TAG + "!! 找不到 Back 按钮"); yield break; }

        var rt = back.GetComponent<RectTransform>();
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, rt.position);
        Debug.Log(TAG + "Back screen=" + screen.x.ToString("0") + "," + screen.y.ToString("0")
                       + " 屏=" + Screen.width + "x" + Screen.height
                       + " interactable=" + back.interactable
                       + " 鼠标=" + Input.mousePosition.x.ToString("0") + "," + Input.mousePosition.y.ToString("0")
                       + " 光标可见=" + Cursor.visible);

        var es = EventSystem.current;
        var pd = new PointerEventData(es) { position = screen };
        var hits = new List<RaycastResult>();
        es.RaycastAll(pd, hits);
        for (int i = 0; i < hits.Count && i < 5; i++)
            Debug.Log(TAG + "  命中#" + i + " " + hits[i].gameObject.name + " depth=" + hits[i].depth);

        // 停留 2 秒，看有没有「无输入自动关闭」（手柄 A 脏值）
        float t0 = Time.unscaledTime;
        bool closedByItself = false;
        while (Time.unscaledTime - t0 < 2f)
        {
            if (!CreditsUI.IsOpen) { closedByItself = true; break; }
            yield return null;
        }
        Debug.Log(TAG + "静止 2s 期间自行关闭=" + closedByItself);

        ExecuteEvents.Execute(back.gameObject, new PointerEventData(es) { position = screen }, ExecuteEvents.pointerClickHandler);
        yield return new WaitForSecondsRealtime(0.3f);
        Debug.Log(TAG + "强制 click 后 IsOpen=" + CreditsUI.IsOpen);
    }
}
