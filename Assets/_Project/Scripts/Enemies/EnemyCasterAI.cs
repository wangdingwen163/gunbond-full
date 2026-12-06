using UnityEngine;

/// <summary>【P4-2 · B3】术士：保持 9~12m，每 3.2s 抛一发**可躲的慢弹**。
///
/// 距离逻辑全在 `EnemyKeeperBase`（B3 抽出来的），这里只负责"蓄力 + 开火"。
/// 由 `EnemyRoleBehavior.Install()` 在 `EnemyHealth.Start()` 里挂上，
/// 并同时 `enabled=false` 掉 EnemyMovement / EnemyAttack（不走贴脸咬）。
/// </summary>
public class EnemyCasterAI : EnemyKeeperBase
{
    [Header("射击")]
    public float fireInterval = 3.2f;
    [Tooltip("进场后多久打出第一发。必须短：20 血的术士 0.8s 就被打死，首发太晚等于从没开过火。")]
    public float firstShotDelay = 1.0f;
    public float windup = 0.5f;     // 蓄力可见时长（可躲的前提）
    public float boltFlight = 0.9f;
    public int boltDamage = 8;
    public float boltRadius = 1.2f;
    /// <summary>【v0.2gg · 2026-11-20】提前量系数：1 = 完全预判（当前值）。
    ///   0.7 的旧值在数学上必然 miss：玩家 4.8m/s × flight 0.9s = 4.32m，
    ///   七成提前量只给 3.02m ⇒ 落点差 1.30m，比命中半径 1.2m 还大 10cm，
    ///   全速直线跑 100% 躲开（实测 25 发 1 中）。改成 1.0 后：
    ///   站着不动 / 直线跑 = 必中；**改方向仍能躲**（90° 转向的误差还有 4.3m）。</summary>
    public float leadFactor = 1.0f;

    Vector3 lastPos; float lastPosTime; bool lastPosSet;
    public float fireRange = 15f;   // 超出这个距离不浪费弹

    GameObject charge;
    float castT;
    int shots;
    bool closeLogged;

    static Material sharedMat;

    static Material Mat()
    {
        if (sharedMat != null) return sharedMat;
        Material baseMat = Resources.Load<Material>("M_Tracer");
        if (baseMat != null) sharedMat = new Material(baseMat);
        else
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) sh = Shader.Find("Unlit/Color");
            if (sh != null) sharedMat = new Material(sh);
        }
        if (sharedMat != null)
        {
            Color c = new Color(0.85f, 0.70f, 1f, 1f);
            if (sharedMat.HasProperty("_Color")) sharedMat.color = c;
            if (sharedMat.HasProperty("_TintColor")) sharedMat.SetColor("_TintColor", c);
        }
        return sharedMat;
    }

    protected override void OnAwake()
    {
        keepMin = 9f;
        keepMax = 12f;
        hardMin = 7f;
        BuildCharge();
        // 预充能：进场即"法术已备好"，firstShotDelay 秒后打出第一发
        castT = Mathf.Max(0f, fireInterval - Mathf.Max(0.2f, firstShotDelay));
    }

    /// <summary>蓄力球：只在 windup 那 0.5s 亮起来（这是"可躲"的唯一提示）。</summary>
    void BuildCharge()
    {
        charge = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        charge.name = "CasterCharge";
        Collider c0 = charge.GetComponent<Collider>();
        if (c0 != null) Destroy(c0);
        charge.transform.SetParent(transform, false);
        charge.transform.localPosition = new Vector3(0f, 1.15f, 0.35f);
        charge.transform.localScale = Vector3.one * 0.15f;

        Renderer r = charge.GetComponent<Renderer>();
        Material m = Mat();
        if (r != null)
        {
            if (m != null) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        charge.SetActive(false);
    }

    protected override void Tick(float dist)
    {
        if (dist < 6f && !closeLogged)
        {
            closeLogged = true;
            Debug.Log("[CASTER] 被贴近 dist=" + dist.ToString("F1") + "（设计下限 9m / 硬下限 7m）");
        }

        castT += Time.deltaTime;
        float chargeStart = fireInterval - windup;
        bool charging = castT >= chargeStart && !fallbackChase;

        if (charge != null)
        {
            if (charge.activeSelf != charging) charge.SetActive(charging);
            if (charging)
            {
                float k = Mathf.Clamp01((castT - chargeStart) / Mathf.Max(0.01f, windup));
                charge.transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 0.45f, k);
            }
        }

        if (castT >= fireInterval)
        {
            castT = 0f;
            if (dist <= fireRange && !fallbackChase) Fire(dist);
        }
    }

    [Header("守卫长·三连发（B6）")]
    public int burstCount = 1;
    public float burstGap = 0.25f;

    void Fire(float dist)
    {
        FireOne(dist);
        if (burstCount > 1) StartCoroutine(Burst(dist));
    }

    System.Collections.IEnumerator Burst(float dist)
    {
        for (int i = 1; i < burstCount; i++)
        {
            yield return new WaitForSeconds(burstGap);
            if (pl == null) yield break;
            FireOne(dist);
        }
    }

    void FireOne(float dist)
    {
        shots++;
        Vector3 from = transform.position + Vector3.up * 1.15f;

        // 【v0.2gg · 2026-11-20】提前量给满（leadFactor = 1.0）。
        //   历史：最初直接瞄发射瞬间位置 → 83 发 0 中；后来改七成提前量 → 实测 25 发 1 中，
        //   因为七成仍差 1.30m > 半径 1.2m。现在满提前量：
        //   站着不动 / 直线走会被打中，**改向 / 斜向仍能躲开**（保住 B2「可躲慢弹」的设计）。
        Vector3 to = PredictTarget(pl, boltFlight) + Vector3.up * 0.55f;
        EnemyBolt.Launch(from, to, boltDamage, boltRadius, boltFlight);
        Debug.Log("[CASTER] 射击 #" + shots + " dist=" + dist.ToString("F1")
            + " flight=" + boltFlight.ToString("F2") + "s dmg=" + boltDamage
            + " lead=" + leadFactor.ToString("F2"));
    }

    /// <summary>预判玩家 flight 秒后的位置（部分提前量）。</summary>
    Vector3 PredictTarget(Transform target, float flight)
    {
        if (target == null || leadFactor <= 0.01f) return target != null ? target.position : transform.position;
        Vector3 vel = Vector3.zero;
        // 用位移差分取速度：不依赖 Rigidbody 字段（角色是 MovePosition 驱动，rb.velocity 不可靠）
        if (lastPosSet)
        {
            float dt = Mathf.Max(0.0001f, Time.time - lastPosTime);
            vel = (target.position - lastPos) / dt;
        }
        lastPos = target.position;
        lastPosTime = Time.time;
        lastPosSet = true;

        Vector3 flat = new Vector3(vel.x, 0f, vel.z);
        if (flat.magnitude > 12f) flat = flat.normalized * 12f;   // 防击退/位移突波把预判拉飞
        Vector3 p = target.position + flat * flight * leadFactor;
        p.y = target.position.y;
        return p;
    }

    void OnDestroy()
    {
        if (charge != null) Destroy(charge);
    }
}
