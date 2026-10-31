using System.Collections;
using UnityEngine;

/// <summary>【2026-10-31 · P4-4 自测】`GB_LAYERSHOT=1`
/// 目的：不用手点界面也能进战斗并出图，用来核对 5 层的色温与版面。
/// 流程：跳过封面 → 关选枪面板 → ChooseGun(0)（这三步与 YellowFind 一致，实测 2s 内进战斗）。
/// 配合 `GB_STARTLAYER=N` 从第 N 层第一波开局。
/// 只出图 + 打日志，不改任何玩法。
/// </summary>
public class LayerShot : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_LAYERSHOT") == null) return;
        var go = new GameObject("LayerShot");
        go.AddComponent<LayerShot>();
    }

    static void L(string s) { Debug.Log("[LAYERSHOT] " + s); }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(3f);
        var cover = Object.FindObjectOfType<CoverUI>(true);
        if (cover != null) cover.StartGameSkipTutorial();
        yield return new WaitForSecondsRealtime(1f);
        var gs = Object.FindObjectOfType<GunSelectUI>(true);
        if (gs != null) gs.Hide();
        if (UpgradeManager.instance != null) UpgradeManager.instance.ChooseGun(0);
        Time.timeScale = 1f;
        L("已进战斗");

        yield return new WaitForSecondsRealtime(3f);
        Dump();
        Shot("L" + LayerTag() + "_a");
        yield return new WaitForSecondsRealtime(4f);
        Dump();
        Shot("L" + LayerTag() + "_b");
        L("出图完成");
    }

    static string LayerTag()
    {
        string s = System.Environment.GetEnvironmentVariable("GB_STARTLAYER");
        return string.IsNullOrEmpty(s) ? "0" : s;
    }

    void Dump()
    {
        L("ambient sky=" + RenderSettings.ambientSkyColor.ToString("F3")
            + " eq=" + RenderSettings.ambientEquatorColor.ToString("F3")
            + " ground=" + RenderSettings.ambientGroundColor.ToString("F3")
            + " fog=" + RenderSettings.fogColor.ToString("F3")
            + " density=" + RenderSettings.fogDensity.ToString("F4"));
        var ehs = Object.FindObjectsOfType<EnemyHealth>();
        L("场上敌人 " + ehs.Length + " 只 ｜ fps " + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("F1"));
        L("环境音 " + AmbientDirector.DebugState());
    }

    void Shot(string name)
    {
        try
        {
            // 【2026-10-31】ScreenSpaceOverlay 的 UI 不进相机 RT → 用 ScreenCapture 抓真实画面
            string dir0 = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "shots");
            System.IO.Directory.CreateDirectory(dir0);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir0, name + ".png"));
            L("ScreenCapture " + name);
            return;
        }
        catch (System.Exception e) { L("ScreenCapture 失败，退回相机 RT: " + e.Message); }
        try
        {
            Camera cam = Camera.main;
            if (cam == null) { L("no camera"); return; }
            int w = 1600, h = 900;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prev = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = prev;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            string dir = System.IO.Path.Combine(System.IO.Directory.GetParent(Application.dataPath).FullName, "shots");
            System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
            L("出图 " + name);
        }
        catch (System.Exception e) { L("出图失败 " + e.Message); }
    }
}
