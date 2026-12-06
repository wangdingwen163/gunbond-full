using UnityEngine;

/// <summary>【v0.2df · 手柄验收工具】F7 呼出的手柄自检面板。
///
/// 【为什么要在游戏里做】
///   手柄这条路有四项只有真机才能验：轴序、死区、扳机、菜单焦点。
///   外接「Windows 游戏控制器属性」只能看到原始轴，看不到「游戏把它解释成了什么方向」——
///   中间隔着相机俯角补偿和 AimSolver 的水平面投影。这个面板直接把三段都摊开：
///   摇杆原始值 → 期望朝向 → AimSolver 实际解算出的朝向，误差一目了然。
///
/// 【开关】
///   F7 切换；环境变量 GB_PADCHECK=1 时开局自动显示。
///   关掉时只有一个 bool 判断，零开销。
///
/// 【怎么读】
///   推右摇杆向上 → 期望角应≈ 0°（正前方），实际角与之相差应 < 3°。
///   若误差很大（尤其差 90°/180°），说明 Aim X / Aim Y 的轴序或正负号不对。
/// </summary>
public class GamepadCheckUI : MonoBehaviour
{
    static GamepadCheckUI instance;
    bool visible;
    GUIStyle head, body, mono, okStyle, badStyle;
    Texture2D bg;
    readonly System.Text.StringBuilder sb = new System.Text.StringBuilder(256);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (instance != null) return;
        var go = new GameObject("GamepadCheckUI");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GamepadCheckUI>();
        instance.visible = System.Environment.GetEnvironmentVariable("GB_PADCHECK") == "1";
    }

    void Update()
    {
        // F7 在 DebugPanel(F1~F6) / PostFxCamera(F9) / ScreenshotKey(F11) 之外
        if (Input.GetKeyDown(KeyCode.F7))
        {
            visible = !visible;
            Debug.Log("[PADCHECK] " + (visible ? "显示" : "隐藏"));
        }

        DiagScan();
    }

    // 【诊断包 v0.2fa】扫 JoystickButton0~19 + 轴，按下就打日志（定位 8BitDo 真实键号）
    static readonly bool[] diagPrev = new bool[20];
    static bool diagBoot;
    static float diagAxisNext;

    void DiagScan()
    {
        if (!diagBoot)
        {
            diagBoot = true;
            string[] ns = Input.GetJoystickNames();
            string all = "";
            int cnt = 0;
            for (int i = 0; i < ns.Length; i++)
            {
                if (string.IsNullOrEmpty(ns[i])) continue;
                all += " [" + i + "]=" + ns[i];
                cnt++;
            }
            Debug.Log("[PADDIAG] 手柄槽 " + cnt + " 个" + (all.Length == 0 ? " （无）" : all));
        }

        for (int i = 0; i < 20; i++)
        {
            bool on = Input.GetKey((KeyCode)((int)KeyCode.JoystickButton0 + i));
            if (on && !diagPrev[i])
                Debug.Log("[PADDIAG] 按下 JoystickButton" + i);
            diagPrev[i] = on;
        }

        if (Time.unscaledTime >= diagAxisNext)
        {
            diagAxisNext = Time.unscaledTime + 0.5f;
            float mx = Input.GetAxisRaw("Horizontal");
            float my = Input.GetAxisRaw("Vertical");
            float ax = Input.GetAxisRaw("Aim X");
            float ay = Input.GetAxisRaw("Aim Y");
            if (Mathf.Abs(mx) > 0.2f || Mathf.Abs(my) > 0.2f || Mathf.Abs(ax) > 0.2f || Mathf.Abs(ay) > 0.2f)
                Debug.Log("[PADDIAG] 轴 Move=(" + mx.ToString("F2") + "," + my.ToString("F2")
                    + ") Aim=(" + ax.ToString("F2") + "," + ay.ToString("F2") + ")");
        }
    }

    void InitStyles()
    {
        Font f = CjkFont.Get();
        head = new GUIStyle(GUI.skin.label) { font = f, fontSize = 17, fontStyle = FontStyle.Bold };
        head.normal.textColor = new Color(1f, 0.90f, 0.60f);
        body = new GUIStyle(GUI.skin.label) { font = f, fontSize = 15 };
        body.normal.textColor = new Color(0.92f, 0.92f, 0.90f);
        mono = new GUIStyle(body) { fontSize = 15 };
        mono.normal.textColor = new Color(0.75f, 0.88f, 1f);
        okStyle = new GUIStyle(body);
        okStyle.normal.textColor = new Color(0.55f, 1f, 0.62f);
        badStyle = new GUIStyle(body);
        badStyle.normal.textColor = new Color(1f, 0.55f, 0.45f);

        bg = new Texture2D(1, 1);
        bg.SetPixel(0, 0, new Color(0.05f, 0.05f, 0.07f, 0.92f));
        bg.Apply();
    }

    void OnGUI()
    {
        if (!visible) return;
        if (head == null) InitStyles();
        if (head == null) return;

        const float W = 560f, H = 322f;
        GUI.DrawTexture(new Rect(16f, 16f, W, H), bg);

        GUILayout.BeginArea(new Rect(28f, 24f, W - 24f, H - 16f));
        GUILayout.Label("手柄自检　·　F7 开关", head);

        // 设备与驱动
        string[] pads = Input.GetJoystickNames();
        int padCount = 0;
        string firstPad = "无";
        for (int i = 0; i < pads.Length; i++)
        {
            if (string.IsNullOrEmpty(pads[i])) continue;
            if (padCount == 0) firstPad = pads[i];
            padCount++;
        }

        GUILayout.Label("设备判定：" + InputHub.DeviceLabel + "　（手柄 " + padCount + " 个）", body);
        GUILayout.Label("驱动：" + firstPad, padCount > 0 ? body : badStyle);
        GUILayout.Label("Aim X / Aim Y 轴：" + (InputHub.AxesOk ? "OK" : "缺失 —— 手柄瞄准不可用"),
            InputHub.AxesOk ? okStyle : badStyle);

        GUILayout.Space(6f);

        // 摇杆
        Vector2 l = InputHub.Move;
        Vector2 r = InputHub.StickAim;
        GUILayout.Label("左摇杆 " + Fmt(l) + "　（= 移动输入）", mono);
        GUILayout.Label("右摇杆 " + Fmt(r), mono);
        GUILayout.Label("瞄准屏幕点 " + InputHub.AimScreen.ToString("F0"), mono);

        // 期望角 vs 实际角
        Vector2 intent = InputHub.AimIntent;
        if (intent.sqrMagnitude < 0.0001f)
        {
            GUILayout.Label("右摇杆未推过死区（" + InputHub.StickDeadzone.ToString("F2") + "）→ 保持上次朝向", body);
        }
        else
        {
            float expected = ExpectedYaw(intent);
            float actual = AimSolver.HasSolution ? AimSolver.Yaw : float.NaN;
            float err = float.IsNaN(actual) ? 999f : Mathf.Abs(Mathf.DeltaAngle(actual, expected));

            GUILayout.Label("期望朝向 " + expected.ToString("F1") + "°　实际 " +
                            (float.IsNaN(actual) ? "—" : actual.ToString("F1") + "°"), mono);
            GUILayout.Label("误差 " + err.ToString("F1") + "°　" + (err < 3f ? "✔ 轴序正确" : "✘ 轴序/正负号有问题"),
                err < 3f ? okStyle : badStyle);
        }

        GUILayout.Space(6f);

        // 按钮
        sb.Length = 0;
        PadKey(sb, "A", InputHub.PadA);
        PadKey(sb, "B", InputHub.PadB);
        PadKey(sb, "X", InputHub.PadX);
        PadKey(sb, "Y", InputHub.PadY);
        PadKey(sb, "LB", InputHub.PadLB);
        PadKey(sb, "RB", InputHub.PadRB);
        PadKey(sb, "Back", InputHub.PadBack);
        PadKey(sb, "Start", InputHub.PadStart);
        PadKey(sb, "LS", InputHub.PadLStick);
        PadKey(sb, "RS", InputHub.PadRStick);
        GUILayout.Label("按钮　" + sb.ToString(), mono);

        GUILayout.Space(6f);
        GUILayout.Label("推右摇杆向上 → 期望应≈0°；向右→90°。误差大就是轴序不对。", body);
        GUILayout.EndArea();
    }

    void PadKey(System.Text.StringBuilder b, string label, int idx)
    {
        bool on = InputHub.PadHeld(idx);
        b.Append(label).Append(on ? "●  " : "○  ");
    }

    /// <summary>摇杆方向换算成世界朝向角（与 AimSolver.Yaw 同一套定义：atan2(x,z)）。
    /// 用相机自身的前/右向量做基，这样相机有偏航也不会算出常量偏差。</summary>
    static float ExpectedYaw(Vector2 intent)
    {
        Camera cam = Camera.main;
        if (cam == null) return Mathf.Atan2(intent.x, intent.y) * Mathf.Rad2Deg;

        Vector3 fwd = cam.transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
        fwd.Normalize();

        Vector3 right = cam.transform.right; right.y = 0f;
        if (right.sqrMagnitude < 1e-6f) right = Vector3.right;
        right.Normalize();

        Vector3 d = right * intent.x + fwd * intent.y;
        if (d.sqrMagnitude < 1e-6f) return 0f;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    static string Fmt(Vector2 v)
    {
        return "x=" + v.x.ToString("+0.00;-0.00; 0.00") + "  y=" + v.y.ToString("+0.00;-0.00; 0.00");
    }
}
