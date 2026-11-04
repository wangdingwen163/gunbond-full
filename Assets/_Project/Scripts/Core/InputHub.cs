using UnityEngine;

/// <summary>【v0.2de · Input System 底座】全游戏唯一的输入读取口。
///
/// 【为什么不再各处直接读 Input】
///   改造前有 56 处 Input./KeyCode. 散在 19 个文件里：移动、瞄准、开火、融合、换血、
///   暂停各写各的。要加手柄，就得在每一处都写一遍「键盘 or 手柄」，漏一处就是一个
///   手柄玩家的死操作；以后做改键更是无从下手。
///
/// 【做法】
///   1. 键盘鼠标路径 **保持完全一致**（读的还是同一批 API），保证手感零回归；
///   2. 手柄作为新的等价通道并行读；两条通道用 OR 合并，谁动算谁；
///   3. 自动识别最后使用的设备 → LastDevice，UI 文案可据此切换「空格 / A」；
///   4. 右摇杆瞄准转成「虚拟屏幕点」交给 AimSolver —— 瞄准的数学只有一份，
///      鼠标和摇杆走同一条解算，不会出现「手柄和鼠标两套手感」。
///
/// 【手柄按键（Windows / XInput 旧 Input 索引）】
///   0=A 1=B 2=X 3=Y 4=LB 5=RB 6=Back 7=Start 8=LStick 9=RStick
///   射击 = RB，融合 = Y，换血 = X，暂停 = Start
/// </summary>
public enum GameAction
{
    Fire,
    Fusion,
    BloodSwap,
    Pause,
    Confirm,
    Cancel
}

public enum InputDevice
{
    KeyboardMouse,
    Gamepad
}

public static class InputHub
{
    // ── 手柄按钮索引（XInput 顺序）──
    public const int PadA = 0;
    public const int PadB = 1;
    public const int PadX = 2;
    public const int PadY = 3;
    public const int PadLB = 4;
    public const int PadRB = 5;
    public const int PadBack = 6;
    public const int PadStart = 7;
    public const int PadLStick = 8;
    public const int PadRStick = 9;

    /// <summary>右摇杆死区（归一化半径）。低于此值保持上一次瞄准方向，避免抖动。</summary>
    public const float StickDeadzone = 0.25f;

    public static InputDevice Device { get; private set; }

    /// <summary>最后一次输入来自手柄。UI 文案（「按 A 确认」/「按空格」）据此切换。</summary>
    public static bool UsingGamepad
    {
        get { EnsureSampled(); return Device == InputDevice.Gamepad; }
    }

    public static string DeviceLabel
    {
        get { return UsingGamepad ? "手柄" : "键盘鼠标"; }
    }

    // ── 每帧采样 ──
    static int sampledFrame = -1;
    static Vector2 move;
    static Vector2 aimScreen;
    static Vector2 aimDir = Vector2.up;
    static bool aimDirValid;
    static bool fireHeld, fireDown;
    static bool axesOk = true;
    static Vector3 lastMouse;
    static bool loggedDevice;
    static bool traceOn;

    public static Vector2 Move { get { EnsureSampled(); return move; } }

    /// <summary>Aim X / Aim Y 两个轴能不能读（工程没导入到时为 false，手柄瞄准降级关闭）。</summary>
    public static bool AxesOk { get { EnsureSampled(); return axesOk; } }
    public static Vector2 AimScreen { get { EnsureSampled(); return aimScreen; } }
    public static bool FireHeld { get { EnsureSampled(); return fireHeld; } }
    public static bool FireDown { get { EnsureSampled(); return fireDown; } }

    /// <summary>场景重载 / 回封面时复位（避免上一局按住的键被当成这一局的按下）。</summary>
    public static void Reset()
    {
        sampledFrame = -1;
        Device = InputDevice.KeyboardMouse;
        aimDirValid = false;
        fireHeld = fireDown = false;
        move = Vector2.zero;
    }

    // ── 对外查询（消费者用这几个，不要自己碰 Input）──

    /// <summary>本帧按下：键盘 KeyCode，或手柄按钮（padButton &lt; 0 表示不接手柄）。
    /// 【v0.2dg】固定绑定用这个；可改键的动作请用 Down(GameAction)，它从 Bindings 取键。</summary>
    public static bool Down(KeyCode key, int padButton = -1)
    {
        EnsureSampled();
        if (Input.GetKeyDown(key)) { NoteKeyboard(); return true; }
        if (padButton >= 0 && PadDown(padButton)) { NoteGamepad(); return true; }
        return false;
    }

