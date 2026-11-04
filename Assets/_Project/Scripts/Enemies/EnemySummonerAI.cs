using System.Collections.Generic;
using UnityEngine;

/// <summary>【P4-2 · B3】召唤者：保持 12~15m，每 9s 召 2 只小兵。
///
/// ★ 核心约束：**召唤不新增血量，只从本波预算里"提前拉人"**。
///   做法是 `LevelDirector.SummonMinions()` 从还没出场的队列里取兔桶小兵（10 血），
///   直接生成在召唤者脚边 —— 所以：
///     · 总只数不变（15/20/24/28/32/35/41…）
///     · 总血量不变（3340，P4-6 的供给曲线不受影响）
///     · 但**出场时序和位置被改写**：你放着它不管，它就把后面的怪提前倒在你脸上
///   这就是它作为"DPS 检查"的意义：不是加血，是提前。
///
/// 另一个必须：每只召唤者最多召 3 次（6 只）。否则一只活的召唤者能把整波掏空。
/// </summary>
public class EnemySummonerAI : EnemyKeeperBase
{
    [Header("召唤")]
    public float summonInterval = 9f;
    [Tooltip("进场后多久召第一次。20 血的召唤者 0.8s 就可能被打死，首发必须早。")]
    public float firstSummonDelay = 1.5f;
    public int summonPerTime = 2;
    public int maxSummons = 3;

    float castT;
    int summons;

    /// <summary>【P4-2 · B3 修】场上还"能召"的召唤者（活着且没召满）。
    ///   LevelDirector 用它决定预备池何时退回队列 —— 否则召唤者一死，扣住的那几只就永远出不来。</summary>
    static readonly List<EnemySummonerAI> live = new List<EnemySummonerAI>();

    public static int ActiveCount
    {
        get
        {
            int n = 0;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                EnemySummonerAI s = live[i];
                if (s == null) { live.RemoveAt(i); continue; }
                if (s.summons < s.maxSummons) n++;
            }
            return n;
        }
    }

    void OnEnable() { if (!live.Contains(this)) live.Add(this); }
    void OnDisable() { live.Remove(this); }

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
            Color c = new Color(0.45f, 1f, 0.62f, 1f);   // 绿：和术士的紫分开
            if (sharedMat.HasProperty("_Color")) sharedMat.color = c;
            if (sharedMat.HasProperty("_TintColor")) sharedMat.SetColor("_TintColor", c);
        }
        return sharedMat;
    }

    GameObject sigil;

    /// <summary>【v0.2cu】分裂克隆体不再亮脚下的绿色法阵（继承 + 自建会叠两层）。</summary>
    public bool suppressSigil;

    protected override void OnAwake()
    {
        keepMin = 12f;
        keepMax = 15f;
        hardMin = 9f;
        BuildSigil();
        // 预充能：进场 firstSummonDelay 秒后召第一次
        castT = Mathf.Max(0f, summonInterval - Mathf.Max(0.4f, firstSummonDelay));
    }

    /// <summary>脚下绿色法阵：召唤前 1.2s 亮起（给玩家"要出人了"的预警）。</summary>
    void BuildSigil()
    {
        if (suppressSigil) return;
        sigil = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        sigil.AddComponent<TempVisual>();   // 【v0.2dd】标记：克隆时按组件清空
        sigil.name = "SummonSigil";
        Collider c0 = sigil.GetComponent<Collider>();
        if (c0 != null) Destroy(c0);
        sigil.transform.SetParent(transform, false);
        sigil.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        sigil.transform.localScale = new Vector3(1.6f, 0.01f, 1.6f);

        Renderer r = sigil.GetComponent<Renderer>();
        Material m = Mat();
        if (r != null)
        {
            if (m != null) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        sigil.SetActive(false);
    }

    protected override void Tick(float dist)
    {
        if (suppressSigil)
        {
            if (sigil != null && sigil.activeSelf) sigil.SetActive(false);
            return;
        }

        if (summons >= maxSummons)
        {
            if (sigil != null && sigil.activeSelf) sigil.SetActive(false);
            return;
        }

        castT += Time.deltaTime;

        // ★ 就位才召：实测「持续距离判定」和「完全不加门」两种都会在 38~51m 外空召，
        //   玩家根本看不见 = 等于没发生。用 settled 闩锁（进过一次 12~15m 带）才对：
        //   小兵会出现在玩家视野里的"后排"，这才是设计想要的画面。
        if (!Settled)
        {
            if (sigil != null && sigil.activeSelf) sigil.SetActive(false);
            return;
        }

        float warn = summonInterval - 1.2f;
        bool warning = castT >= warn && !fallbackChase;
        if (sigil != null && sigil.activeSelf != warning) sigil.SetActive(warning);

        if (castT >= summonInterval)
        {
            castT = 0f;
            if (!fallbackChase) DoSummon();
        }
    }

    void DoSummon()
    {
        summons++;
        int got = 0;
        if (LevelDirector.instance != null)
            got = LevelDirector.instance.SummonMinions(summonPerTime, transform.position);

        if (got > 0)
            SoundLibrary.PlayAt("SFX_Explosion", transform.position, 0.35f);

        Debug.Log("[SUMMON] 第 " + summons + "/" + maxSummons + " 次：拉到 " + got
            + " 只（dist=" + Dist.ToString("F1") + "，队列剩 "
            + (LevelDirector.instance != null ? LevelDirector.instance.QueuedEnemies.ToString() : "?")
            + "，预备剩 "
            + (LevelDirector.instance != null ? LevelDirector.instance.SummonReserve.ToString() : "?") + "）");
    }

    void OnDestroy()
    {
        if (sigil != null) Destroy(sigil);
    }
}
