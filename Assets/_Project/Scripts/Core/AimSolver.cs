using UnityEngine;

/// <summary>【v0.2f · 手感修复】唯一瞄准解算。
///
/// 【为什么】v0.2e 之后仍有 4 个现象：准星不跟手 / 转完还飘 / 贴墙不准 / 光与准星不共线。
///   根因不是某一个脚本写错，而是「四个人各算各的」：
///     * 身体用「鼠标射线打到的地面点」算 yaw（点会随相机移动而漂）
///     * 子弹从枪口起算（偏右 0.5m），贴墙时枪口射线先撞到另一面
///     * 枪用「角色前向」校正，角色晚一帧，枪就晚一帧
///     * 准星虽然贴鼠标，但没有人和它对齐
///
/// 【做法】每帧只算一次，身体 / 枪 / 子弹 / 准星全部读同一份结果：
///   鼠标屏幕点 -> 相机射线 -> 水平方向（yaw）+ 命中点（hitPoint）
///   * yaw 只取射线方向，不取「命中点 - 玩家」 —— 这样相机位置怎么缓动都不影响朝向
///   * 命中点用于子弹判定与落点火花
///
/// 【执行顺序】CameraFollow(100) -> AimSolver(200) -> PlayerMovement(300)
///   -> WeaponRuntime(400) -> CrosshairUI(500) -> GunAimAlign(LateUpdate 600)
/// </summary>
public static class AimSolver
{
    /// <summary>探针用：非空时覆盖 Input.mousePosition（无头 Play 没有真实鼠标）。</summary>
    public static Vector2? ScreenOverride;

    public static bool HasSolution { get; private set; }
    public static Vector2 ScreenPoint { get; private set; }
    public static Ray CameraRay { get; private set; }
    public static Vector3 HitPoint { get; private set; }
    public static Vector3 HorizontalDir { get; private set; }
    public static float Yaw { get; private set; }

    /// <summary>与射击一致的层：排除玩家 / UI / Ignore Raycast。</summary>
    public static int Mask
    {
        get { return ~LayerMask.GetMask("Player", "UI", "Ignore Raycast"); }
    }

    static int solvedFrame = -1;
    static bool loggedBoot;
    static Transform cachedPlayer;
    static Vector3 lastDir = Vector3.forward;

    /// <summary>消费者直接调用：同一帧只算一次。不依赖任何隐藏的 Runner。</summary>
    public static bool EnsureSolved()
    {
        if (solvedFrame != Time.frameCount) Solve();
        return HasSolution;
    }

    public static void Solve()
    {
        solvedFrame = Time.frameCount;
        Camera cam = Camera.main;
        if (cam == null) { HasSolution = false; return; }

        // 【v0.2de】手柄右摇杆由 InputHub 换算成等价的屏幕点，解算数学仍然只有这一份
        ScreenPoint = ScreenOverride.HasValue ? ScreenOverride.Value : InputHub.AimScreen;
        CameraRay = cam.ScreenPointToRay(ScreenPoint);

        // 【关键】相机是 orthographic（scene 实测 orthographic=1, size=6.75）。
        //   正交相机的 ScreenPointToRay **方向恒定**（都是相机 forward），只有 origin 随屏幕点变。
        //   所以不能再用 ray.direction 算 yaw（会恒为 0，角色永远朝前）。
        //   【v0.2fx】也不要再把屏幕点投到某个水平面 —— 那个做法对「目标高度 ≠ 投影面高度」
        //   会引入 (高度差 / tan俯角) 的水平位移（俯角 30° 时 1 米 = 1.732 米，左右最多偏 16.3°）。
        //   现在统一改成「玩家脚下 → 目标世界点」直算，见下方 AimDir。
        if (cachedPlayer == null)
        {
            GameObject pgo = GameObject.FindGameObjectWithTag("Player");
            if (pgo != null) cachedPlayer = pgo.transform;
        }
        // 【v0.2fx · 2026-11-19】朝向不再「把屏幕点投到某个水平面再相减」。
        //   实测偏差：相机俯角 30°、正交、准星点在地面（玩家脚底高度），
        //   而这里原来投的是「玩家头顶 +1.0 米」那个平面 ——
        //   1 米高度差 × 30° 俯角 = 水平位移 1/tan30° = 1.732 米，
        //   于是正前正后不偏、往左右推最多偏 16.3°（60° 方向实测 16.3°、正右 16.1°）。
        //   准星在自己该在的位置，身体和枪管却多转了 16° —— 这就是「准星方向有偏差」。
        //
        //   现在改成直接拿世界点算方向，一次投影都不做：
        //     · 手柄锁定吸附 → 敌人碰撞体中心（InputHub.AimWorldPoint）
        //     · 手柄自由瞄准 → 玩家前方 6 米的地面点（就是准星画的那个点）
        //     · 鼠标         → 相机射线真正打到的那个表面点（HitPoint）
        //   三种都零投影误差，与相机高度/俯角无关；以后改机位也不会再引入这种斜偏。
        Vector3 feet = cachedPlayer != null ? cachedPlayer.position : Vector3.zero;

        RaycastHit hit;
        bool hasHit = Physics.Raycast(CameraRay, out hit, 500f, Mask, QueryTriggerInteraction.Ignore);
        if (hasHit)
            HitPoint = hit.point;
        else
        {
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            float dist;
            HitPoint = ground.Raycast(CameraRay, out dist)
                ? CameraRay.GetPoint(dist)
                : CameraRay.GetPoint(200f);

            // 【v0.2gc · 2026-11-20】y=0 只是「逻辑碰撞面」，可见地板顶面在 y≈0.19。
            //   落在 y=0 的命中点在地板下面 19cm ⇒ 火花半埋、地面落点圈看不见，
            //   更糟的是「枪口→命中点」这条弹道会在 1.9 米处被地板裁掉
            //   （实机日志：[TRACECLIP] 被裁 in=ground dist=1.88m layer=floor，
            //    于是 [TRACE] 只有一个 11 像素的小段，玩家根本看不到子弹飞向准星）。
            //   修法：命中点往下 3 米打一条竖直射线，吸到该处真正的地板面。
            RaycastHit gh;
            if (Physics.Raycast(HitPoint + Vector3.up * 3f, Vector3.down, out gh, 6f, Mask, QueryTriggerInteraction.Ignore))
                HitPoint = gh.point;
        }

        Vector3 d;
        if (!AimDir(feet, out d))
        {
            d = cam.transform.forward;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) { HasSolution = false; return; }
            d.Normalize();
        }