    /// <summary>持续按住。</summary>
    public static bool Held(KeyCode key, int padButton = -1)
    {
        EnsureSampled();
        if (Input.GetKey(key)) { NoteKeyboard(); return true; }
        if (padButton >= 0 && PadHeld(padButton)) { NoteGamepad(); return true; }
        return false;
    }

    /// <summary>本帧松开。</summary>
    public static bool Up(KeyCode key, int padButton = -1)
    {
        EnsureSampled();
        if (Input.GetKeyUp(key)) { NoteKeyboard(); return true; }
        if (padButton >= 0 && PadUp(padButton)) { NoteGamepad(); return true; }
        return false;
    }

    /// <summary>【v0.2dg】可改键动作的按下判定。键位来自 Bindings（存档可改）。</summary>
    public static bool Down(GameAction action)
    {
        EnsureSampled();
        return Bindings.Down(action);
    }

    /// <summary>【v0.2dg】可改键动作的持续按住判定。</summary>
    public static bool Held(GameAction action)
    {
        EnsureSampled();
        return Bindings.Held(action);
    }

    /// <summary>纯手柄按下（菜单里给「确认」用）。</summary>
    public static bool PadDown(int button)
    {
        return Input.GetKeyDown((KeyCode)((int)KeyCode.JoystickButton0 + button));
    }

    public static bool PadHeld(int button)
    {
        return Input.GetKey((KeyCode)((int)KeyCode.JoystickButton0 + button));
    }

    public static bool PadUp(int button)
    {
        return Input.GetKeyUp((KeyCode)((int)KeyCode.JoystickButton0 + button));
    }

    /// <summary>右摇杆原始值（已做死区），没有手柄时为零。</summary>
    public static Vector2 StickAim { get { EnsureSampled(); return rawStick; } }

    static Vector2 rawStick;

    /// <summary>右摇杆的世界水平意图方向；没推杆时为 Vector2.zero。</summary>
    public static Vector2 AimIntent
    {
        get
        {
            EnsureSampled();
            if (rawStick.sqrMagnitude < StickDeadzone * StickDeadzone) return Vector2.zero;
            return rawStick.normalized;
        }
    }

    // ── 采样 ──

    static void EnsureSampled()
    {
        if (sampledFrame == Time.frameCount) return;
        sampledFrame = Time.frameCount;
        Sample();
    }

