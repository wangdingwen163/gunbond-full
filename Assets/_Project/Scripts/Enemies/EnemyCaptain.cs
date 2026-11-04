using UnityEngine;

/// <summary>【P4-2 · B6】守卫长：每关最后一波的压轴怪（不切 Boss 相位，跟小兵一起出）。
/// 三个变体共用本骨架，各只差 1 个机制，50% 血触发：
///   0 盾兵队长：移速 ×1.4，正面减伤 60% → 40%
///   1 术士长  ：抛弹改三连发，间隔 3.2s → 2.4s
///   2 巨像长  ：震荡前摇 1.2s → 0.85s，同时召 2 只 Minion
/// 视觉：头顶红环；阶段时环变亮金 + 打一行日志（不改体色，P4-9 冻结了 KindTint）。
/// </summary>
public class EnemyCaptain : MonoBehaviour
{
    public int variant;       // 0 shield / 1 caster / 2 golem
    public static int Spawned, Phased;

    bool phased;
    EnemyHealth hp;
    EnemyMovement mv;
    GameObject ring;
    Renderer ringR;
    static Material sharedMat;

    /// <summary>【v0.2cu】分裂出来的克隆体不是队长：不建脚下红环。
    ///   根因：DoSplit 只剥离 BehemothSlamRing/RunnerChargeRing，没剥 CaptainRing，
    ///   而且克隆体的 Start() 会再建一个 ⇒ 脚下两个红盘叠在一起 = 「光环 + 漏光」。</summary>
    public bool suppressRing;

    static Material Mat()
    {
        if (sharedMat != null) return sharedMat;
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh != null) sharedMat = new Material(sh);
        if (sharedMat != null)
        {
            Color c = new Color(0.95f, 0.22f, 0.18f, 1f);
            if (sharedMat.HasProperty("_Color")) sharedMat.color = c;
            if (sharedMat.HasProperty("_TintColor")) sharedMat.SetColor("_TintColor", c);
        }
        return sharedMat;
    }

    void Start()
    {
        Spawned++;
        hp = GetComponent<EnemyHealth>();
        mv = GetComponent<EnemyMovement>();
        BuildRing();
        Debug.Log("[CAPTAIN] 登场 变体=" + VariantName() + " hp=" + (hp != null ? hp.starth : 0)
            + " scale=" + transform.localScale.x.ToString("F2")
            + " ring=" + (ring != null ? "有" : "无") + (suppressRing ? "（已抑制）" : ""));
    }

    string VariantName()
    {
        return variant == 0 ? "盾兵队长" : variant == 1 ? "术士长" : "巨像长";
    }

    void Update()
    {
        if (phased || hp == null || hp.isdead) return;
        if (hp.HpRatio > 0.5f) return;
        phased = true;
        Phased++;
        ActivatePhase();
    }

    void ActivatePhase()
    {
        if (variant == 0)
        {
            if (mv != null) mv.roleSpeedMul = 1.4f;
            if (hp != null) hp.frontShieldReduction = 0.4f;
        }
        else if (variant == 1)
        {
            var c = GetComponent<EnemyCasterAI>();
            if (c != null) { c.fireInterval = 2.4f; c.burstCount = 3; }
        }
        else
        {
            var b = GetComponent<EnemyBehemothAI>();
            if (b != null) b.slamWindup = 0.85f;
            if (LevelDirector.instance != null)
                LevelDirector.instance.SpawnExtraMinions(transform.position, 2);
        }

        // 【2026-10-27】不再变金（避免"两种怪"的误解）：改成环加粗 + 轻微呼吸色，仍是红系
        if (ring != null)
        {
            ring.transform.localScale = new Vector3(ring.transform.localScale.x * 1.15f,
                ring.transform.localScale.y, ring.transform.localScale.z * 1.15f);
        }
        Debug.Log("[CAPTAIN] 阶段2 " + VariantName() + " hp=" + hp.starth + "/" + hp.maxHp
            + " 机制=" + (variant == 0 ? "移速×1.4/盾60→40" : variant == 1 ? "三连发/2.4s" : "前摇0.85s/召2只"));
    }

    void BuildRing()
    {
        // 【v0.2cu】克隆体不画队长环（见 suppressRing 注释）
        if (suppressRing) { if (ring != null) ring.SetActive(false); return; }
        // 【2026-10-27】同 EnemyElite：头顶 2.2m 宽的实心红盘 → 改成**脚下真环**（外径 1.7m / 环宽 0.15m）。
        //   颜色一直保持红色（不再 50% 血变金），避免玩家以为是两种怪。
        // 【2026-10-29】守卫长保持旧行为（不透明红环 + 正常遮挡）—— 鼎文没有要求改它
        ring = RingMesh.Spawn("CaptainRing", transform, Mat(), 0.85f, 0.82f, 0.03f, RingMesh.RingMode.Legacy);
        if (ring != null) ring.AddComponent<TempVisual>();   // 【v0.2dd】标记：克隆时按组件清空
        ringR = ring.GetComponent<Renderer>();
    }

    void OnDestroy()
    {
        if (ring != null) Destroy(ring);
    }
}
