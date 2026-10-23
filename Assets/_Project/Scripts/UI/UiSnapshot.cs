// 銆怰18 2026-10-23銆慤I 鑷鎴浘锛氭棤澶?缂栬緫鍣ㄩ噷 ScreenCapture 涓嶅嚭鍥撅紝浣?*鎵撳寘鍚庣殑 player** 鍙互銆?
//   鐢ㄦ硶锛歴et GUNBOND_UICAP=1 && GUNBOND.exe
//   琛屼负锛?.2s 鎵撳紑銆屾搷浣滆鏄庛€嶁啋 2.2s 鎴浘 鈫?2.8s 閫€鍑猴紝鍥惧啓鍒?exe 鍚岀骇鐩綍 uicap_tutorial.png
//   鍙湪杩欎釜鐜鍙橀噺瀛樺湪鏃跺伐浣滐紝姝ｅ父娓告垙闆跺奖鍝嶏紙涓嶆寕缁勪欢涔熻兘璺戯紝鍏ㄩ潤鎬?Update 鐢?Bootstrap 椹卞姩锛夈€?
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

    /// <summary>銆怭4-9銆慓UNBOND_SCENE=1锛氳烦杩囧皝闈㈢洿鎺ヨ繘鎴樻枟锛?.5s 鎴竴寮犲満鏅浘锛堢編鏈瘎瀹＄敤锛?/summary>
    static bool SceneMode
    {
        get { return System.Environment.GetEnvironmentVariable("GUNBOND_SCENE") == "1"; }
    }

    static string DumpCanvases()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("[UICAP] ---- 鍦烘櫙閲岀殑 Canvas ----");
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
        // 灞忓箷涓婂瓨鍦ㄤ絾 active 鐨勯《灞?UI锛堟帓鏌?閫忓嚭鏉ョ殑鑿滃崟"锛?
        var all = Object.FindObjectsOfType<RectTransform>(true);
        int n = 0;
        for (int i = 0; i < all.Length && n < 40; i++)
        {
            var r = all[i];
            if (!r.gameObject.activeInHierarchy) continue;
            if (r.parent != null && r.parent.GetComponent<Canvas>() == null) continue;  // 鍙垪 Canvas 鐨勭洿鎺ュ瓙绾?
            sb.AppendLine("[UICAP] top <" + r.name + "> size=" + r.rect.width.ToString("0") + "x" + r.rect.height.ToString("0")
                + " canvas=" + (r.GetComponentInParent<Canvas>() != null ? r.GetComponentInParent<Canvas>().name : "-"));
            n++;
        }
        return sb.ToString();
    }

    // 鐢变换鎰忓父椹?MonoBehaviour 鐨?Update 璋冪敤锛堣繖閲岀敤 CrosshairUI.Update 椤鸿矾椹卞姩锛岄伩鍏嶆柊澧炵粍浠讹級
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
                if (um == null) return;          // 绛?Boot 寤哄ソ鍐嶆帹鐘舵€?
                CoverUI.isOpen = false;
                var gsu = Object.FindObjectOfType<GunSelectUI>();
                if (gsu != null) { try { gsu.Hide(); } catch { } }
                try { um.selectedGun = 2; } catch { }
                // 鍦烘櫙璇勫锛氭妸鎵€鏈?Overlay 鐢诲竷鍏虫帀锛屽彧鐣?3D 鐢婚潰锛圚UD/灏侀潰/鍑嗘槦閮戒笉鎸★級
                var cans = Object.FindObjectsOfType<Canvas>(true);
                for (int i = 0; i < cans.Length; i++)
                    if (cans[i] != null && cans[i].renderMode == RenderMode.ScreenSpaceOverlay)
                        cans[i].gameObject.SetActive(false);
                ApplyLook();
                step = 1;
                Debug.Log("[SCENE] 宸茶繘鎴樻枟锛岀瓑寰?5.5s 鎴浘");
            }
            else if (step == 1 && el > 5.5f)
            {
                step = 2;
                string look = System.Environment.GetEnvironmentVariable("GUNBOND_LOOK");
                if (string.IsNullOrEmpty(look)) look = "current";
                string p = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "scene_" + look + ".png");
                ScreenCapture.CaptureScreenshot(p);
                Debug.Log("[SCENE] 鎴浘 -> " + p);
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
            if (c != null) { try { c.EnterTutorial(); } catch (System.Exception e) { Debug.Log("[UICAP] EnterTutorial 澶辫触 " + e.Message); } }
        }
        else if (step == 1 && el > 2.2f)
        {
            step = 2;
            try { Debug.Log(DumpCanvases()); } catch (System.Exception e) { Debug.Log("[UICAP] dump 澶辫触 " + e.Message); }
            string p = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "uicap_tutorial.png");
            ScreenCapture.CaptureScreenshot(p);
            Debug.Log("[UICAP] 鎴浘 -> " + p);
        }
        else if (step == 2 && el > 3.2f)
        {
            step = 3;
            Application.Quit();
        }
    }

    /// <summary>銆怭4-9銆慓UNBOND_LOOK=warm|cool|neutral锛氬彧鏀瑰厜鐓?闆?鐜鑹诧紝渚夸簬鍚屾満浣嶅姣?/summary>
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
        // 【P4-9 第三刀】A/B/C/A2/A3 五个候选的调试分支已在 2026-10-23 定档后移除；
        //   最终选定的 A2 已烘进场景（RenderSettings + Key/Fill 光），运行期不再覆盖。
        Debug.Log("[SCENE] look=" + look);
    }
}
