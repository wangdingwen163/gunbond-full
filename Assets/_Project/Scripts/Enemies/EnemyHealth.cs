using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class EnemyHealth : MonoBehaviour
{
    public AudioClip Deaclip;
    public int starth = 100;
    private int baseHp;
    private Vector3 baseScale;
    public EnemyKind kind = EnemyKind.Bunny;
    public bool isClone;
    public bool frozen;
    private bool firstHitDone;
    private float splitTimer;
    private float splitDelay = -1f;
    private bool hasSplit;
    private AudioSource audioSource;
    private ParticleSystem enenrypar;
    private Animator enemyani;
    private CapsuleCollider enecollider;
    public bool isdead = false;
    private bool isth = false;

    [Header("Drop Settings")]
    public GameObject dropPrefab;          // ⭐ 死亡掉落实体
    public float dropHeightOffset = 0.2f;  // ⭐ 掉落物的 Y 偏移
    public GameObject dropPrefab1;
    public float dropHeightOffset1 = 0.2f;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        enenrypar = GetComponentInChildren<ParticleSystem>();
        enemyani = GetComponent<Animator>();
        enecollider = GetComponent<CapsuleCollider>();

        // 新增：空值判断，避免缺少组件导致空引用报错
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        if (enecollider == null) enecollider = gameObject.AddComponent<CapsuleCollider>();

        kind = BuffRuntime.DetectKind(gameObject);
        baseHp = starth;
        baseScale = transform.localScale;
    }

    private void Start()
    {
        if (!isClone)
            ApplyKindStats();
        else
            firstHitDone = false;
    }

    void ApplyKindStats()
    {
        var stats = BuffRuntime.Get(kind);
        starth = Mathf.Max(1, Mathf.RoundToInt(baseHp * stats.hpMul));
        transform.localScale = baseScale * stats.sizeMul;

        NavMeshAgent navAgent = GetComponent<NavMeshAgent>();
        if (navAgent != null)
        {
            navAgent.radius *= stats.sizeMul;
            navAgent.height *= stats.sizeMul;
        }
    }

    void Update()
    {
        if (isth)
        {
            transform.Translate(-transform.up * Time.deltaTime);
        }

        TickSplit();
    }

    void TickSplit()
    {
        if (isdead || isClone || hasSplit)
            return;

        var stats = BuffRuntime.Get(kind);
        if (stats.splitCount <= 0)
            return;

        if (splitDelay < 0f)
            splitDelay = UnityEngine.Random.Range(12, 16);

        splitTimer += Time.deltaTime;
        if (splitTimer >= splitDelay)
            DoSplit(stats.splitCount);
    }

    void DoSplit(int extraCopies)
    {
        if (hasSplit || isdead || extraCopies <= 0)
            return;

        hasSplit = true;
        isClone = true;

        starth = Mathf.Max(1, starth / 2);
        transform.localScale *= 0.5f;

        NavMeshAgent navAgent = GetComponent<NavMeshAgent>();
        if (navAgent != null)
        {
            navAgent.speed *= 1.25f;
            navAgent.radius *= 0.5f;
            navAgent.height *= 0.5f;
        }

        for (int i = 0; i < extraCopies; i++)
        {
            float ang = extraCopies == 1 ? 90f : (360f / extraCopies) * i;
            Vector3 pos = transform.position + Quaternion.Euler(0f, ang, 0f) * Vector3.forward * 1.4f;
            GameObject clone = Instantiate(gameObject, pos, transform.rotation);
            NavMeshAgent cloneNav = clone.GetComponent<NavMeshAgent>();
            if (cloneNav != null)
            {
                cloneNav.Warp(pos);
            }
        }
    }

    private float hitFxWindow = -999f;
    private int hitFxCount;

    public void takedamage(int amount, Vector3 hitpoint)
    {
        if (isdead == true)
            return;

        if (Time.time - hitFxWindow >= 1f)
        {
            hitFxWindow = Time.time;
            hitFxCount = 0;
        }
        if (hitFxCount < 2)
        {
            hitFxCount++;
            audioSource.Play();
            if (enenrypar != null)
            {
                enenrypar.transform.position = hitpoint;
                enenrypar.Play();
            }
        }

        if (!firstHitDone)
        {
            firstHitDone = true;
            float reduce = BuffRuntime.Get(kind).firstHitReduce;
            if (reduce > 0f)
                amount = Mathf.Max(1, Mathf.RoundToInt(amount * (1f - reduce)));
        }

        if (BuffRuntime.Player.freezeSlow > 0.001f)
            frozen = true;

        starth -= amount;
        if (starth <= 0)
            death();
    }

    private void death()
    {
        // 新增：防止重复触发死亡逻辑（避免多次范围伤害）
        if (isdead) return;
        isdead = true;

        var attack = GetComponent<EnemyAttack>();
        if (attack != null)
            attack.enabled = false;

        // 原有：掉落物逻辑（保留不变，仅优化dropPrefab1的注释）
        if (dropPrefab != null)
        {
            Vector3 dropPos = transform.position + Vector3.up * dropHeightOffset;
            Instantiate(dropPrefab, dropPos, Quaternion.identity);
        }
        if (dropPrefab1 != null)
        {
            Vector3 dropPos = transform.position + Vector3.up * dropHeightOffset1;
            GameObject drop = Instantiate(dropPrefab1, dropPos, Quaternion.identity);
            Destroy(drop, 1f); // ⭐ 1秒后消失
        }

        // 原有：计分与死亡状态逻辑（保留不变）
        ScoreBoard.scroes += 10;
        BuffRuntime.NotifyEnemyKilled();
        GameManager.NotifyKill();
        if (UnityEngine.Random.Range(0, 10) == 0)
            HeartPickup.Spawn(transform.position + Vector3.up * dropHeightOffset);

        enemyani.SetTrigger("DEA");
        var colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            colliders[i].enabled = false;

        // 新增：空值判断，避免缺少NavMeshAgent/Rigidbody报错
        NavMeshAgent navAgent = GetComponent<NavMeshAgent>();
        if (navAgent != null) navAgent.enabled = false;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        // 原有：死亡音效逻辑（保留不变）
        audioSource.clip = Deaclip;
        audioSource.Play();
    }

    public void StartSinking()
    {
        isth = true;
        Destroy(gameObject, 0.5f);
    }
}