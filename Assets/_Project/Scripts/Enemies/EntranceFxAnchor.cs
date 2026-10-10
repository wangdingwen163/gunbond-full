using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 【P2.5-43】常驻场件锚点：挂在一个空物体上，Play 时在脚下造出"地洞"或"雾眼"。
///
/// 为什么用运行时构建而不是烘焙进场景：程序化生成零素材依赖，且不会往场景里塞几十个静态物体。
/// 这些场件纯装饰 —— 不加 Collider、不加 NavMeshObstacle，绝不影响寻路与碰撞。
/// </summary>
public class EntranceFxAnchor : MonoBehaviour
{
    public enum Kind { Den = 0, FogEye = 1 }

    public Kind kind = Kind.Den;

    bool built;

    void Awake()
    {
        Build();
    }

    public void Build()
    {
        if (built) return;
        built = true;

        float y = GroundY(transform.position);
        if (kind == Kind.Den) EntranceFx.BuildDen(transform.position, y);
        else EntranceFx.BuildFogEye(transform.position, y);
    }

    /// <summary>
    /// 射线找脚下【可见地面】高度。
    /// ★ 坑：直接 Raycast 只会拿到最先命中的碰撞体 —— 本工程地板下方 y=0 还有一层大碰撞体，
    ///   于是地洞被埋到地板下面（不可见）。所以取所有命中的**最高点**，并用 NavMesh 高度兜底。
    /// </summary>
    static float GroundY(Vector3 p)
    {
        float best = float.MinValue;
        var hits = Physics.RaycastAll(new Vector3(p.x, p.y + 6f, p.z), Vector3.down, 20f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits) if (h.point.y > best) best = h.point.y;

        NavMeshHit nh;
        if (NavMesh.SamplePosition(new Vector3(p.x, p.y + 2f, p.z), out nh, 6f, NavMesh.AllAreas))
            best = Mathf.Max(best, nh.position.y + 0.08f);

        if (best < 0.05f) best = 0.20f;      // 全没打到 → 保守值
        return best;
    }
}
