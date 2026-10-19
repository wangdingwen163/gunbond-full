using UnityEngine;

public class DropItem : MonoBehaviour
{
    [Header("Pickup Settings")]
    public float attractDistance = 4f;   // ⭐ 玩家进入这个范围开始吸附
    public float vacuumSpeed = 8f;       // ⭐ 物品飞向玩家的速度
    public float heightFloat = 0.2f;     // ⭐ 吸附时的漂浮高度

    private Transform player;
    private Rigidbody rb;
    private bool isAttracting = false;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null)
            player = p.transform;
    }

    void Update()
    {
        if (player == null) return;

        // ⭐ 判断玩家是否进入吸附范围
        float dist = Vector3.Distance(transform.position, player.position);

        if (!isAttracting && dist < attractDistance)
        {
            isAttracting = true;

            // 吸附时关闭物理模拟（避免乱弹）
            if (rb != null)
                rb.isKinematic = false;
        }

        // ⭐ 正在吸附中
        if (isAttracting)
        {
            Vector3 targetPos = player.position + Vector3.up * heightFloat;

            transform.position = Vector3.Lerp(
                transform.position,
                targetPos,
                Time.deltaTime * vacuumSpeed
            );

            // ⭐ 到达玩家身上：触发拾取
            if (dist < 0.9f)
            {
                OnPickup();
            }
        }
    }

    // ⭐ 拾取事件：你可以加回血、加金币等
    public int healAmount;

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
