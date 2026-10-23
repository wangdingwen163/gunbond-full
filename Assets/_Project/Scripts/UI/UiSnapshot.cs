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
        get { return System.Environment.GetEnvironmentVariable("GUNBOND_UICAP") == "1"
                  || System.Environment.GetEnvironmentVariable("GUNBOND_SCENE") == "1"; }
    }

    /// <summary>【P4-9】GUNBOND_SCENE=1：跳过封面直接进战斗，5.5s 截一张场景图（美术评审用）</summary>
    static bool SceneMode
    {
        get { return System.Environment.GetEnvironmentVariable("GUNBOND_SCENE") == "1"; }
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

        if (SceneMode)
        {
            if (step == 0 && el > 1.2f)
            {
                var um = UpgradeManager.instance;
                if (um == null) return;          // 等 Boot 建好再推状态
                CoverUI.isOpen = false;
                var gsu = Object.FindObjectOfType<GunSelectUI>();
                if (gsu != null) { try { gsu.Hide(); } catch { } }
                try { um.selectedGun = 2; } catch { }
                // 场景评审：把所有 Overlay 画布关掉，只留 3D 画面（HUD/封面/准星都不挡）
                var cans = Object.FindObjectsOfType<Canvas>(true);
                for (int i = 0; i < cans.Length; i++)
                    if (cans[i] != null && cans[i].renderMode == RenderMode.ScreenSpaceOverlay)
                        cans[i].gameObject.SetActive(false);
                ApplyLook();
                step = 1;
                Debug.Log("[SCENE] 已进战斗，等待 5.5s 截图");
            }
            else if (step == 1 && el > 5.5f)
            {
                step = 2;
                string look = System.Environment.GetEnvironmentVariable("GUNBOND_LOOK");
                if (string.IsNullOrEmpty(look)) look = "current";
                string p = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "scene_" + look + ".png");
                ScreenCapture.CaptureScreenshot(p);
                Debug.Log("[SCENE] 截图 -> " + p);
            }
            else if (step == 2 && el > 6.5f)
            {
                step = 3;
                Application.Quit();
            }
            return;
        }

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

    /// <summary>【P4-9】GUNBOND_LOOK=warm|cool|neutral：只改光照/雾/环境色，便于同机位对比</summary>
    static void ApplyLook()
    {
        string look = System.Environment.GetEnvironmentVariable("GUNBOND_LOOK");
        if (string.IsNullOrEmpty(look) || look == "current") return;

        var keyGo = GameObject.Find("GUNBOND_KeyLight");
        var fillGo = GameObject.Find("GUNBOND_FillLight");
        Light key = keyGo != null ? keyGo.GetComponent<Light>() : null;
        Light fill = fillGo != null ? fillGo.GetComponent<Light>() : null;

        if (look == "warm")
        {
            if (key != null) { key.color = new Color(1f, 0.86f, 0.68f); key.intensity = 1.35f; }
            if (fill != null) { fill.color = new Color(0.45f, 0.55f, 0.75f); fill.intensity = 0.50f; }
            RenderSettings.ambientSkyColor = new Color(0.34f, 0.29f, 0.26f);
            RenderSettings.ambientEquatorColor = new Color(0.24f, 0.21f, 0.19f);
            RenderSettings.ambientGroundColor = new Color(0.12f, 0.10f, 0.08f);
            RenderSettings.fogColor = new Color(0.16f, 0.13f, 0.12f);
            RenderSettings.fogDensity = 0.012f;
        }
        else if (look == "cool")
        {
            if (key != null) { key.color = new Color(0.72f, 0.82f, 1f); key.intensity = 1.30f; }
            if (fill != null) { fill.color = new Color(0.40f, 0.55f, 0.85f); fill.intensity = 0.45f; }
            RenderSettings.ambientSkyColor = new Color(0.20f, 0.24f, 0.32f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.18f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.09f, 0.12f);
            RenderSettings.fogColor = new Color(0.09f, 0.11f, 0.15f);
            RenderSettings.fogDensity = 0.012f;
        }
        else if (look == "neutral")
        {
            if (key != null) { key.color = new Color(1f, 0.97f, 0.92f); key.intensity = 1.40f; }
            if (fill != null) { fill.color = new Color(0.60f, 0.62f, 0.70f); fill.intensity = 0.55f; }
            RenderSettings.ambientSkyColor = new Color(0.28f, 0.28f, 0.30f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.22f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.10f, 0.11f);
            RenderSettings.fogColor = new Color(0.12f, 0.12f, 0.13f);
            RenderSettings.fogDensity = 0.011f;
        }
        Debug.Log("[SCENE] look=" + look);
    }
}
