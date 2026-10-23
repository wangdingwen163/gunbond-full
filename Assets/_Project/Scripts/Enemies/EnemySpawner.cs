using UnityEngine;

/// <summary>
/// 敌人出生器：每 spawnInterval 秒在 point 处生成一次 enemy 预制体。
///
/// 同一 GameObject 上可挂多份、各自独立计时（当前 enemymanager 上挂 3 份：
/// 兔 Zombunny 2s / 熊 ZomBear 5s / 象 Hellephant 10s）。
/// 实际间隔会被动态平衡系统的 spawnMul 缩放，下限 0.2s。
///
/// 合并自 P1 前的 man.cs / man1.cs / man2.cs（三份除类名和默认间隔外完全相同）。
/// </summary>
public class EnemySpawner : MonoBehaviour
{
    [Tooltip("要生成的敌人预制体")]
    public GameObject enemy;

    [Tooltip("【P2.5-⑨】外观变体（可选）。非空时每次出生在 enemy + variants 里随机挑一个；数值完全不变（同一 EnemyKind）")]
    public GameObject[] variants;

    [Tooltip("出生位置的参考物体")]
    public GameObject point;

    [Tooltip("基础出生间隔（秒）；实际间隔 = 本值 / spawnMul")]
    public float spawnInterval = 2f;

    [Tooltip("【P2.5-42】登场方式（不在场景里直接蹦出来）：None 直接出现 / Burst 破土 / Drop 跳落 / Mist 雾现")]
    public EntranceStyle entrance = EntranceStyle.None;

    private float elapsed = 0f;
    private EnemyKind kind;

    private void Start()
    {
        kind = BuffRuntime.DetectKind(enemy);
        Spawn();
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float interval = spawnInterval / Mathf.Max(0.2f, BuffRuntime.Get(kind).spawnMul);
        if (elapsed >= interval)
            Spawn();
    }

    private void Spawn()
    {
        elapsed = 0f;
        // 【P2.5-⑨】外观随机：enemy 是基准，variants 是纯外观变体（同 kind、同数值）
        GameObject pick = enemy;
        if (variants != null && variants.Length > 0)
        {
            int idx = Random.Range(0, variants.Length + 1);
            if (idx > 0) pick = variants[idx - 1];
        }
        var go = Instantiate(pick, point.transform.position, point.transform.rotation);
        // ❌ 【已暂时停用 2026-10-02】程序化生成的敌人外观观感不达标，
        //    改用「合法的专业资产包」后再开。代码保留，随时改回来：
        // ArtSwap.ApplyEnemy(go);
        if (go == null) return;

        // 【P4-9 第四刀】接触阴影已随第二刀一起撤掉；敌人基色暂缓：
        //   KayKit 骨架用的是 FBX 内嵌材质（顶点色/图集），实测 set _Color / _BaseColor 无效果，
        //   要上色必须换成本工程的 GunbondToon 材质（v.color × _Color），待定后只改这一行。

        // 【P2.5-42】登场：破土 / 跳落 / 雾现（登场期间不可被打、不会乱走）
        if (entrance != EntranceStyle.None)
        {
            var en = go.GetComponent<EnemyEntrance>();
            if (en == null) en = go.AddComponent<EnemyEntrance>();
            en.Begin(entrance);
        }
    }
}
