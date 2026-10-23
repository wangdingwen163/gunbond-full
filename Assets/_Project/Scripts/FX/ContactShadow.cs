using UnityEngine;

/// <summary>
/// 【P4-9】接触阴影（blob shadow / contact shadow）。
///
/// 为什么需要：本作是 30° 固定俯视相机，方向光阴影是「斜着甩出去」的，
/// 角色脚下本身没有暗部 → 视觉上像在冰面上滑 / 漂浮。SSAO 后处理成本高、
/// 无头环境也没法验，所以用最老实的做法：脚下贴一张柔和径向渐变的黑片。
///
/// 特性
///  - 贴图在运行时程序化生成（64×64 径向 alpha），**不新增任何美术素材**；
///  - 阴影永远水平贴地（世界旋转 Euler(90,0,0)），不会跟着角色转身扭动；
///  - 悬空（被击退/登场跳落）时自动缩小 + 变淡，落地最实；
///  - 用 MaterialPropertyBlock 传 alpha，不产生材质实例（20+ 敌人也不吃 draw call 材质变体）。
///
/// 用法
///  - 动态角色：<c>ContactShadow.Attach(enemyGo)</c>（挂上去就自动跟随）
///  - 静态道具：在物体上加本组件、关掉 <c>followOwner</c>，位置在编辑器里摆好即可
/// </summary>
[DisallowMultipleComponent]
public class ContactShadow : MonoBehaviour
{
    /// <summary>场地地面顶面（地砖上表面）。全场是平的，用常量比射线更可靠。</summary>
    public const float DefaultGroundY = 0.272f;

    [Tooltip("阴影直径（米）。0 = 自动按宿主包围盒宽度推")]
    public float diameter = 0f;

    [Tooltip("不透明度（0~1）")]
    public float opacity = 0.50f;

    [Tooltip("离地超过这个高度就完全消失（米）")]
    public float fadeHeight = 3.0f;

    [Tooltip("是否跟随宿主（静态道具关掉，只生成一次）")]
    public bool followOwner = true;

    [Tooltip("地面高度（默认地砖顶面）")]
    public float groundY = DefaultGroundY;

    Transform owner;
    MeshRenderer mr;
    MaterialPropertyBlock mpb;
    bool ready;

    static Texture2D s_tex;
    static Shader s_shader;
    static Mesh s_quad;

    // ---------------------------------------------------------------- 对外

    /// <summary>给一个角色挂上接触阴影（已挂过就直接返回，幂等）。</summary>
    public static ContactShadow Attach(GameObject target, float diameter = 0f, float opacity = -1f)
    {
        if (target == null) return null;
        var exist = target.GetComponentInChildren<ContactShadow>(true);
        if (exist != null) return exist;

        var go = new GameObject("GB_ContactShadow");
        go.transform.SetParent(target.transform, false);
        var cs = go.AddComponent<ContactShadow>();
        cs.diameter = diameter;
        if (opacity >= 0f) cs.opacity = opacity;
        cs.Init(target.transform);
        return cs;
    }

