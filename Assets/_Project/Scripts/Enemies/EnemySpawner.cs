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

        // 【P4-9 第四刀】接触阴影已随第二刀一起撤掉。
        //   敌人基色实验（GUNBOND_ENEMYTINT=1 才生效）：把 KayKit 内嵌材质换成本工程 GUNBOND/ToonLit，
        //   这个 shader 的着色 = v.color × _Color，所以 _Color 能真正控色；换掉则敌人变成描边色块风格。
        ApplyBaseTint(go);

        // 【P2.5-42】登场：破土 / 跳落 / 雾现（登场期间不可被打、不会乱走）
        if (entrance != EntranceStyle.None)
        {
            var en = go.GetComponent<EnemyEntrance>();
            if (en == null) en = go.AddComponent<EnemyEntrance>();
            en.Begin(entrance);
        }
    }

    // 【P4-9 第四刀】按怪种换 toon 材质上基色（兔=米白 / 熊=深棕 / 象=灰蓝）
    // 【P4-9 第五刀】按怪种给角色上基色 —— 必须走 EnemyHealth.RefreshTint 的 MPB 通道，
    //   因为 RefreshTint 每次都会把 MPB 的 _Color 写一遍，改材质上的 _Color 会被完全盖掉（这就是"敌人永远纯白"的真因）。
    static readonly Color[] BaseTints =
    {
        new Color(0.45f, 0.42f, 0.37f),   // Fast 兔：暖灰
        new Color(0.26f, 0.22f, 0.17f),   // Tank 熊：深褐
        new Color(0.32f, 0.35f, 0.41f)    // Big  象：灰蓝
    };

    static void ApplyBaseTint(GameObject go)
    {
        string n = go.name ?? "";
        int role = n.Contains("Fast") ? 0 : n.Contains("Tank") ? 1 : n.Contains("Big") ? 2 : -1;
        if (role < 0) return;
        var eh = go.GetComponent<EnemyHealth>();
        if (eh == null) return;
        float scale = 1f;
        string s = System.Environment.GetEnvironmentVariable("GUNBOND_TINTSCALE");
        if (!string.IsNullOrEmpty(s)) float.TryParse(s, out scale);
        if (scale <= 0f) scale = 1f;
        Color c = BaseTints[role] * scale;
        c.a = 1f;
        eh.SetBaseTint(c);
    }

    static Material[] roleMats;
    static readonly Color[] RoleColors =
    {
        new Color(1.00f, 0.93f, 0.80f),   // 0 = Fast 兔：米白
        new Color(0.42f, 0.30f, 0.22f),   // 1 = Tank 熊：深棕
        new Color(0.50f, 0.56f, 0.66f)    // 2 = Big 象：灰蓝
    };

    static void ApplyRoleTint(GameObject go)
    {
        string n = go.name ?? "";
        int role = n.Contains("Fast") ? 0 : n.Contains("Tank") ? 1 : n.Contains("Big") ? 2 : -1;
        if (role < 0) return;

        if (roleMats == null) roleMats = new Material[3];
        if (roleMats[role] == null)
        {
            var sh = Shader.Find("GUNBOND/ToonLit");
            if (sh == null) return;
            var m = new Material(sh);
            m.name = "M_EnemyRole_" + role;
            m.SetColor("_Color", RoleColors[role]);
            m.SetFloat("_EmissionStrength", 0.2f);
            m.SetFloat("_RampSteps", 3f);
            m.SetFloat("_RampLow", 0.45f);
            m.SetFloat("_RimStrength", 0.25f);
            m.SetFloat("_OutlineWidth", 0.02f);
            roleMats[role] = m;
        }

        var rs = go.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rs.Length; i++)
            if (rs[i] != null) rs[i].sharedMaterial = roleMats[role];
    }
}
