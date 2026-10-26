using UnityEngine;

/// <summary>【P4-2 · B6】精英标记：**只加三样** —— 血量、体型、掉落（倍率由 LevelDirector 写进
/// `EnemyHealth.eliteHpMul/eliteScaleMul/lootMul`），本组件负责视觉标记与计数。
///
/// 视觉为什么只加"头顶金环"：P4-9 已经把 `KindTint` / gloss 冻结了，改体色会破那一批验收；
/// 头顶环是纯新增几何，不与材质系统冲突。
/// </summary>
public class EnemyElite : MonoBehaviour
{
    public static int Spawned;

    GameObject ring;
    static Material sharedMat;

    static Material Mat()
    {
        if (sharedMat != null) return sharedMat;
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh != null) sharedMat = new Material(sh);
        if (sharedMat != null)
        {
            Color c = new Color(1f, 0.82f, 0.18f, 1f);   // 金
            if (sharedMat.HasProperty("_Color")) sharedMat.color = c;
            if (sharedMat.HasProperty("_TintColor")) sharedMat.SetColor("_TintColor", c);
        }
        return sharedMat;
    }

    void Start()
    {
        Spawned++;
        BuildRing();
        var hp = GetComponent<EnemyHealth>();
        Debug.Log("[ELITE] 出场 " + name + " hp=" + (hp != null ? hp.starth + "/" + hp.maxHp : "n/a")
            + " scale=" + transform.localScale.x.ToString("F2")
            + " loot×" + (hp != null ? hp.lootMul : 1));
    }

    void BuildRing()
    {
        ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "EliteGoldRing";
        Collider c0 = ring.GetComponent<Collider>();
        if (c0 != null) Destroy(c0);
        ring.transform.SetParent(transform, false);
        // 敌人 prefab 的根缩放不一定是 1（Golem 是 0.18）：环按"世界尺寸"反算，否则会缩到腰上
        float s = Mathf.Max(0.01f, transform.localScale.x);
        ring.transform.localPosition = new Vector3(0f, 2.05f / s, 0f);
        ring.transform.localScale = new Vector3(0.75f / s, 0.015f / s, 0.75f / s);
        Renderer r = ring.GetComponent<Renderer>();
        Material m = Mat();
        if (r != null)
        {
            if (m != null) r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
    }

    void OnDestroy()
    {
        if (ring != null) Destroy(ring);
    }
}
