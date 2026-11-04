using UnityEngine;

[DefaultExecutionOrder(300)]
public class PlayerMovement : MonoBehaviour
{
    public float speed = 4.8f;   // 【P3-11 · 小改】6.0 -> 4.8：比中档敌人(5.28)慢，风筝不再免费
    private Rigidbody rb;
    private Animator anim;

    // 【P4-2 · B5】击退：由巨像冲锋/震荡调用，短窗口内覆盖输入（仍吃 38.6 边界）
    private float knockT, knockDur, knockSpeed;
    private Vector3 knockDir;

    public void ApplyKnockback(Vector3 dir, float distance = 1.2f, float duration = 0.2f)
    {
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-4f) return;
        knockDir = dir.normalized;
        knockDur = Mathf.Max(0.05f, duration);
        knockT = knockDur;
        knockSpeed = distance / knockDur;
    }
    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        anim = GetComponent<Animator>();
        if (anim == null) anim = GetComponentInChildren<Animator>(true);  // 【P2.5-④】Animator 已搬到模型根
    }
    // 【P2.5-38】兜底：FixedUpdate 里的钳制管「我想去哪」，这里管「我实际在哪」。
    // 敌人 NavMeshAgent 直接写 transform、以及碰撞体去穿透，都可能在一个物理步里
    // 把玩家推出 39.4；LateUpdate 兜一次，保证任何一帧结束时玩家都在场内。
    // 每次越界都写进 <工程根>/escape_log.txt，供事后排查。
    private void LateUpdate()
    {
        const float LIMIT = 38.6f;   // 【P2.5-39】从 39.4 收到 38.6：留 0.9m 余量，撞墙也掉不进隐形墙里
        Vector3 p = transform.position;
        float cx = Mathf.Clamp(p.x, -LIMIT, LIMIT);
        float cz = Mathf.Clamp(p.z, -LIMIT, LIMIT);
        if (cx != p.x || cz != p.z)
        {
            var fixedPos = new Vector3(cx, p.y, cz);
            if (rb != null) rb.position = fixedPos; else transform.position = fixedPos;
            // 【P2.5-41】只在被推到「接近墙内面 39.5」时才取证（阈值 39.2）——
            // 否则玩家一碰到边界线（38.6）就刷屏，日志没法看。
            if (Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z)) > 39.2f) BreachLog(p, fixedPos);
        }
    }

    private static int breachCount = 0;
    private static void BreachLog(Vector3 from, Vector3 to)
    {
        breachCount++;
        if (breachCount > 300) return;
        // 【P2.5-83 · S6-1】越界取证只给「编辑器 / 开发版 build」——
        //   Release 包不该在玩家安装目录里写 escape_log.txt。
        if (!Application.isEditor && !Debug.isDebugBuild) return;
        try
        {
            string root = System.IO.Directory.GetParent(Application.dataPath).FullName;
            string line = System.DateTime.Now.ToString("HH:mm:ss.fff") + "  breach#" + breachCount +
                          "  from=(" + from.x.ToString("F2") + "," + from.z.ToString("F2") + ")" +
                          "  ->=(" + to.x.ToString("F2") + "," + to.z.ToString("F2") + ")\n";
            System.IO.File.AppendAllText(System.IO.Path.Combine(root, "escape_log.txt"), line);
        }
        catch { }
    }

    private void FixedUpdate()
    {
        // 【v0.2de】走 InputHub：键盘 WASD 与手柄左摇杆走同一条读取
        Vector2 mv = InputHub.Move;
        float h = mv.x;
        float v = mv.y;
        move(h, v);
        Anima(h,v);
    }

    // 【v0.2f · 手感修复】转向只读 AimSolver 的 yaw，不再自己打射线。
    //
    //   旧做法（v0.2e）是「鼠标射线打到地面的点 - 玩家位置」算朝向。问题是：
    //   相机在身后 0.2s 缓动追随，鼠标不动、相机在动 ⇒ 地面命中点一直在漂
    //   ⇒ 角色转完还在慢慢转（试玩反馈「停鼠标还飘」的直接来源）。
    //   现在 yaw = 相机射线方向的水平分量 —— 只跟屏幕点和相机旋转有关，
    //   相机位置怎么缓动都不影响，鼠标停住 = 朝向立刻停住。
    private void Update()
    {
        if (!AimSolver.EnsureSolved()) return;

        Quaternion q = Quaternion.Euler(0f, AimSolver.Yaw, 0f);
        transform.rotation = q;

        // 同步给物理体：Rigidbody 插值关着（场景实测 m_Interpolate=0），
        // 但物理体自己的 rotation 也要跟上，否则下一次物理步可能把 transform 写回旧角度。
        if (rb != null) rb.rotation = q;
    }
    void move(float h, float v)
    {

        Vector3 movev3 = new Vector3(h, 0, v);
        if (knockT > 0f)
        {
            knockT -= Time.deltaTime;
            movev3 = knockDir * knockSpeed * Time.deltaTime;   // 击退优先，输入让位
        }
        else
        {
            float moveSpeed = speed * BuffRuntime.Player.speedMul;
            movev3 = movev3.normalized * moveSpeed * Time.deltaTime;
        }
        Vector3 next = transform.position + movev3;
        // 【P2.5-11b】竞技场硬边界：即使被 20+ 只敌人（Agent 直接改 transform，绕过物理）挤压，
        // 也不允许离开 NavMesh 覆盖区 —— 否则敌人会把玩家顶穿墙，“透明的墙”复发。
        const float LIMIT = 38.6f;   // 【P2.5-39】墙内面在 39.5，收 0.9m 余量
        next.x = Mathf.Clamp(next.x, -LIMIT, LIMIT);
        next.z = Mathf.Clamp(next.z, -LIMIT, LIMIT);
        rb.MovePosition(next);
    }
     void Anima(float h, float v)
    {
        bool isw = false;
        if (h != 0|| v!=0)
        {
            isw = true;
            
        }
        if (anim != null) anim.SetBool("walk", isw);
    }
}
