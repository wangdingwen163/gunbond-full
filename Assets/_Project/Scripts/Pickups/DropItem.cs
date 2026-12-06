using UnityEngine;

public class DropItem : MonoBehaviour
{
    [Header("Pickup Settings")]
    public float attractDistance = 4f;   // ⭐ 玩家进入这个范围开始吸附
    public float vacuumSpeed = 8f;       // ⭐ 物品飞向玩家的速度
    public float heightFloat = 0.2f;     // ⭐ 吸附时的漂浮高度

    // 【D3】拾取半径 = 掉落物半径 + 玩家半径（0.9 在高速下太严）
    public float pickupRadius = 1.1f;
    // 【D4】吸附超过这么久就强制收取，防被墙/掩体卡住
    public float forceCollectSeconds = 1.5f;

    private Transform player;
    private Rigidbody rb;
    private bool isAttracting = false;
    private float attractT;              // 本次吸附已持续多久
    private Vector3 lastPlayerPos;       // 上一帧玩家位置，用来算当帧移速

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
        {
            player = p.transform;
            lastPlayerPos = player.position;
        }
    }

    void Update()
    {
        if (player == null) return;

        // 玩家进入吸附范围 -> 开始吸
        Vector3 pPos = player.position;
        float dist = Vector3.Distance(transform.position, pPos);

        if (!isAttracting && dist < attractDistance)
        {
            isAttracting = true;
            attractT = 0f;
            // 【D1】接管位移后必须交给 transform：
            //   isKinematic=false 时物理会和 MoveTowards 抢位置
            if (rb != null) rb.isKinematic = true;
        }

        if (!isAttracting) return;

        attractT += Time.deltaTime;

        // 【D2】Lerp 改 MoveTowards：一阶滤波追移动目标会稳定滞后 v/vacuumSpeed，
        //   玩家跑过 ~7m/s 就永远收不进来（实测 6.4m/s 时红心/材料被“拎着走”）。
        //   这里把玩家当帧速度一起加进去，稳态滞后归零。
        float playerSpeed = 0f;
        if (Time.deltaTime > 1e-5f)
            playerSpeed = Vector3.Distance(pPos, lastPlayerPos) / Time.deltaTime;
        lastPlayerPos = pPos;

        Vector3 targetPos = pPos + Vector3.up * heightFloat;
        float closeSpeed = Mathf.Max(0.5f, vacuumSpeed) + Mathf.Min(playerSpeed, 20f);
        transform.position = Vector3.MoveTowards(transform.position, targetPos, closeSpeed * Time.deltaTime);

        // 【D3】距离在移动之后才算（原来读的是移动前的旧 dist）
        float after = Vector3.Distance(transform.position, pPos);
        if (after <= pickupRadius)
        {
            Collect("到达玩家 " + after.ToString("F2") + "m", false);
            return;
        }

        // 【D4】兜底：被墙/掩体卡住也一定收得进来
        if (attractT >= forceCollectSeconds)
            Collect("超时兜底 " + attractT.ToString("F1") + "s 仍差 " + after.ToString("F2") + "m", true);
    }

    // ⭐ 拾取事件：你可以加回血、加金币等
    public int healAmount;

    /// <summary>【D4】统一收取入口。只打“慢到异常”与“强制”两种，避免日志刷屏。</summary>
    void Collect(string why, bool forced)
    {
        if (forced || attractT > 0.35f)
            Debug.Log((forced ? "[DROP] 强制收取 " : "[DROP] 收取 ")
                + name + " 原因=" + why + " 吸附耗时=" + attractT.ToString("F2") + "s");
        OnPickup();
    }

    void OnPickup()
    {
        if (healAmount > 0)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null)
            {
                var hp = p.GetComponent<PlayerHealth>();
                if (hp != null)
                    hp.HealPickup(healAmount);   // 【P3-14b】满血拾取翻倍（红心 5 -> 10）
            }
        }
        else
        {
            MaterialWallet.mat += 1;
            BuffRuntime.AddCollected(1);
        }
        // 【P2.5-80】拾取音（两条一直在库里、从没接过）
        SoundLibrary.PlayAt(healAmount > 0 ? "SFX_Pickup_Heart" : "SFX_Pickup_Material", transform.position, 1f);
        Destroy(gameObject);
    }
}
