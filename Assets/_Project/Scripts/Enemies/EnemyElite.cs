using UnityEngine;

/// <summary>【P4-2 · B6】精英标记：**只加三样** —— 血量、体型、掉落（倍率由 LevelDirector 写进
/// `EnemyHealth.eliteHpMul/eliteScaleMul/lootMul`），本组件负责视觉标记与计数。
///
/// 视觉为什么只加"脚下金环"：P4-9 已经把 `KindTint` / gloss 冻结了，改体色会破那一批验收；
/// 脚下的纯新增几何不与材质系统冲突，而且俯视视角下比头顶盘更易读（2026-10-27 鼎文反馈头顶盘难看）。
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
        // 【2026-10-27】原先是一个 1.5m 宽的**实心圆盘**悬在头顶 2.05m，俯视就是"大椭圆色块"（鼎文指出的）。
        //   现在改成**脚下的真环**（外径 1.1m / 环宽 0.09m），贴地 0.04m。
        // 【2026-10-29 · v0.2ba】只给精英走贴花模式（B 方案：细线环 0.045m 宽 / 1.35 倍地板亮度 / 正常遮挡）
        ring = RingMesh.Spawn("EliteGoldRing", transform, Mat(), 0.55f, 0.89f, 0.02f, RingMesh.RingMode.Decal);
        if (ring != null) ring.AddComponent<TempVisual>();   // 【v0.2dd】标记：克隆时按组件清空
    }

    void OnDestroy()
    {
        if (ring != null) Destroy(ring);
    }
}
