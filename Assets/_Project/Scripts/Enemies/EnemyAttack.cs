using UnityEngine;

public class EnemyAttack : MonoBehaviour
{
    public int enedamage = 10;
    private float timer = 0;
    private GameObject player;
    private bool playerran = false;
    private Animator eneanim;
    private PlayerHealth myheal;
    private EnemyHealth selfHealth;
    private EnemyKind kind;

    [Header("Material Loss Settings")]
    // 【P2-C5c】★ 注意：**prefab 会覆盖这个值**。实机读到的其实是
    //   Zombunny 0 / ZomBear 1 / Hellephant 0（见 _Imported\Prefabs\Enemies\*.prefab）。
    //   所以之前“被咬一口扣 3”只是脚本默认值，**从未生效**（我上轮的经济分析把它算错了）。
    //   这里保持 1，与实机量级一致；真要改扣料请改 prefab 或在这里加运行时统一覆盖。
    public int materialLossPerAttack = 1;

    // 【P3-7 F】只偷到该下限为止 —— 保证「被围」不会把输出资源偷成死锁。
    //   （原来的脚本默认值 1 其实被 prefab 覆盖成 兔 0 / 中骷髅 1 / 象 0，
    //     这里加下限是为了将来任何 prefab 配置都不会造成锁死。）
    public int materialFloor = 10;

    private void Awake()
    {
        player = GameObject.FindGameObjectWithTag("Player");

        if (player != null)
            myheal = player.GetComponent<PlayerHealth>();

        eneanim = GetComponent<Animator>();
        if (eneanim == null) eneanim = GetComponentInChildren<Animator>(true);  // 【P2.5-②】Animator 已搬到模型根
        selfHealth = GetComponent<EnemyHealth>();

        kind = BuffRuntime.DetectKind(gameObject);
    }

    void Update()
    {
        if (myheal == null)
            return;

        if (selfHealth != null && selfHealth.isdead)
            return;

        timer += Time.deltaTime;
        if (!myheal.ispd && playerran && timer > 0.5f)
            atttak();

        if (myheal.ispd && eneanim != null)
            eneanim.SetTrigger("playerdie");
    }

    private void atttak()
    {
        timer = 0;

        if (selfHealth != null && selfHealth.isdead)
            return;
        if (selfHealth != null)
            kind = selfHealth.kind;
        else
            kind = BuffRuntime.DetectKind(gameObject);

        int damage = Mathf.Max(1, Mathf.RoundToInt(enedamage * BuffRuntime.Get(kind).dmgMul));
        myheal.takedamage(damage);

        decimal before = MaterialWallet.mat;
        decimal floorM = (decimal)Mathf.Max(0, materialFloor);
        if (MaterialWallet.mat > floorM)
        {
            MaterialWallet.mat -= materialLossPerAttack;
            if (MaterialWallet.mat < floorM)
                MaterialWallet.mat = floorM;
        }

        int lost = (int)System.Math.Round(before - MaterialWallet.mat);
        if (lost > 0)
            MaterialWallet.NotifyMaterialLoss(lost);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject == player)
            playerran = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.gameObject == player)
            playerran = false;
    }
}
