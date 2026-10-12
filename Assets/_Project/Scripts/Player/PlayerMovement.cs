using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    public float speed = 4.8f;   // 【P3-11 · 小改】6.0 -> 4.8：比中档敌人(5.28)慢，风筝不再免费
    private Rigidbody rb;
    private Animator anim;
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
        float h = Input.GetAxisRaw("Horizontal");
        float v = Input.GetAxisRaw("Vertical");
        move(h, v);
        turn();
        Anima(h,v);
    }
    void move(float h, float v)
    {

        Vector3 movev3 = new Vector3(h, 0, v);
        float moveSpeed = speed * BuffRuntime.Player.speedMul;
        movev3 = movev3.normalized * moveSpeed * Time.deltaTime;
        Vector3 next = transform.position + movev3;
        // 【P2.5-11b】竞技场硬边界：即使被 20+ 只敌人（Agent 直接改 transform，绕过物理）挤压，
        // 也不允许离开 NavMesh 覆盖区 —— 否则敌人会把玩家顶穿墙，“透明的墙”复发。
        const float LIMIT = 38.6f;   // 【P2.5-39】墙内面在 39.5，收 0.9m 余量
        next.x = Mathf.Clamp(next.x, -LIMIT, LIMIT);
        next.z = Mathf.Clamp(next.z, -LIMIT, LIMIT);
        rb.MovePosition(next);
    }
    void turn()
    {
        Ray camray = Camera.main.ScreenPointToRay(Input.mousePosition);
        int floorlay = LayerMask.GetMask("floor");
        RaycastHit floorhit;
        bool istouch =  Physics.Raycast(camray,out floorhit,100,floorlay);
        if (istouch)
        {
            Vector3 v3 = floorhit.point - transform.position;
            v3.y = 0;
            Quaternion quaternion = Quaternion.LookRotation(v3);
            rb.MoveRotation(quaternion);
        }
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
