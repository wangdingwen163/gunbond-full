// 【R18 2026-10-23】UI 自检截图：无头/编辑器里 ScreenCapture 不出图，但**打包后的 player** 可以。
//   用法：set GUNBOND_UICAP=1 && GUNBOND.exe
//   行为：1.2s 打开「操作说明」→ 2.2s 截图 → 2.8s 退出，图写到 exe 同级目录 uicap_tutorial.png
//   只在这个环境变量存在时工作，正常游戏零影响（不挂组件也能跑，全静态 Update 由 Bootstrap 驱动）。
using System.IO;
using UnityEngine;

public static class UiSnapshot
{
    static bool armed;
    static float t0;
    static int step;

    public static bool Enabled
    {
        get { return System.Environment.GetEnvironmentVariable("GUNBOND_UICAP") == "1"; }
    }

    static string DumpCanvases()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("[UICAP] ---- 场景里的 Canvas ----");
        var cs = Object.FindObjectsOfType<Canvas>(true);
        for (int i = 0; i < cs.Length; i++)
        {
            var c = cs[i];
            sb.AppendLine("[UICAP] Canvas " + c.name
                + " sort=" + c.sortingOrder + " mode=" + c.renderMode
                + " active=" + c.gameObject.activeInHierarchy
                + " root=" + (c.transform.parent == null ? "(root)" : c.transform.parent.name));
        }
        var tut = GameObject.Find("TutorialPanel");
        if (tut != null)
        {
            sb.AppendLine("[UICAP] TutorialPanel parent=" + (tut.transform.parent != null ? tut.transform.parent.name : "(null)")
                + " siblingIndex=" + tut.transform.GetSiblingIndex()
                + "/" + (tut.transform.parent != null ? tut.transform.parent.childCount : -1)
                + " active=" + tut.activeInHierarchy);
            var rt = tut.GetComponent<RectTransform>();
            sb.AppendLine("[UICAP] TutorialPanel rect=" + rt.rect.width + "x" + rt.rect.height
                + " anchored=" + rt.anchoredPosition);
        }
        // 屏幕上存在但 active 的顶层 UI（排查"透出来的菜单"）
        var all = Object.FindObjectsOfType<RectTransform>(true);
        int n = 0;
        for (int i = 0; i < all.Length && n < 40; i++)
        {
            var r = all[i];
            if (!r.gameObject.activeInHierarchy) continue;
            if (r.parent != null && r.parent.GetComponent<Canvas>() == null) continue;  // 只列 Canvas 的直接子级
            sb.AppendLine("[UICAP] top <" + r.name + "> size=" + r.rect.width.ToString("0") + "x" + r.rect.height.ToString("0")
                + " canvas=" + (r.GetComponentInParent<Canvas>() != null ? r.GetComponentInParent<Canvas>().name : "-"));
            n++;
        }
        return sb.ToString();
    }

    // 由任意常驻 MonoBehaviour 的 Update 调用（这里用 CrosshairUI.Update 顺路驱动，避免新增组件）
    public static void Tick()
    {
        if (!Enabled) return;
        if (!armed) { armed = true; t0 = Time.realtimeSinceStartup; step = 0; return; }

        float el = Time.realtimeSinceStartup - t0;

        if (step == 0 && el > 1.2f)
        {
            step = 1;
            var c = CoverUI.instance;
            if (c != null) { try { c.EnterTutorial(); } catch (System.Exception e) { Debug.Log("[UICAP] EnterTutorial 失败 " + e.Message); } }
        }
        else if (step == 1 && el > 2.2f)
        {
            step = 2;
            try { Debug.Log(DumpCanvases()); } catch (System.Exception e) { Debug.Log("[UICAP] dump 失败 " + e.Message); }
            string p = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "uicap_tutorial.png");
            ScreenCapture.CaptureScreenshot(p);
            Debug.Log("[UICAP] 截图 -> " + p);
        }
        else if (step == 2 && el > 3.2f)
        {
            step = 3;
            Application.Quit();
        }
    }
}