    static void Sample()
    {
        // 1) 移动：InputManager 里 Horizontal/Vertical 同时挂了键盘(type 0) 与左摇杆(type 2)，
        //    同名轴取绝对值大的那个，所以这一行键盘与左摇杆天然都覆盖。
        move = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));

        // 2) 右摇杆（v0.2de 新加的两个轴；万一工程没导入到，降级为零而不是每帧抛异常）
        rawStick = Vector2.zero;
        if (axesOk)
        {
            try { rawStick = new Vector2(Input.GetAxisRaw("Aim X"), Input.GetAxisRaw("Aim Y")); }
            catch { axesOk = false; Debug.LogWarning("[INPUT] 读不到 Aim X/Aim Y 轴，手柄瞄准关闭"); }
        }

        // 3) 设备识别：谁最后动就算谁。手柄 → 摇杆 / 任意手柄键；键鼠 → 鼠标位移或敲字。
        if (rawStick.sqrMagnitude > 0.04f || PadAnyHeld()) NoteGamepad();
        Vector3 mp = Input.mousePosition;
        bool mouseMoved = (mp - lastMouse).sqrMagnitude > 9f;
        bool typed = Input.inputString.Length > 0;
        if (mouseMoved || typed || Input.GetMouseButton(0) || Input.GetMouseButton(1)) NoteKeyboard();
        lastMouse = mp;

        // 4) 瞄准屏幕点
        if (Device == InputDevice.Gamepad)
        {
            // 推杆就更新方向；松手保持上一次方向（准星停在原地，不会弹回正前）
            if (rawStick.sqrMagnitude > StickDeadzone * StickDeadzone)
            {
                aimDir = rawStick.normalized;
                aimDirValid = true;
            }
            aimScreen = GamepadAimScreen(aimDir, aimDirValid);
        }
        else
        {
            aimScreen = mp;
        }

        // 5) 开火（默认鼠标左键 / 手柄 RB，键位来自 Bindings，改键后立刻生效）
        fireHeld = Bindings.Held(GameAction.Fire);
        fireDown = Bindings.Down(GameAction.Fire);
        if (PadHeld(PadRB) || PadDown(PadRB)) NoteGamepad();
    }

    /// <summary>把右摇杆方向换算成「玩家屏幕点 + 方向 × 半径」。
    ///
    /// 【为什么不用世界坐标直接给方向】AimSolver 已经把「两个屏幕点投到玩家水平面再相减」
    /// 这套数学做对了（正交/透视都成立）。手柄只要造一个合法的屏幕点，就能复用同一套解算，
    /// 不会出现鼠标和手柄两套手感。
    ///
    /// 【俯角补偿】相机俯视 θ 度时，屏幕纵向 1 像素对应的世界前向只有 sinθ 那么多；
    /// 不补偿的话「往上推」会明显比「往右推」短，摇杆像被压扁。这里把纵向除以 sinθ 抵消。
    /// </summary>
    static Vector2 GamepadAimScreen(Vector2 dir, bool valid)
    {
        Camera cam = Camera.main;
        if (cam == null) return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        GameObject pgo = GameObject.FindGameObjectWithTag("Player");
        Vector3 pivot = pgo != null
            ? pgo.transform.position + Vector3.up * 1.0f
            : new Vector3(0f, 1f, 0f);

        Vector2 pc = cam.WorldToScreenPoint(pivot);
        if (!valid) return pc;

        float cosT = Mathf.Clamp(Vector3.Dot(cam.transform.up, Vector3.up), 0.05f, 1f);
        float sinT = Mathf.Sqrt(Mathf.Max(0f, 1f - cosT * cosT));
        if (sinT < 0.35f) sinT = 0.35f;   // 正俯视时别把纵向放大到爆

        Vector2 off = new Vector2(dir.x, dir.y / sinT);
        if (off.sqrMagnitude < 1e-6f) return pc;

        float radius = Mathf.Min(Screen.width, Screen.height) * 0.30f;
        return pc + off.normalized * radius;
    }

    static bool PadAnyHeld()
    {
        for (int b = 0; b < 10; b++)
            if (PadHeld(b)) return true;
        return false;
    }

    static void NoteGamepad()
    {
        if (Device == InputDevice.Gamepad) return;
        Device = InputDevice.Gamepad;
        if (!loggedDevice) { loggedDevice = true; Debug.Log("[INPUT] 设备切换 → 手柄"); }
    }

    static void NoteKeyboard()
    {
        if (Device == InputDevice.KeyboardMouse) return;
        Device = InputDevice.KeyboardMouse;
        if (!loggedDevice) { loggedDevice = true; Debug.Log("[INPUT] 设备切换 → 键盘鼠标"); }
    }

    /// <summary>探针：GB_INPUTLOG=1 时每 2 秒打一次设备 / 移动 / 摇杆 / 瞄准点，验收手柄用。</summary>
    public static void TraceTick()
    {
        if (traceOn == false)
        {
            traceOn = System.Environment.GetEnvironmentVariable("GB_INPUTLOG") == "1";
            if (!traceOn) return;
        }
        EnsureSampled();
        float now = Time.unscaledTime;
        if (now - traceNext < 2f) return;
        traceNext = now;
        Debug.Log("[INPUT] dev=" + DeviceLabel
            + " move=" + move.ToString("F2")
            + " stick=" + rawStick.ToString("F2")
            + " aim=" + aimScreen.ToString("F0")
            + " fire=" + fireHeld
            + " pads=" + CountPads());
    }

    static float traceNext;

    static int CountPads()
    {
        string[] names = Input.GetJoystickNames();
        int n = 0;
        for (int i = 0; i < names.Length; i++) if (!string.IsNullOrEmpty(names[i])) n++;
        return n;
    }

    /// <summary>启动时打一行，确认工程里有几个手柄 + 轴是否可用。</summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        string[] names = Input.GetJoystickNames();
        string list = names.Length == 0 ? "无" : string.Join(", ", names);
        Debug.Log("[INPUT] 启动 手柄数=" + CountPads() + " [" + list + "] 轴Aim=" + (axesOk ? "OK" : "缺失"));
    }
}
