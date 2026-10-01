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
    public int materialLossPerAttack = 3;

    private void Awake()
    {
        player = GameObject.FindGameObjectWithTag("Player");

        if (player != null)
            myheal = player.GetComponent<PlayerHealth>();

        eneanim = GetComponent<Animator>();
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
        if (MaterialWallet.mat >= materialLossPerAttack)
            MaterialWallet.mat -= materialLossPerAttack;
        else
            MaterialWallet.mat = 0;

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
