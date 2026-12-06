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
    /// <summary>【2026-11-27】扳机的虚拟键号：旧 Input 里扳机不是按钮而是轴（9th axis），
    /// 这里给一个 10 以上的假键号，Pad* 内部特判走轴读，不占用真实按键。</summary>
    public const int PadRT = 18;
    public const int PadBack = 6;
    public const int PadStart = 7;
    public const int PadLStick = 8;
    public const int PadRStick = 9;

    /// <summary>右摇杆死区（归一化半径）。低于此值保持上一次瞄准方向，避免抖动。</summary>
    // 【2026-11-15 · 修吸附抖动】0.25 -> 0.32。
    //   实机日志：stick=(0.00,0.26) 这类小值正好压在死区边缘，
    //   归一化后方向剧烈摆动 → 角度判定反复穿越锥角边界，吸附「锁一下丢一下」513 次。
    public const float StickDeadzone = 0.32f;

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
    // 【v0.2fx】准星对应的世界点：有它就直接算朝向，不再把屏幕点投到水平面
    static bool aimWorldOk;
    static Vector3 aimWorld;
    static Vector2 aimDir = Vector2.up;
    static bool aimDirValid;
    static bool fireHeld, fireDown;

    /// <summary>【v0.2gh8 · 验收专用】True 时等价于按住开火；真机永远是 false。</summary>
    public static bool ForceFireHeld;
    static bool axesOk = true;
    static Vector3 lastMouse;
    static bool loggedDevice;
    // 【v0.2fz·粘滞键盘】鼠标/键盘动过之后，这段时间内不让摇杆把设备抢回去
    const float StickyKeyboardSec = 1.5f;
    // 【v0.2ga·切换门槛】切设备要比瞄准死区更高：摇杆静止漂移（实测 8BitDo 约 0.2~0.35）
    //   不应该把手柄设成主输入；要「故意推一下」（> 0.55）才算换设备。
    const float PadSwitchMag = 0.55f;
    static float keyboardStickyUntil;
    static bool traceOn;

    public static Vector2 Move { get { EnsureSampled(); return move; } }

    /// <summary>Aim X / Aim Y 两个轴能不能读（工程没导入到时为 false，手柄瞄准降级关闭）。</summary>
    public static bool AxesOk { get { EnsureSampled(); return axesOk; } }
    public static Vector2 AimScreen { get { EnsureSampled(); return aimScreen; } }

    /// <summary>【v0.2fx】本帧准星对应的世界点是否可用。
    /// 手柄两条路径都给（吸附=敌人碰撞体中心 / 自由=前方 6 米地面点）；
    /// 鼠标为 false —— 鼠标走 AimSolver 的射线命中点，那才是光标底下真正的表面。</summary>
    public static bool HasAimWorldPoint { get { EnsureSampled(); return aimWorldOk; } }
    public static Vector3 AimWorldPoint { get { EnsureSampled(); return aimWorld; } }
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
        assistTarget = null;
        assistName = "无";
        aimWorldOk = false;
        aimWorld = Vector3.zero;
        keyboardStickyUntil = 0f;   // 【v0.2fz·Reset复位】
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
    // ── 【v0.2fd】手柄按键上升沿自维护 ──
    //   鼎文 2026-11-08 实机：`GetKey` 有明显反应（PADDIAG 能打出所有键），
    //   但所有依赖 `GetKeyDown` 的「按 A 确认」全灭（封面/选枪/增益卡）。
    //   Unity 旧输入对部分 XInput 设备的 GetKeyDown 有已知不稳定 ——
    //   这里自己算上升沿，与 GetKeyDown 取 OR：两条路任一条通就能用。
    //   必须由 PadTickRunner（DefaultExecutionOrder -900）在 UI 之前每帧调用。
    static readonly bool[] padPrevDown = new bool[10];
    static readonly bool[] padEdge = new bool[10];

    // ── 【v0.2ff】GB_PADSIM=1：把键盘映射成手柄按键，无人值守验完整手柄链路 ──
    //   J=A  K=B  L=X  O=Y  U=LB  I=RB  N=Back  P=Start
    //   只在自测时开；正常游戏读不到这些键（移动是 WASD、开火是鼠标/RB）。
    static int padSimMode = -1;

    static bool PadSimOn()
    {
        if (padSimMode < 0)
            padSimMode = System.Environment.GetEnvironmentVariable("GB_PADSIM") == "1" ? 1 : 0;
        return padSimMode == 1;
    }

    public static bool PadSimActive { get { return PadSimOn(); } }

    static bool SimHeld(int i)
    {
        switch (i)
        {
            case PadRT: return Input.GetKey(KeyCode.T);
            case PadA: return Input.GetKey(KeyCode.J);
            case PadB: return Input.GetKey(KeyCode.K);
            case PadX: return Input.GetKey(KeyCode.L);
            case PadY: return Input.GetKey(KeyCode.O);
            case PadLB: return Input.GetKey(KeyCode.U);
            case PadRB: return Input.GetKey(KeyCode.I);
            case PadBack: return Input.GetKey(KeyCode.N);
            case PadStart: return Input.GetKey(KeyCode.P);
            default: return false;
        }
    }

    static float rtAxis = -1f;      // 本帧扳机轴值（-1 = 本帧还没读）
    static bool rtPrevDown;
    static bool rtLogged;
    static bool rtChecked;

    /// <summary>扳机当前是否按下（轴 "TriggerRT"，阈值 0.35）。轴不存在时安全返回 false。</summary>
    static bool RTNow()
    {
        if (rtAxis < 0f)
        {
            try { rtAxis = Input.GetAxisRaw("TriggerRT"); }
            catch { rtAxis = 0f; }
        }
        if (rtAxis > 0.35f && !rtLogged)
        {
            rtLogged = true;
            Debug.Log("[INPUT] 扳机 TriggerRT 生效 value=" + rtAxis.ToString("F2"));
        }
        if (!rtChecked)
        {
            rtChecked = true;
            Debug.Log("[INPUT] TriggerRT 轴值=" + rtAxis.ToString("F2") + "（0=未接/未按；负数常见于未映射）");
        }
        return rtAxis > 0.35f;
    }

    public static void Tick()
    {
        rtAxis = -1f;
        bool sim = PadSimOn();
        if (sim) Device = InputDevice.Gamepad;   // 自测时强制走手柄通道

        for (int i = 0; i < 10; i++)
        {
            bool now = sim ? SimHeld(i) : Input.GetKey((KeyCode)((int)KeyCode.JoystickButton0 + i));
            padEdge[i] = now && !padPrevDown[i];
            padPrevDown[i] = now;
        }
        if (resetEdgeNextFrame)
        {
            resetEdgeNextFrame = false;
            for (int i = 0; i < 10; i++) padEdge[i] = false;
        }
        rtPrevDown = RTNow();
    }

    static bool resetEdgeNextFrame;

    public static bool AnyPadPressed()
    {
        for (int i = 0; i < 10; i++) if (padEdge[i]) return true;
        return false;
    }

    public static bool PadDown(int button)
    {
        if (button == PadRT) return RTNow() && !rtPrevDown;
        if (button < 0 || button >= 10)
            return Input.GetKeyDown((KeyCode)((int)KeyCode.JoystickButton0 + button));
        bool gkd = Input.GetKeyDown((KeyCode)((int)KeyCode.JoystickButton0 + button));
        return gkd || padEdge[button];
    }

    public static bool PadHeld(int button)
    {
        if (button == PadRT) return RTNow();
        return Input.GetKey((KeyCode)((int)KeyCode.JoystickButton0 + button));
    }

    public static bool PadUp(int button)
    {
        if (button == PadRT) return !RTNow() && rtPrevDown;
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

    // ── 【v0.2fb】锥形吸附（手柄专属）──
    //   为什么：手柄只能表达「方向」，GamepadAimWorld 再把它换成
    //   「玩家屏幕点 + 30% 屏宽」的固定点（1080p ≈ 4.05 米）。
    //   正交相机的射线方向恒定，那条射线恰好在 4 米处扎进地板，
    //   近身和远处的敌人都不在线上 → 打不中（鼎文实测）。
    //   做法：摇杆方向 ±22° 内挑「距离+角度」最优的活敌人，直接把瞄准点
    //   设成它的屏幕位置，相机射线必然穿过它，近中远全中。

    // 【2026-11-15】22 -> 26：实机反馈「吸附力度没感觉到」，锥角放宽一档
    public const float AssistConeDeg = 26f;
    /// 【2026-11-15 · 修抖动】锁定后的保持窗口：这段时间内不改主意（除非目标死了）
    public const float AssistHoldSec = 0.35f;
    public const float AssistMaxDist = 14f;

    /// 【P5 · 2026-11-23】吸附日志降噪：一局 3 次就刷了 861 行（每次击杀都打一对）。
    ///   默认关，排查时设环境变量 GB_DBG_ASSIST=1。
    public static readonly bool DebugAssist =
        System.Environment.GetEnvironmentVariable("GB_DBG_ASSIST") == "1";
    static Transform assistTarget;
    static string assistName = "无";
    /// 【2026-11-15 · 修抖动】锁定保持到哪个时刻；窗口内只认当前目标
    static float assistLockUntil;
    static Transform padPlayer;

    // 【v0.2fc】吸附诊断：锥内候选数 / 最近候选的角度与距离（每 1.5s 打一行）
    static float diagNext;
    static int diagCandidates;
    static float diagBestAngle = -1f;
    static float diagBestDist = -1f;

    /// <summary>当前吸附目标；null = 锥内没有活敌人（此时射击走水平射线兜底）。</summary>
    public static Transform AssistTarget
    {
        get { EnsureSampled(); return PadEnemyAlive(assistTarget) ? assistTarget : null; }
    }

    static bool PadEnemyAlive(Transform t)
    {
        if (t == null) return false;
        var e = t.GetComponent<EnemyHealth>();
        return e != null && !e.isdead;
    }

    static Transform PadPlayer()
    {
        if (padPlayer == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) padPlayer = p.transform;
        }
        return padPlayer;
    }

    /// <summary>【v0.2fx】吸附目标的「瞄准世界点」：有碰撞体取碰撞体中心，否则取身体中部。
    /// 和 AssistScreenPoint 用同一个点，保证「准星画在哪」和「朝向算到哪」是同一个位置。</summary>
    static Vector3 AssistWorldPoint(Transform t)
    {
        if (t == null) return Vector3.zero;
        Collider c = t.GetComponent<Collider>();
        return c != null ? c.bounds.center : t.position + Vector3.up * 0.5f;
    }

    static Vector3 AssistScreenPoint(Transform t)
    {
        Camera cam = Camera.main;
        if (cam == null) return new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        Collider c = t.GetComponent<Collider>();
        Vector3 w = c != null ? c.bounds.center : t.position + Vector3.up * 0.5f;
        return cam.WorldToScreenPoint(w);
    }

    static Transform FindAssistTarget(Vector2 dir)
    {
        Camera cam = Camera.main;
        Transform pl = PadPlayer();
        if (cam == null || pl == null) return null;

        Vector3 fwd = cam.transform.forward; fwd.y = 0f;
        Vector3 right = cam.transform.right; right.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f || right.sqrMagnitude < 1e-6f) return null;
        fwd.Normalize(); right.Normalize();

        Vector3 want = right * dir.x + fwd * dir.y;
        if (want.sqrMagnitude < 1e-6f) return null;
        want.Normalize();

        Vector3 p = pl.position;

        // 【2026-11-15 · 修抖动】锁定期内直接认当前目标，不走角度判定。
        //   原来只有 8° 的角度迟滞，摇杆小值抖动时方向摆动就足以反复穿出锥角。
        if (assistTarget != null && Time.unscaledTime < assistLockUntil && PadEnemyAlive(assistTarget))
            return assistTarget;

        // 迟滞：上一帧锁定的目标只要还在 30° 内、还活着，就继续锁（避免两个敌之间来回抖）
        if (PadEnemyAlive(assistTarget))
        {
            Vector3 d0 = assistTarget.position - p; d0.y = 0f;
            float dist0 = d0.magnitude;
            if (dist0 > 0.3f && dist0 <= AssistMaxDist * 1.3f
                && Vector3.Angle(want, d0.normalized) <= AssistConeDeg + 8f)
            {
                assistLockUntil = Time.unscaledTime + AssistHoldSec;   // 【2026-11-15】续锁
                return assistTarget;
            }
        }

        Transform best = null;
        float bestScore = float.MaxValue;
        diagCandidates = 0;
        diagBestAngle = -1f;
        diagBestDist = -1f;
        var list = EnemyHealth.All;
        for (int i = 0; i < list.Count; i++)
        {
            EnemyHealth e = list[i];
            if (e == null || e.isdead) continue;
            Vector3 d = e.transform.position - p; d.y = 0f;
            float dist = d.magnitude;
            if (dist < 0.35f || dist > AssistMaxDist) continue;
            float ang = Vector3.Angle(want, d / dist);
            if (ang > AssistConeDeg) continue;
            diagCandidates++;
            float score = dist * 0.7f + ang * 0.25f;
            if (score < bestScore)
            {
                bestScore = score; best = e.transform;
                diagBestAngle = ang; diagBestDist = dist;
            }
        }
        if (best != null) assistLockUntil = Time.unscaledTime + AssistHoldSec;   // 【2026-11-15】新锁也给窗口
        return best;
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
        //
        // 【v0.2fz·设备阈值统一 · 2026-11-20】三个补丁。起因（实机取证）：8BitDo 右摇杆静止漂移落在 0.20~0.32，
        //   而旧判据 `sqrMagnitude > 0.04` 只等于 0.20 —— 于是每帧把手柄设成主输入；
        //   但瞄准要 `> StickDeadzone(0.32)` 才更新方向 ⇒ aimDirValid 永远是 false
        //   ⇒ 瞄准点退化成「玩家自己胸口」⇒ 准星贴在自己身上 + 朝向锁死正北
        //   + 子弹沿准星射线打进脚下地面（那一局 51 秒 0 杀）。
        //   ① 设备识别与瞄准**共用一个死区**，不再有两套门槛
        //   ② 手柄键只认「按下」边沿：按住不放的键不再持续抢设备
        //   ③ 鼠标/键盘动过就锁住 1.5 秒，漂移抢不回来（拔掉手柄 = 完全不会触发）
        bool padActive = rawStick.magnitude > PadSwitchMag || PadAnyDown();
        if (padActive && Time.unscaledTime >= keyboardStickyUntil) NoteGamepad();

        Vector3 mp = Input.mousePosition;
        bool mouseMoved = (mp - lastMouse).sqrMagnitude > 9f;
        bool typed = Input.inputString.Length > 0;
        if (mouseMoved || typed || Input.GetMouseButton(0) || Input.GetMouseButton(1))
        {
            NoteKeyboard();
            keyboardStickyUntil = Time.unscaledTime + StickyKeyboardSec;
        }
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
            // 【v0.2fb · G1】锥形吸附优先；锁到目标就用它的屏幕点
            assistTarget = aimDirValid ? FindAssistTarget(aimDir) : null;
            if (assistTarget != null)
            {
                aimScreen = AssistScreenPoint(assistTarget);
                aimWorld = AssistWorldPoint(assistTarget);   // 【v0.2fx】吸附直接给碰撞体中心
                aimWorldOk = true;
                if (assistName != assistTarget.name)
                {
                    assistName = assistTarget.name;
                    if (DebugAssist) Debug.Log("[手柄·吸附] 锁定 → " + assistTarget.name);
                }
            }
            else
            {
                if (assistName != "无")
                {
                    assistName = "无";
                    if (DebugAssist) Debug.Log("[手柄·吸附] 锥内无目标 → 射击走水平射线兜底");
                }
                // 【v0.2fx】自由瞄准：世界点 = 玩家前方 6 米的地面点（准星画的就是它）
                aimWorld = GamepadAimWorld(aimDir, aimDirValid);
                aimWorldOk = true;
                Camera aimCam = Camera.main;
                aimScreen = aimCam != null
                    ? (Vector2)aimCam.WorldToScreenPoint(aimWorld)
                    : new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
            }

            // 【v0.2fc】诊断：为什么吸不上，一局就能看出来
            if (DebugAssist && rawStick.sqrMagnitude > StickDeadzone * StickDeadzone
                && Time.unscaledTime >= diagNext)
            {
                diagNext = Time.unscaledTime + 1.5f;
                Debug.Log("[手柄·诊断] stick=(" + rawStick.x.ToString("F2") + "," + rawStick.y.ToString("F2")
                    + ") 敌数=" + EnemyHealth.All.Count
                    + " 锥内=" + diagCandidates
                    + " 锁定=" + (assistTarget != null ? assistTarget.name : "无")
                    + " 最近角=" + diagBestAngle.ToString("F1") + "°"
                    + " 距离=" + diagBestDist.ToString("F1") + "m");
            }
        }
        else
        {
            aimScreen = mp;
            aimWorldOk = false;   // 【v0.2fx】鼠标：朝向走 AimSolver 的射线命中点
        }

        // 5) 开火（默认鼠标左键 / 手柄 RB，键位来自 Bindings，改键后立刻生效）
        // 【2026-11-27】射击 = RT（轴 9，主）+ RB（兼容：轴名在不同驱动下可能失效，别把手柄玩死）
        fireHeld = ForceFireHeld || Bindings.Held(GameAction.Fire) || PadHeld(PadRB);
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
    /// <summary>【v0.2fc】准星距离（米）：玩家正前方这么远的地面点。
    ///   旧版用「玩家屏幕点 + 30% 屏宽」，1080p 下等于 **固定 4.05 米** ——
    ///   玩家和准星之间的敌人必然漏掉（鼎文实测），而且纵向还被 sinT 压了一次、
    ///   AimSolver 投回水平面时又除一次，方向最多偏 12°。
    ///   现在改成：先算世界方向 → 取前方 PadAimDistance 米的地面点 → 投成屏幕点。
    ///   AimSolver 那套「两点投水平面求差」会**原样还原**这个方向，零误差。</summary>
    public const float PadAimDistance = 6f;

    /// <summary>【v0.2fx】手柄自由瞄准的「世界点」（不再是屏幕点）。
    /// 返回玩家前方 PadAimDistance 米、脚底高度那个点 —— 准星画的就是它。
    /// 没推杆时返回玩家胸口高度（与脚下 XZ 相同），AimSolver 的 5cm 保护会保留上一次朝向。</summary>
    static Vector3 GamepadAimWorld(Vector2 dir, bool valid)
    {
        // 【v0.2fz·不返回自身】旧版没推杆时 return basePos + up*1.0f（自己胸口），
        //   调用方还把它标成「瞄准点有效」⇒ AimSolver 算出 d≈0 ⇒ 准星塌到自己身上。
        //   现在没推杆就用**上一次的瞄准方向**（初值 Vector2.up = 正前方），
        //   任何情况下都给一个离自己 PadAimDistance 米的合法世界点。
        Camera cam = Camera.main;
        Transform pl = PadPlayer();
        Vector3 basePos = pl != null ? pl.position : new Vector3(0f, 0f, 0f);
        Vector3 pivot = basePos + Vector3.forward * PadAimDistance;

        Vector3 fwd = cam != null ? cam.transform.forward : Vector3.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward; else fwd.Normalize();

        Vector3 right = cam != null ? cam.transform.right : Vector3.right;
        right.y = 0f;
        if (right.sqrMagnitude < 1e-6f) right = Vector3.right; else right.Normalize();

        Vector2 d2 = (valid && dir.sqrMagnitude > 1e-6f) ? dir : aimDir;
        if (d2.sqrMagnitude < 1e-6f) d2 = Vector2.up;
        d2.Normalize();

        Vector3 want = right * d2.x + fwd * d2.y;
        if (want.sqrMagnitude < 1e-6f) want = fwd;
        want.Normalize();

        Vector3 target = basePos + want * PadAimDistance;
        target.y = basePos.y;
        if ((target - basePos).sqrMagnitude < 0.25f) return pivot;   // 兜底：绝不等于自己
        return target;
    }

    /// <summary>【v0.2fz·只认按下】任意手柄键的「按下」边沿（不含按住）。
    ///   旧版用 PadAnyHeld：一个卡住的键会每帧把设备拽回手柄。</summary>
    static bool PadAnyDown()
    {
        for (int b = 0; b < 10; b++)
            if (PadDown(b)) return true;
        return false;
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
        // 【v0.2ga】切设备那一下把摇杆值打出来：漂移 vs 真推杆，一看日志就能分。
        Debug.Log("[INPUT] 设备切换 → 手柄 stick=(" + rawStick.x.ToString("F2") + "," + rawStick.y.ToString("F2")
                  + ") mag=" + rawStick.magnitude.ToString("F2")
                  + " 门槛=" + PadSwitchMag.ToString("F2"));
    }

    static void NoteKeyboard()
    {
        if (Device == InputDevice.KeyboardMouse) return;
        Device = InputDevice.KeyboardMouse;
        Debug.Log("[INPUT] 设备切换 → 键盘鼠标");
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

/// <summary>【v0.2fd】手柄上升沿驱动器：DefaultExecutionOrder(-900) 保证在所有 UI 面板之前跑，
/// 这样 padEdge 是「本帧」的，不会出现「按一次触发两次 / 晚一帧」。</summary>
[DefaultExecutionOrder(-900)]
public class PadTickRunner : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("PadTickRunner");
        DontDestroyOnLoad(go);
        go.AddComponent<PadTickRunner>();
    }

    void Update()
    {
        InputHub.Tick();

        // 【v0.2ff · 自测】GB_PADSIM=1 时，数字 7 = 强制发一张增益卡（验「手柄 A 确认」用）
        if (InputHub.PadSimActive && Input.GetKeyDown(KeyCode.Alpha7))
        {
            BuffRuntime.GrantOffer();
        }
    }
}
