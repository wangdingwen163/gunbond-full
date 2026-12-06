// 【2026-11-28 · 取证】GB_MOUSESEQ=1：用**真 OS 鼠标事件**复现
//   「开致谢 → 关 → 操作说明 → 关 → 再开致谢」，看第二次为什么进不去。
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MouseSeqProbe : MonoBehaviour
{
    const string TAG = "[MOUSESEQ] ";

    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint dwFlags, uint dx, uint dy, uint dwData, System.IntPtr dwExtraInfo);
    [DllImport("user32.dll")] static extern System.IntPtr GetActiveWindow();
    [DllImport("user32.dll")] static extern bool GetWindowRect(System.IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(System.IntPtr h, ref POINT p);
    const uint MOUSEEVENTF_LEFTDOWN = 0x0002, MOUSEEVENTF_LEFTUP = 0x0004, MOUSEEVENTF_ABSOLUTE = 0x8000, MOUSEEVENTF_MOVE = 0x0001;

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_MOUSESEQ") != "1") return;
        var go = new GameObject("MouseSeqProbe");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<MouseSeqProbe>();
    }

    Vector2 origin;   // 客户区左上角在屏幕上的位置
    int winW, winH;

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(3f);

        var h = GetActiveWindow();
        RECT r; GetWindowRect(h, out r);
        POINT p = new POINT { X = 0, Y = 0 }; ClientToScreen(h, ref p);
        origin = new Vector2(p.X, p.Y);
        winW = r.R - r.L; winH = r.B - r.T;
        Debug.Log(TAG + "窗口 rect=" + r.L + "," + r.T + " " + (r.R - r.L) + "x" + (r.B - r.T)
                       + " 客户区原点=" + origin + " Screen=" + Screen.width + "x" + Screen.height);

        var btnHelp = FindBtn("操作说明");
        var btnCred = FindBtn("致谢");
        Debug.Log(TAG + "操作说明=" + Ctr(btnHelp) + "  致谢=" + Ctr(btnCred));

        // ① 先开一次致谢（鼠标）
        yield return Click(Ctr(btnCred), "①点致谢");
        yield return new WaitForSecondsRealtime(0.6f);
        Debug.Log(TAG + "① IsOpen=" + CreditsUI.IsOpen);

        // ② 关掉（点返回）
        Button back = null;
        var cv = GameObject.Find("CreditsCanvas");
        if (cv != null)
            foreach (var b in cv.GetComponentsInChildren<Button>(true))
                if (b.name != null && b.name.IndexOf("Back") >= 0) { back = b; break; }
        Debug.Log(TAG + "② 返回按钮=" + Ctr(back));
        yield return Click(Ctr(back), "②点返回");
        yield return new WaitForSecondsRealtime(0.6f);
        Debug.Log(TAG + "② IsOpen=" + CreditsUI.IsOpen);

        // ③ 点操作说明
        yield return Click(Ctr(btnHelp), "③点操作说明");
        yield return new WaitForSecondsRealtime(0.8f);
        Debug.Log(TAG + "③ TutorialOpen=" + CoverUI.TutorialOpen);

        // ④ 点操作说明页的「返回封面」
        Button tback = null;
        var tp = GameObject.Find("TutorialPanel");
        if (tp != null)
            foreach (var b in tp.GetComponentsInChildren<Button>(true))
            {
                var t = b.GetComponentInChildren<Text>();
                string s = t != null ? t.text : b.name;
                Debug.Log(TAG + "   操作说明页按钮：" + b.name + "｜" + s + "｜" + Ctr(b));
                if (s != null && (s.Contains("返回") || s.Contains("Back"))) tback = b;
            }
        yield return Click(Ctr(tback), "④点返回封面");
        yield return new WaitForSecondsRealtime(0.8f);
        Debug.Log(TAG + "④ TutorialOpen=" + CoverUI.TutorialOpen + " 致谢仍在=" + (btnCred != null && btnCred.gameObject.activeInHierarchy));

        // ⑤ 再点致谢（关键一步）
        var btnCred2 = FindBtn("致谢");
        Debug.Log(TAG + "⑤ 致谢按钮 可交互=" + (btnCred2 != null && btnCred2.interactable)
                       + " 激活=" + (btnCred2 != null && btnCred2.gameObject.activeInHierarchy) + " 位置=" + Ctr(btnCred2));
        yield return Click(Ctr(btnCred2), "⑤再点致谢");
        yield return new WaitForSecondsRealtime(0.3f);
        Debug.Log(TAG + "⑤ 0.3s IsOpen=" + CreditsUI.IsOpen);
        yield return new WaitForSecondsRealtime(1.2f);
        Debug.Log(TAG + "⑤ 1.5s IsOpen=" + CreditsUI.IsOpen);

        Application.Quit();
    }

    static Vector2 Ctr(Button b)
    {
        if (b == null) return new Vector2(-1, -1);
        var rt = b.GetComponent<RectTransform>();
        return RectTransformUtility.WorldToScreenPoint(null, rt.position);
    }

    IEnumerator Click(Vector2 client, string what)
    {
        if (client.x < 0) { Debug.Log(TAG + what + "：找不到按钮"); yield break; }
        // 显示器 2560x1440 而 Screen=1920x1080（DPI 虚拟化）→ 必须按窗口/后缓冲比例换算
        float rx = (float)winW / Screen.width, ry = (float)winH / Screen.height;
        int x = Mathf.RoundToInt(origin.x + client.x * rx);
        int y = Mathf.RoundToInt(origin.y + (Screen.height - client.y) * ry);
        if (rx != 1f || ry != 1f) Debug.Log(TAG + "  比例换算 rx=" + rx.ToString("F3") + " ry=" + ry.ToString("F3"));
        Debug.Log(TAG + what + " 屏幕=" + x + "," + y + " client=" + client);
        SetCursorPos(x, y);
        yield return new WaitForSecondsRealtime(0.25f);
        Debug.Log(TAG + "   Unity 看到的鼠标=" + Input.mousePosition);
        mouse_event(MOUSEEVENTF_LEFTDOWN, 0, 0, 0, System.IntPtr.Zero);
        yield return new WaitForSecondsRealtime(0.12f);
        mouse_event(MOUSEEVENTF_LEFTUP, 0, 0, 0, System.IntPtr.Zero);
    }

    static Button FindBtn(string name)
    {
        foreach (var b in Resources.FindObjectsOfTypeAll<Button>())
        {
            if (b == null || b.name != name) continue;
            if (!b.gameObject.scene.IsValid()) continue;
            return b;
        }
        return null;
    }
}
