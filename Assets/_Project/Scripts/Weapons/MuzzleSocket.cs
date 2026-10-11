using UnityEngine;

/// <summary>
/// 【P2.5-67b】把本物体每帧贴到「枪口空节点」上。
///
/// 【为什么需要】开火原点 / 枪口点光 / 枪口粒子都挂在 Player/GunBarrelEnd 上，
/// 而它属于 Player 的 prefab 实例 —— Unity 不允许把 prefab 子物体移出手骨，
/// 所以不用改层级，改成每帧跟随枪口空节点，效果等价且不动 prefab。
///
/// 【不碰什么】不改游戏数值；不写盘。
/// </summary>
[DisallowMultipleComponent]
public class MuzzleSocket : MonoBehaviour
{
    [Tooltip("枪口空节点（挂在枪本体上的子物体）")]
    public Transform socket;

    void LateUpdate()
    {
        if (socket == null) return;
        transform.SetPositionAndRotation(socket.position, socket.rotation);
    }
}
