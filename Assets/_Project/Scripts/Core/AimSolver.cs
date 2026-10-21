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

        ScreenPoint = ScreenOverride.HasValue ? ScreenOverride.Value : (Vector2)Input.mousePosition;
        CameraRay = cam.ScreenPointToRay(ScreenPoint);

        Vector3 d = CameraRay.direction;
        d.y = 0f;
        if (d.sqrMagnitude < 1e-6f) { HasSolution = false; return; }
        d.Normalize();

        HorizontalDir = d;
        Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;

        RaycastHit hit;
        if (Physics.Raycast(CameraRay, out hit, 500f, Mask, QueryTriggerInteraction.Ignore))
            HitPoint = hit.point;
        else
        {
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            float dist;
            HitPoint = ground.Raycast(CameraRay, out dist)
                ? CameraRay.GetPoint(dist)
                : CameraRay.GetPoint(200f);
        }

        HasSolution = true;

        if (!loggedBoot)
        {
            loggedBoot = true;
            Debug.Log("[AIM] solver boot cam=" + cam.name + " screen=" + ScreenPoint.ToString("F0")
                + " yaw=" + Yaw.ToString("F1") + " hit=" + HitPoint.ToString("F2"));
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
