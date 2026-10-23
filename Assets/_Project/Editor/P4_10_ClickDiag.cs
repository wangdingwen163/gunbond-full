// P4-10 主菜单点击诊断（只读，不改场景）
// 用法：Unity.exe -batchmode -projectPath <proj> -logFile <log> -executeMethod P4_10_ClickDiag.Run
// 目的：进 Play 后在封面停 2.5s，量「开始」按钮到底在不在屏幕里、
//       有没有别的东西挡住 Raycast、EventSystem 是否可用，最后真点一次。
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class P4_10_ClickDiag
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string K_ARM = "d_armed", K_STEP = "d_step", K_T = "d_t";

    static readonly StringBuilder log = new StringBuilder();

    static P4_10_ClickDiag()
    {
        EditorApplication.update += Tick;
    }

    [MenuItem("Tools/GUNBOND/P4-10 主菜单点击诊断", false, 31)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        SessionState.SetInt(K_ARM, 1);
        SessionState.SetInt(K_STEP, 0);
        SessionState.SetFloat(K_T, 0f);
        EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (SessionState.GetInt(K_ARM, 0) != 1) return;
        if (!EditorApplication.isPlaying) return;
        if (!Application.isPlaying) return;

        int step = SessionState.GetInt(K_STEP, 0);
        if (step == 0)
        {
            if (Time.unscaledTime < 1.5f) return;
            SessionState.SetInt(K_STEP, 1);
            SessionState.SetFloat(K_T, Time.unscaledTime);
            Dump();
            return;
        }
        if (step == 1)
        {
            if (Time.unscaledTime - SessionState.GetFloat(K_T, 0f) < 0.6f) return;
            SessionState.SetInt(K_STEP, 2);
            FlushAndExit();
        }
    }

    static void Say(string s) { log.AppendLine(s); }

    static void Dump()
    {
        Say("==== P4-10 DIAG ====");
        Say("Screen=" + Screen.width + "x" + Screen.height + " timeScale=" + Time.timeScale);

        // 1) 状态
        var gmType = typeof(GameManager);
        var stateProp = gmType.GetProperty("State", BindingFlags.Public | BindingFlags.Static);
        Say("GameManager.State=" + (stateProp != null ? stateProp.GetValue(null).ToString() : "n/a"));

        // 2) EventSystem
        var es = EventSystem.current;
        Say("EventSystem.current=" + (es == null ? "NULL" : es.name)
            + " enabled=" + (es != null && es.enabled)
            + " active=" + (es != null && es.gameObject.activeInHierarchy));
        if (es != null)
        {
            var mod = es.currentInputModule;
            Say("  inputModule=" + (mod == null ? "NULL" : mod.GetType().Name + " enabled=" + mod.enabled));
            var all = Object.FindObjectsOfType<EventSystem>(true);
            Say("  EventSystem 总数=" + all.Length);
        }

        // 3) 画布清单
        Say("---- Canvas ----");
        foreach (var c in Object.FindObjectsOfType<Canvas>(true))
        {
            if (c == null) continue;
            var gr = c.GetComponent<GraphicRaycaster>();
            Say(string.Format("  {0,-18} sort={1,-4} mode={2,-16} active={3,-5} raycaster={4}",
                c.name, c.sortingOrder, c.renderMode, c.gameObject.activeInHierarchy, gr != null));
        }

        // 4) 封面按钮几何 + 遮挡
        Say("---- Cover buttons ----");
        var cover = GameObject.Find("GunbondCover");
        Say("GunbondCover=" + (cover == null ? "NULL" : "active=" + cover.activeInHierarchy));
        if (cover != null)
        {
            var btns = cover.GetComponentsInChildren<Button>(true);
            Say("Button 数=" + btns.Length);
            for (int i = 0; i < btns.Length; i++)
            {
                var b = btns[i];
                var rt = b.GetComponent<RectTransform>();
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(rt.rect.center));
                bool inside = sp.x >= 0 && sp.x <= Screen.width && sp.y >= 0 && sp.y <= Screen.height;
                Say(string.Format("  [{0}] {1} rect={2}x{3} screen=({4:F0},{5:F0}) inside={6} active={7} interactable={8}",
                    i, b.name, rt.rect.width.ToString("F0"), rt.rect.height.ToString("F0"),
                    sp.x, sp.y, inside, b.gameObject.activeInHierarchy, b.interactable));
                if (b.name.Contains("开始") || i == 0) HitTest("    ", sp, b);
            }
        }

        // 5) 相机画面亮度（判黑屏）
        var cam = Camera.main;
        if (cam != null)
        {
            Say("Camera.main=" + cam.name + " enabled=" + cam.enabled + " clear=" + cam.clearFlags
                + " bg=" + cam.backgroundColor.ToString("F2") + " mask=0x" + cam.cullingMask.ToString("X"));
            try
            {
                var rt = new RenderTexture(160, 90, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                var prev = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(160, 90, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 160, 90), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                var px = tex.GetPixels32();
                long sum = 0;
                for (int i = 0; i < px.Length; i++) sum += (px[i].r + px[i].g + px[i].b) / 3;
                Say("Camera 渲染平均亮度=" + (sum / (float)px.Length).ToString("F1") + "/255 (0=全黑)");
                Object.DestroyImmediate(tex);
                rt.Release();
            }
            catch (System.Exception e) { Say("Camera 渲染失败: " + e.Message); }
        }
        else Say("Camera.main=NULL  ← 主相机没了");

        // 6) 真点一次「开始」
        Say("---- Click test ----");
        var startBtn = cover != null ? FindButton(cover, "开始") : null;
        if (startBtn == null) { Say("找不到「开始」按钮"); return; }
        var srt = startBtn.GetComponent<RectTransform>();
        Vector2 p = RectTransformUtility.WorldToScreenPoint(null, srt.TransformPoint(srt.rect.center));
        var hits = RaycastAll(p);
        if (hits.Count > 0)
        {
            var top = hits[0].gameObject;
            Say("点击点最上层=" + top.name + " (canvas=" + CanvasOf(top) + ")");
            var ped = new PointerEventData(EventSystem.current) { position = p, button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(top, ped, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(top, ped, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(top, ped, ExecuteEvents.pointerClickHandler);
            Say("已对 " + top.name + " 执行 pointerDown/Up/Click");
        }
        else Say("RaycastAll 空 → 没有任何可点的 UI（缺 GraphicRaycaster / 被挡净）");

        var gm2 = stateProp != null ? stateProp.GetValue(null).ToString() : "n/a";
        Say("点击后 GameManager.State=" + gm2 + " timeScale=" + Time.timeScale);
    }

    static Button FindButton(GameObject root, string label)
    {
        foreach (var b in root.GetComponentsInChildren<Button>(true))
            if (b.name == label) return b;
        return null;
    }

    static string CanvasOf(GameObject go)
    {
        var c = go.GetComponentInParent<Canvas>();
        return c == null ? "-" : c.name + "(sort " + c.sortingOrder + ")";
    }

    static void HitTest(string pad, Vector2 p, Button owner)
    {
        var hits = RaycastAll(p);
        if (hits.Count == 0) { Say(pad + "raycast: 空"); return; }
        var sb = new StringBuilder();
        for (int i = 0; i < hits.Count && i < 4; i++)
            sb.Append(hits[i].gameObject.name).Append("[").Append(CanvasOf(hits[i].gameObject)).Append("] ");
        Say(pad + "raycast 前几层: " + sb.ToString().Trim());
        if (hits[0].gameObject != owner.gameObject && !hits[0].gameObject.transform.IsChildOf(owner.transform))
            Say(pad + "⚠ 被挡住：最上层不是按钮本身");
    }

    static List<RaycastResult> RaycastAll(Vector2 p)
    {
        var res = new List<RaycastResult>();
        var ped = new PointerEventData(EventSystem.current) { position = p };
        if (EventSystem.current != null) EventSystem.current.RaycastAll(ped, res);
        return res;
    }

    static void FlushAndExit()
    {
        Say("==== END DIAG ====");
        string s = log.ToString();
        Debug.Log(s);
        try
        {
            System.IO.File.WriteAllText(
                @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\p4_10_click_diag.txt",
                s, new System.Text.UTF8Encoding(false));
        }
        catch { }
        SessionState.SetInt(K_ARM, 0);
        EditorApplication.isPlaying = false;
        EditorApplication.Exit(0);
    }
}
