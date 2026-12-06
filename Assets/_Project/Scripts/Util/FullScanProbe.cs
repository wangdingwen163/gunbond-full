// 【P5-4 · 2026-11-28 清账】GB_SCAN=1：把能建的面板都建出来，然后**全场景 Canvas** 扫一遍
//   中文模式 → 找"中文里夹英文词"；英文模式 → 找"还残留中文"。
//   为什么不再只靠 8 个 ReportOverflow 调用点：HUD / 暂停 / 致谢 / 图鉴 5 页 / 档案都不在其中，
//   而鼎文报过的「超血 +10 overheal」正好落在 HUD 上。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class FullScanProbe : MonoBehaviour
{
    const string TAG = "[SCAN] ";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_SCAN") != "1") return;
        var go = new GameObject("FullScanProbe");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<FullScanProbe>();
    }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(3f);

        // 1) 把懒建的面板都建出来（不进入游戏，能建的都建）
        TryOpen("credits", () => CreditsUI.OpenCredits());
        yield return new WaitForSecondsRealtime(0.5f);
        if (CreditsUI.IsOpen && CreditsUI.instance != null) CreditsUI.instance.Close();

        CodexUI.EnsureExists();
        if (CodexUI.instance != null)
        {
            CodexUI.instance.Show();
            yield return new WaitForSecondsRealtime(0.4f);
            for (int t = 0; t < 5; t++) { CodexUI.instance.ShowTab(t); yield return null; }
            CodexUI.instance.Hide();
            yield return new WaitForSecondsRealtime(0.3f);
        }

        StatsUI.EnsureExists();
        if (StatsUI.instance != null) { StatsUI.instance.Show(); yield return new WaitForSecondsRealtime(0.4f); }
        ArmoryUI.EnsureExists();
        yield return new WaitForSecondsRealtime(0.3f);

        // 2) 全场景 Canvas 扫描
        var canvases = Resources.FindObjectsOfTypeAll<Canvas>();
        int totalTexts = 0, bad = 0, shown = 0;
        var seen = new HashSet<int>();
        foreach (var cv in canvases)
        {
            if (cv == null || !cv.gameObject.scene.IsValid()) continue;
            if (!seen.Add(cv.GetInstanceID())) continue;
            var ts = cv.GetComponentsInChildren<Text>(true);
            if (ts.Length == 0) continue;
            totalTexts += ts.Length;
            var hits = new List<string>();
            foreach (var t in ts)
            {
                if (t == null || string.IsNullOrEmpty(t.text)) continue;
                if (!t.gameObject.activeInHierarchy) continue;      // 只看玩家真的会看到的那一层
                string why = L.IsEN ? (L.HasCjk(t.text) ? "中文" : null) : LTexts.LatinWord(t.text);
                if (why == null) continue;
                hits.Add(t.name + "｜" + t.text.Replace("\n", " ") + "｜" + why);
            }
            if (hits.Count == 0) continue;
            bad += hits.Count;
            Debug.Log(TAG + "canvas=" + cv.name + "(" + cv.sortingOrder + ") 命中 " + hits.Count);
            foreach (var h in hits)
            {
                if (shown++ >= 60) break;
                Debug.Log(TAG + "   " + h.Substring(0, System.Math.Min(150, h.Length)));
            }
        }
        Debug.Log(TAG + "总计 canvas 文本=" + totalTexts + " 可疑=" + bad + " 语言=" + (L.IsEN ? "EN" : "ZH"));
        Application.Quit();
    }

    static void TryOpen(string what, System.Action a)
    {
        try { a(); } catch (System.Exception e) { Debug.Log(TAG + what + " 打开失败：" + e.Message); }
    }
}