        HorizontalDir = d;
        Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        HasSolution = true;

        if (!loggedBoot)
        {
            loggedBoot = true;
            Dbg.Log("[AIM] solver boot cam=" + cam.name + " screen=" + ScreenPoint.ToString("F0")
                + " yaw=" + Yaw.ToString("F1") + " hit=" + HitPoint.ToString("F2"));
        }

        SelfTestTick();
    }

    static bool SelfTestOn()
    {
        if (System.Environment.GetEnvironmentVariable("GUNBOND_AIMTEST") == "1") return true;
        string[] args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "-aimtest" || args[i] == "--aimtest") return true;
        try
        {
            // 最可靠：exe 同目录放一个 aimtest.flag（不依赖 env / 命令行被 Unity 过滤）
            if (System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "../aimtest.flag"))) return true;
        }
        catch { }
        return false;
    }

    /// <summary>【v0.2fx】朝向 = 玩家脚下 → 目标世界点，丢掉 Y。不做任何水平面投影。
    /// 目标点优先级：手柄给的世界点（InputHub.AimWorldPoint）&gt; HitPoint（射线命中点 / 地面兜底点）。
    /// 自测（ScreenOverride）时同样走 HitPoint，保证探针测的是玩家真正用的那条路径。</summary>
    static bool AimDir(Vector3 feet, out Vector3 dir)
    {
        dir = lastDir;

        Vector3 target = (!ScreenOverride.HasValue && InputHub.HasAimWorldPoint)
            ? InputHub.AimWorldPoint
            : HitPoint;

        Vector3 d = target - feet;
        d.y = 0f;
        if (d.sqrMagnitude < 0.0025f) return false;   // 准星压在玩家身上：保持上一次朝向

        dir = d.normalized;
        lastDir = dir;
        return true;
    }

    static float stT0 = -1f, stNext, stMin = 9999f, stMax = -9999f, stErr;

    /// <summary>【打包版自测】由 CrosshairUI 每帧调用；只在 GUNBOND_AIMTEST=1 时工作。
    /// 不依赖任何隐藏 Runner（IL2CPP 可能裁掉只被特性引用的类）。</summary>
    public static void SelfTestTick()
    {
        if (!SelfTestOn()) return;
        // 封面会把 Time.timeScale 冻成 0 ⇒ Time.time 不走，必须用 unscaledTime
        float now = Time.unscaledTime;
        if (stT0 < 0f) stT0 = now;
        if (now - stNext < 0.5f) return;
        stNext = now;

        float t = now;
        ScreenOverride = new Vector2(
            Screen.width * 0.5f + Mathf.Sin(t * 1.4f) * Screen.width * 0.30f,
            Screen.height * 0.5f + Mathf.Cos(t * 1.1f) * Screen.height * 0.20f);

        if (cachedPlayer == null || !HasSolution) return;

        float py = cachedPlayer.eulerAngles.y;
        float err = Mathf.Abs(Mathf.DeltaAngle(py, Yaw));
        stMin = Mathf.Min(stMin, Yaw);
        stMax = Mathf.Max(stMax, Yaw);
        stErr = Mathf.Max(stErr, err);

        Debug.Log("[AIMTEST] t=" + now.ToString("F1")
            + " sp=" + ScreenPoint.ToString("F0")
            + " yaw=" + Yaw.ToString("F1")
            + " playerYaw=" + py.ToString("F1")
            + " err=" + err.ToString("F1"));

        if (now - stT0 > 8f)
        {
            Debug.Log("[AIMTEST] DONE yawRange=" + (stMax - stMin).ToString("F1")
                + " maxErr=" + stErr.ToString("F1"));
            Application.Quit();
        }
    }
}

/// <summary>【探针专用】GB_H_AIM2=1 时，在玩家循环里扫一个正弦轨迹代替真实鼠标。
/// 只在环境变量存在时创建，Release 包里没有这条路径。</summary>
[DefaultExecutionOrder(150)]
public class AimProbeDriver : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_H_AIM2") != "1") return;
        if (Object.FindObjectOfType<AimProbeDriver>() != null) return;
        var go = new GameObject("AimProbeDriver");
        DontDestroyOnLoad(go);
        go.AddComponent<AimProbeDriver>();
    }

    void Update()
    {
        float t = Time.time;
        AimSolver.ScreenOverride = new Vector2(
            Screen.width * 0.5f + Mathf.Sin(t * 1.4f) * Screen.width * 0.30f,
            Screen.height * 0.5f + Mathf.Cos(t * 1.1f) * Screen.height * 0.20f);
    }
}
