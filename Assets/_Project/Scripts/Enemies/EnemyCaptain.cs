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
            + " scale=" + transform.localScale.x.ToString("F2"));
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

        if (ringR != null && Mat() != null)
            ringR.material.color = new Color(1f, 0.85f, 0.25f, 1f);   // 红 -> 亮金
        Debug.Log("[CAPTAIN] 阶段2 " + VariantName() + " hp=" + hp.starth + "/" + hp.maxHp
            + " 机制=" + (variant == 0 ? "移速×1.4/盾60→40" : variant == 1 ? "三连发/2.4s" : "前摇0.85s/召2只"));
    }

    void BuildRing()
    {
        ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "CaptainRing";
        Collider c0 = ring.GetComponent<Collider>();
        if (c0 != null) Destroy(c0);
        ring.transform.SetParent(transform, false);
        float s = Mathf.Max(0.01f, transform.localScale.x);
        ring.transform.localPosition = new Vector3(0f, 2.15f / s, 0f);
        ring.transform.localScale = new Vector3(1.1f / s, 0.02f / s, 1.1f / s);
        ringR = ring.GetComponent<Renderer>();
        Material m = Mat();
        if (ringR != null)
        {
            if (m != null) ringR.sharedMaterial = m;
            ringR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringR.receiveShadows = false;
        }
    }

    void OnDestroy()
    {
        if (ring != null) Destroy(ring);
    }
}