    /// <summary>按宿主渲染包围盒估算直径（脚下一圈略大于身体宽度）。</summary>
    public static float GuessDiameter(GameObject go)
    {
        if (go == null) return 1.2f;
        bool first = true; Bounds b = default;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (r is LineRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        if (first) return 1.2f;
        float w = Mathf.Max(b.size.x, b.size.z);
        return Mathf.Clamp(w * 1.35f, 0.6f, 6f);
    }

    // ---------------------------------------------------------------- 生命周期

    void Init(Transform ownerT)
    {
        owner = ownerT;
        if (diameter <= 0.01f) diameter = GuessDiameter(ownerT.gameObject);
        Build();
    }

    void Awake()
    {
        if (ready) return;
        if (owner == null) owner = followOwner ? transform.parent : null;
        if (diameter <= 0.01f) diameter = GuessDiameter(owner != null ? owner.gameObject : gameObject);
        Build();
    }

    void Build()
    {
        if (ready) return;
        ready = true;

        // A/B 对照用：GUNBOND_NOSHADOW=1 时不生成阴影，便于同机位量出「阴影到底压暗了多少」
        if (System.Environment.GetEnvironmentVariable("GUNBOND_NOSHADOW") == "1")
        {
            if (mr == null) mr = GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = false;
            enabled = false;
            return;
        }

        if (s_shader == null)
        {
            s_shader = Resources.Load<Shader>("GUNBOND/GB_ContactShadow");
            if (s_shader == null) s_shader = Shader.Find("GUNBOND/ContactShadow");
            if (s_shader == null) s_shader = Shader.Find("Sprites/Default");
        }
        if (s_tex == null) s_tex = MakeRadialTexture(64);
        if (s_quad == null) s_quad = MakeQuad();

        if (GetComponent<MeshFilter>() == null) gameObject.AddComponent<MeshFilter>();
        mr = GetComponent<MeshRenderer>();
        if (mr == null) mr = gameObject.AddComponent<MeshRenderer>();

        GetComponent<MeshFilter>().sharedMesh = s_quad;
        var mat = new Material(s_shader) { name = "GB_ContactShadow(inst)" };
        mat.mainTexture = s_tex;
        mat.SetColor("_Color", new Color(0f, 0f, 0f, opacity));
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        mr.sortingOrder = -10;
        mpb = new MaterialPropertyBlock();

        if (!followOwner)
        {
            // 静态件：只摆一次，随后彻底停用（连 LateUpdate 都不跑）
            PlaceStatic();
            enabled = false;
        }
    }

    void LateUpdate()
    {
        if (!followOwner) return;
        if (owner == null) { Destroy(gameObject); return; }

        Vector3 wp = owner.position;
        float h = wp.y - groundY;
        float k = Mathf.Clamp01(1f - Mathf.Max(0f, h) / Mathf.Max(0.1f, fadeHeight));
        if (k <= 0.01f) { if (mr.enabled) mr.enabled = false; return; }
        if (!mr.enabled) mr.enabled = true;

        // 位置：只取 XZ，永远贴地
        transform.position = new Vector3(wp.x, groundY, wp.z);
        transform.rotation = Quaternion.identity;   // 网格本身已躺在 XZ 平面

        // 父级可能有缩放（敌人有 0.8~1.6 倍），这里把缩放反算回世界尺度
        Transform p = transform.parent;
        float pscale = 1f;
        if (p != null) pscale = Mathf.Max(0.0001f, Mathf.Abs(p.lossyScale.x));
        float s = diameter * Mathf.Lerp(1.06f, 0.72f, 1f - k) / pscale;
        transform.localScale = new Vector3(s, s, 1f);

        // 越高越淡
        float a = opacity * Mathf.Lerp(0.75f, 1f, k) * k;
        mpb.SetColor("_Color", new Color(0f, 0f, 0f, a));
        mr.SetPropertyBlock(mpb);
    }

    void PlaceStatic()
    {
        transform.rotation = Quaternion.identity;   // 网格本身已躺在 XZ 平面
        Vector3 p = transform.position;
        transform.position = new Vector3(p.x, groundY, p.z);
        Transform parent = transform.parent;
        float pscale = 1f;
        if (parent != null) pscale = Mathf.Max(0.0001f, Mathf.Abs(parent.lossyScale.x));
        float s = diameter / pscale;
        transform.localScale = new Vector3(s, s, 1f);
        mpb.SetColor("_Color", new Color(0f, 0f, 0f, opacity));
        mr.SetPropertyBlock(mpb);
    }

    // ---------------------------------------------------------------- 资源（全程序化）

    /// <summary>柔和径向 alpha：中心实、边缘 0，带一点点中心加强。</summary>
    static Texture2D MakeRadialTexture(int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false, true)
        {
            name = "GB_ContactShadowRadial",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };
        var px = new Color32[n * n];
        float c = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x - c) / c, dy = (y - c) / c;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                // 1 - r^2 更接近真实接触阴影的衰减（中心平、边缘软落）
                float a = Mathf.Clamp01(1f - r * r);
                a = Mathf.Pow(a, 1.6f);
                px[y * n + x] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(a) * 255f));
            }
        t.SetPixels32(px);
        t.Apply(false, true);
        return t;
    }

    /// <summary>1×1 单位的 XZ 平面（顶点在 y=0），不走 CreatePrimitive 以免带 Collider。</summary>
    static Mesh MakeQuad()
    {
        var m = new Mesh { name = "GB_ContactShadowQuad", hideFlags = HideFlags.DontSave };
        m.vertices = new[]
        {
            new Vector3(-0.5f, 0f, -0.5f),
            new Vector3( 0.5f, 0f, -0.5f),
            new Vector3( 0.5f, 0f,  0.5f),
            new Vector3(-0.5f, 0f,  0.5f),
        };
        m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
        m.RecalculateBounds();
        return m;
    }
}
