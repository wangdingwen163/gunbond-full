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

    [Header("Frozen / 冰冻（P2-A3 2026-10-02）")]
    [Tooltip("冰冻持续时长上限（秒）。原实现是永久的，已修。")]
    public float frozenDuration = 3f;
    private float frozenUntil;

    [Header("Markers / 战局标记（P2-A2 2026-10-02）")]
    [Tooltip("被强化过的敌人红色标记强度（每层）")]
    public float buffMarkStrength = 0.25f;
    private Renderer[] markerRends;
    private MaterialPropertyBlock markerMpb;
    private Color markerColor = new Color(0f, 0f, 0f, 0f);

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

        RefreshTint();   // 【P2-A2】新刷出来的敌人也要带上"被强化"标记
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

    /// 【P2-A1 · 2026-10-02】场上已有的敌人也要吃到「生命强化」增量。
    /// 口径与 Start() 的 baseHp * stats.hpMul 一致：按增量乘，不重置。
    public void ScaleCurrentHp(float mul)
    {
        if (mul <= 0f || Mathf.Approximately(mul, 1f))
            return;
        starth = Mathf.Max(1, Mathf.RoundToInt(starth * mul));
    }

    /// 【P2-A1 · 2026-10-02】场上已有的敌人也要吃到「体积强化」增量。
    public void ScaleSize(float mul)
    {
        if (mul <= 0f || Mathf.Approximately(mul, 1f))
            return;
        transform.localScale *= mul;
        NavMeshAgent nav = GetComponent<NavMeshAgent>();
        if (nav != null)
        {
            nav.radius *= mul;
            nav.height *= mul;
        }
    }

    void Update()
    {
        if (isth)
        {
            transform.Translate(-transform.up * Time.deltaTime);
        }

        TickSplit();
        TickFrozen();
    }

    /// <summary>
    /// 【P2-A3 · 2026-10-02】冰冻改为「有时长上限」。
    /// 原实现：`if (freezeSlow > 0.001f) frozen = true;` —— 全文没有任何置回 false，
    /// 一旦被打中就永久减速（最高 −80%）且玩家看不出来。
    /// </summary>
    void TickFrozen()
    {
        if (!frozen)
            return;
        if (Time.time >= frozenUntil)
        {
            frozen = false;
            RefreshTint();
        }
    }

    void ApplyFrozen()
    {
        frozen = true;
        frozenUntil = Time.time + Mathf.Max(0.5f, frozenDuration);
        RefreshTint();
    }

    /// <summary>
    /// 【P2-A2 · 2026-10-02】统一染色（把「代价」变成战局里看得见的东西）：
    ///   * 冰冻中        -> 蓝（优先级最高，因为是即时状态）
    ///   * 该类被强化过  -> 越红越强（层数 × buffMarkStrength），兑现亮点三「敌人即风险标签」
    ///   * 都没有        -> 白（原色）
    /// 用 MaterialPropertyBlock，不改共享材质（因此多个同类敌人可各自不同色）。
    /// </summary>
    public void RefreshTint()
    {
        int layers = BuffRuntime.Get(kind).buffLayers;

        Color c;
        if (frozen)
            c = new Color(0.45f, 0.78f, 1f, 1f);
        else if (layers > 0)
            c = Color.Lerp(Color.white, new Color(1f, 0.25f, 0.15f), Mathf.Clamp01(layers * buffMarkStrength));
        else
            c = Color.white;

        if (c == markerColor)
            return;
        markerColor = c;

        if (markerRends == null)
            markerRends = GetComponentsInChildren<Renderer>(true);
        if (markerMpb == null)
            markerMpb = new MaterialPropertyBlock();

        for (int i = 0; i < markerRends.Length; i++)
        {
            Renderer r = markerRends[i];
            if (r == null)
                continue;
            r.GetPropertyBlock(markerMpb);
            markerMpb.SetColor("_Color", c);      // Standard
            markerMpb.SetColor("_BaseColor", c);  // URP/Lit
            r.SetPropertyBlock(markerMpb);
        }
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
            ApplyFrozen();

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