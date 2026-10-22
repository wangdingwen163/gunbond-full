// GUNBOND · 外观替换（只换视觉，不碰任何玩法组件）
//
// 目标：把教程素材的角色外观换成程序化生成的网格。
// 原则：**禁用原渲染器 + 挂上自己的网格**，绝不动 Animator / NavMeshAgent / Collider / 任何玩法脚本。
//      所以随时可以把 renderer.enabled 打回 true 就立刻还原。
//
// 资源通过 Resources 加载（生成时镜像到 Assets/Resources/GUNBOND/），不需要在 Inspector 里一个个拖引用。
using UnityEngine;

public static class ArtSwap
{
    /// <summary>
    /// 总开关。
    /// ⚠️ 2026-10-02 关闭：程序化生成的角色外观观感不达标（鼎文反馈"跟之前的没法比"）。
    /// 代码完整保留；购入合法专业资产包后重新接上，或改回 true 即可。
    /// </summary>
    public static bool Enabled = false;

    const string Res = "GUNBOND/";

    static Mesh MeshOf(string n)
    {
        var m = Resources.Load<Mesh>(Res + n);
        if (m == null) Debug.LogWarning("[ArtSwap] 找不到网格 " + Res + n + "（忘记镜像到 Resources 了？）");
        return m;
    }
    static Material MatOf(string n)
    {
        var m = Resources.Load<Material>(Res + n);
        if (m == null) Debug.LogWarning("[ArtSwap] 找不到材质 " + Res + n);
        return m;
    }

    static GameObject Attach(Transform parent, Mesh mesh, Material mat, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static void HideOrig(Transform t)
    {
        foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
    }

    /// <summary>玩家：换成睡帽小勇士（身体 + 枪分开，枪可单独后坐）</summary>
    public static void ApplyPlayer(GameObject player)
    {
        if (!Enabled) return;
        if (player == null) return;
        if (player.transform.Find("ART_Hero") != null) return;   // 幂等

        HideOrig(player.transform);

        var art = new GameObject("ART_Hero");
        art.transform.SetParent(player.transform, false);
        var body = Attach(art.transform, MeshOf("GUNBOND_Hero_Body"), MatOf("M_Hero"), "Body");
        var gun = Attach(art.transform, MeshOf("GUNBOND_Hero_Gun"), MatOf("M_Hero"), "Gun");
        GunFilter = gun != null ? gun.GetComponent<MeshFilter>() : null;
        ApplyGunMesh(PlayerPrefs.GetString("gb_last_gun", "AR"));

        var bob = art.AddComponent<ProceduralBob>();
        bob.Init(body.transform, gun.transform, 0.075f, 7.5f, 0.09f);
        Debug.Log("[ArtSwap] 玩家换装完成  Body=" + (body != null) + " Gun=" + (gun != null));
    }

    /// <summary>【R5 2026-10-22】换枪时把枪的网格换成对应的外形（融合枪沿用基础枪外形）。</summary>
    public static MeshFilter GunFilter;

    public static void ApplyGunMesh(string weaponId)
    {
        if (GunFilter == null || string.IsNullOrEmpty(weaponId)) return;
        PlayerPrefs.SetString("gb_last_gun", weaponId);
        string baseId = weaponId;
        int plus = baseId.IndexOf('+');
        if (plus > 0) baseId = baseId.Substring(0, plus);
        var m = Resources.Load<Mesh>("GUNBOND/GUNBOND_Gun_" + baseId);
        if (m == null) return;
        GunFilter.sharedMesh = m;
    }

    /// <summary>敌人：按预制体名字识别三种骨架，各换一种外观</summary>
    public static void ApplyEnemy(GameObject go)
    {
        if (!Enabled) return;
        if (go == null) return;
        if (go.transform.Find("ART_Bean") != null) return;       // 幂等

        string mesh = null, mat = null;
        string n = go.name;
        if (n.Contains("Zombunny")) { mesh = "GUNBOND_Bean_Dash"; mat = "M_Bean_Dash"; }
        else if (n.Contains("ZomBear")) { mesh = "GUNBOND_Bean_Tank"; mat = "M_Bean_Tank"; }
        else if (n.Contains("Hellephant")) { mesh = "GUNBOND_Bean_Spitter"; mat = "M_Bean_Spitter"; }
        else return;

        HideOrig(go.transform);

        var art = new GameObject("ART_Bean");
        art.transform.SetParent(go.transform, false);
        var meshAsset = MeshOf(mesh);
        Attach(art.transform, meshAsset, MatOf(mat), "Bean");
        Debug.Log("[ArtSwap] 敌人换装 " + go.name + " -> " + mesh
                  + (meshAsset != null ? "  (网格 OK)" : "  (⚠ 网格缺失！)"));

        var bob = art.AddComponent<ProceduralBob>();
        // 跳豆蹦得高、胖墩几乎不弹、喷吐者悬浮飘
        if (mesh.Contains("Dash")) bob.Init(null, null, 0.16f, 9f, 0.20f);
        else if (mesh.Contains("Tank")) bob.Init(null, null, 0.035f, 4.5f, 0.07f);
        else bob.Init(null, null, 0.09f, 3.0f, 0.06f);
    }
}

/// <summary>程序化弹跳/挤压（不需要骨骼动画）。挂在 ART_* 根上。</summary>
public class ProceduralBob : MonoBehaviour
{
    Transform body, gun;
    float amp, freq, squash, phase;
    Vector3 basePos, baseScale;
    float recoil;
    public bool hasGun;

    public void Init(Transform b, Transform g, float a, float f, float s)
    {
        body = b; gun = g; amp = a; freq = f; squash = s;
        hasGun = (g != null);
        phase = Random.value * 10f;
        basePos = transform.localPosition;
        baseScale = transform.localScale;
    }

    void Update()
    {
        float t = Time.time * freq + phase;
        float sn = Mathf.Sin(t);
        float bob = Mathf.Abs(sn) * amp;

        // 上下弹跳（保持 x/z）
        transform.localPosition = new Vector3(basePos.x, basePos.y + bob, basePos.z);
        // 挤压拉伸：落地压扁、起跳拉长
        float k = 1f - 0.12f * Mathf.Cos(t * 2f);
        transform.localScale = new Vector3(baseScale.x / Mathf.Pow(k, 0.5f),
                                           baseScale.y * k,
                                           baseScale.z / Mathf.Pow(k, 0.5f));

        // 枪后坐（如有）
        if (hasGun && gun != null)
        {
            recoil = Mathf.Max(0f, recoil - Time.deltaTime * 6f);
            gun.localPosition = -recoil * 0.16f * Vector3.forward;
        }
    }

    public void Kick() { recoil = 1f; }
}

/// <summary>挂在 Player 上，Start 时把外观换成新主角。不改任何玩法逻辑。</summary>
public class PlayerArtBootstrap : MonoBehaviour
{
    void Start() { ArtSwap.ApplyPlayer(gameObject); }
}
