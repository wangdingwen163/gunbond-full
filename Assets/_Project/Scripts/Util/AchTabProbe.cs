// 【N4 · 2026-11-28 取证】GB_ACH=1：打开图鉴 → 第 5 页「成就」→ 打印全部文本 + 截图，然后退出。
//   顺手跑 LTexts.ReportLatin / ReportCjk（与 GB_ASCII / GB_I18N 同一条判据），确认中英双向干净。
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

public class AchTabProbe : MonoBehaviour
{
    const string TAG = "[N4] ";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        bool ach = System.Environment.GetEnvironmentVariable("GB_ACH") == "1";
        bool tabs = System.Environment.GetEnvironmentVariable("GB_CODEXTABS") == "1";
        if (!ach && !tabs) return;
        var go = new GameObject("AchTabProbe");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<AchTabProbe>();
    }

    /// <summary>【Y4 · 2026-11-28】图鉴 5 个 tab 各拍一张 → uishop/codex_tab0..4.png</summary>
    IEnumerator TabsRoutine()
    {
        yield return new WaitForSecondsRealtime(2.4f);
        CodexUI.EnsureExists();
        var cx = CodexUI.instance;
        if (cx == null) { Debug.Log(TAG + "!! CodexUI 实例为空"); Application.Quit(); yield break; }
        string dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "uishop");
        Directory.CreateDirectory(dir);
        cx.Show();
        yield return new WaitForSecondsRealtime(0.5f);
        for (int tab = 0; tab < 5; tab++)
        {
            cx.ShowTab(tab);
            // 材料页/敌人页有刷新动画，多等几帧
            yield return new WaitForSecondsRealtime(0.45f);
            string f = Path.Combine(dir, "codex_tab" + tab + ".png");
            ScreenCapture.CaptureScreenshot(f);
            yield return new WaitForSecondsRealtime(0.55f);
            Debug.Log(TAG + "tab" + tab + " → " + f);
        }
        Application.Quit();
    }

    IEnumerator Start()
    {
        if (System.Environment.GetEnvironmentVariable("GB_CODEXTABS") == "1")
        {
            yield return TabsRoutine();
            yield break;
        }
        yield return new WaitForSecondsRealtime(2.6f);

        CodexUI.EnsureExists();
        var cx = CodexUI.instance;
        if (cx == null) { Debug.Log(TAG + "!! CodexUI 实例为空"); Application.Quit(); yield break; }
        cx.Show();
        yield return new WaitForSecondsRealtime(0.4f);
        cx.ShowTab(4);
        yield return new WaitForSecondsRealtime(0.8f);

        // 拿 CodexUI 私有的 root（不能靠 GameObject.Find 猜名字）
        var fld = typeof(CodexUI).GetField("root", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        GameObject root = fld != null ? fld.GetValue(cx) as GameObject : null;
        if (root == null) { Debug.Log(TAG + "!! 拿不到 root"); Application.Quit(); yield break; }
        Transform tree = root.transform;
        Debug.Log(TAG + "root=" + root.name + " 子物体=" + tree.childCount);
        var ts = tree.GetComponentsInChildren<Text>(true);
        Debug.Log(TAG + "语言=" + (L.IsEN ? "EN" : "ZH") + " 文本数=" + ts.Length + " IsShowing=" + CodexUI.IsShowing);
        int latin = 0, cjk = 0;
        foreach (var t in ts)
        {
            if (t == null || string.IsNullOrEmpty(t.text)) continue;
            if (!t.gameObject.activeInHierarchy) continue;
            bool hasLatin = LTexts.LatinWord(t.text) != null;
            bool hasCjk = L.HasCjk(t.text);
            if (hasLatin) latin++;
            if (hasCjk) cjk++;
            Debug.Log(TAG + "  " + (hasLatin ? "[EN]" : "") + (hasCjk ? "[CJK]" : "") + " " + t.name + "｜" + t.text.Replace("\n", " "));
        }
        Debug.Log(TAG + "可见文本 含英文词=" + latin + " 含中文=" + cjk);
        Debug.Log(TAG + "ReportLatin=" + LTexts.ReportLatin(tree, "Ach") + " · ReportCjk=" + LTexts.ReportCjk(tree, "Ach"));
        Debug.Log(TAG + "ReportOverflow=" + LTexts.ReportOverflow(tree, "Ach"));

        string dir = Path.Combine(Application.persistentDataPath, "shots");
        Directory.CreateDirectory(dir);
        string f = Path.Combine(dir, L.IsEN ? "ach_en.png" : "ach_zh.png");
        ScreenCapture.CaptureScreenshot(f);
        yield return new WaitForSecondsRealtime(1.2f);
        Debug.Log(TAG + "截图 → " + f + " 存在=" + File.Exists(f));
        Application.Quit();
    }
}
