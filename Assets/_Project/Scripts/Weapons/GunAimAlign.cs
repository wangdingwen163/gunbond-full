using UnityEngine;

/// <summary>
/// 【P2.5-67】枪管永远对齐角色朝向（= 射击方向）。
///
/// 【为什么需要】枪挂在手骨上（位置跟手），但各个动画姿势会把枪管转偏：
///   Ranged_2H_Aiming 偏 31.8°、Running_HoldingRifle 偏 82.4°（横抱）。
/// 而子弹是从枪口沿「角色朝向」射出的，不校正就会「弹道和枪管对不上」。
///
/// 【做什么】每帧 LateUpdate 只改旋转：把本体的「枪管轴」旋到与角色前向平行。
/// 位置完全不动 —— 枪依旧挂在手骨上。
///
/// 【不碰什么】不改游戏逻辑数值；不动组件；不写盘。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(600)]
public class GunAimAlign : MonoBehaviour
{
    [Tooltip("枪管轴（本体局部轴）。KayKit 的 SpaceRanger_Rifle 是 +Y")]
    public Vector3 barrelLocal = Vector3.up;

    [Tooltip("朝向参考（一般是玩家根节点）。留空 = 自动用 transform.root")]
    public Transform aimRef;

    [Tooltip("俯仰跟随权重：1 = 枪管精确指向准星命中点，0 = 只跟水平（旧行为）")]
    public float pitchFollow = 1f;

    void LateUpdate()
    {
        AimSolver.EnsureSolved();
        Transform r = aimRef != null ? aimRef : transform.root;

        // 【v0.2f】枪管直接指向 AimSolver 的水平方向，而不是角色根节点的 forward。
        //   这样即使身体因为物理/动画晚一帧，枪也不晚 —— 枪口永远指向准星。
        // 【v0.2gc · 2026-11-20】枪管改为「精确指向准星命中点」，含俯仰。
        //   只有水平朝向时：弹道从枪口斜着飞向 6~30 米外的地面点，枪却平举着 ——
        //   看起来子弹不是从这把枪里出来的，这也是「准星的点不跟子弹走」的一半来源。
        //   HitPoint 就在准星射线上，所以枪口指向它 = 枪口朝准星。
        Vector3 fwd = Vector3.zero;
        if (AimSolver.HasSolution)
        {
            Vector3 toAim = AimSolver.HitPoint - transform.position;
            if (toAim.y < 0f) toAim.y *= Mathf.Clamp01(pitchFollow);
            if (toAim.sqrMagnitude > 0.04f) fwd = toAim.normalized;
        }
        if (fwd.sqrMagnitude < 1e-6f)
        {
            fwd = AimSolver.HasSolution ? AimSolver.HorizontalDir : (r != null ? r.forward : transform.forward);
            fwd.y = 0f;
        }
        if (fwd.sqrMagnitude < 1e-6f) return;
        fwd.Normalize();

        Vector3 worldBarrel = transform.TransformDirection(barrelLocal.normalized);
        if (worldBarrel.sqrMagnitude < 1e-6f) return;

        transform.rotation = Quaternion.FromToRotation(worldBarrel, fwd) * transform.rotation;
    }
}
