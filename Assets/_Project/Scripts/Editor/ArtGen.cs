// GUNBOND · 程序化美术生成器
//
// 设计：不做"三个独立模型"，而是「3 个行为骨架 + 参数」
//   - 骨架甲 跳豆   快 / 瘦长 / 弹簧腿 / 单眼       → 替代原 Zombunny
//   - 骨架乙 胖墩   慢 / 宽扁 / 粗短腿 / 双眼       → 替代原 ZomBear
//   - 骨架丙 喷吐者 远程 / 高瘦 / 悬浮 / 发光触角   → 替代原 Hellephant
//   全部出自「梦魇」家族（豆型身体 + 夸张大眼 + 青蓝条纹 + 头顶尖刺 + 紫系）
//
// 顶点色约定：RGB = 部件主色，A = 自发光遮罩（0 不发光 / 1 全发光）
// 这样「一个网格 + 一个材质」就能表达整个角色，且天然支持后续按参数派生变体。
//
// 入口：
//   GUNBOND/① 生成美术资产        （编辑器菜单）
//   ArtGen.GenerateCLI            （batchmode -executeMethod）
//   ArtGen.PreviewCLI             （batchmode，生成 + 出实机渲染图）

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ArtGen
{
    const string GenDir   = "Assets/_Project/Art/Generated";
    const string MeshDir  = GenDir + "/Meshes";
    const string MatDir   = GenDir + "/Materials";
    const string PrefDir  = GenDir + "/Prefabs";
    const string ShaderName = "GUNBOND/ToonLit";
    const string PreviewOut = "E:/GUNBOND_Builds/_art_preview";

    // ============================================================ 调色板
    static readonly Color C_HERO_BODY  = new Color(0.965f, 0.965f, 0.980f);
    static readonly Color C_HERO_HAT   = new Color(1.000f, 1.000f, 1.000f);
    static readonly Color C_HERO_BAND  = new Color(0.941f, 0.596f, 0.690f);
    static readonly Color C_EYE_DARK   = new Color(0.110f, 0.102f, 0.133f);
    static readonly Color C_EYE_WHITE  = new Color(1.000f, 1.000f, 1.000f);
    static readonly Color C_GUN_A      = new Color(0.259f, 0.282f, 0.345f);
    static readonly Color C_GUN_B      = new Color(0.424f, 0.455f, 0.533f);
    static readonly Color C_GOLD       = new Color(1.000f, 0.808f, 0.329f);
    static readonly Color C_BEAN_A     = new Color(0.588f, 0.408f, 0.973f);
    static readonly Color C_BEAN_B     = new Color(0.439f, 0.267f, 0.776f);
    static readonly Color C_BEAN_FACE  = new Color(0.925f, 0.902f, 0.980f);
    static readonly Color C_STRIPE     = new Color(0.337f, 0.808f, 1.000f);
    static readonly Color C_ROCK       = new Color(0.404f, 0.373f, 0.451f);
    static readonly Color C_BRICK_R    = new Color(0.780f, 0.255f, 0.290f);
    static readonly Color C_BRICK_B    = new Color(0.235f, 0.400f, 0.580f);
    static readonly Color C_BRICK_O    = new Color(0.840f, 0.545f, 0.290f);
    static readonly Color C_BRICK_T    = new Color(0.200f, 0.545f, 0.510f);
    static readonly Color C_BRICK_Y    = new Color(0.820f, 0.690f, 0.320f);
    static readonly Color C_BRICK_P    = new Color(0.580f, 0.400f, 0.690f);
    // 地面改成中间调灰紫：白色主角才能从背景里跳出来（对齐概念图的「冷底 + 亮主体」）
    static readonly Color C_FLOOR      = new Color(0.470f, 0.455f, 0.545f);
    static readonly Color C_FLASH      = new Color(1.000f, 0.860f, 0.420f);
    static readonly Color C_SHOT       = new Color(0.450f, 0.950f, 1.000f);

    static Color Desat(Color c, float k)
    {
        float g = c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
        return Color.Lerp(c, new Color(g, g, g), k);
    }

    // ============================================================ 网格构建器
    class MB
    {
        public List<Vector3> v = new List<Vector3>();
        public List<int> t = new List<int>();
        public List<Color> c = new List<Color>();

        public void Add(Vector3[] verts, int[] tris, Color col, float glow, Matrix4x4? xf = null)
        {
            int baseIdx = v.Count;
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 p = xf.HasValue ? xf.Value.MultiplyPoint3x4(verts[i]) : verts[i];
                v.Add(p);
                c.Add(new Color(col.r, col.g, col.b, glow));
            }
            for (int i = 0; i < tris.Length; i++) t.Add(baseIdx + tris[i]);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.SetColors(c);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    static Matrix4x4 XF(Vector3 pos, Vector3 scale, Vector3 eulerDeg)
        => Matrix4x4.TRS(pos, Quaternion.Euler(eulerDeg), scale);

    // ---- 球 ----
    static void Sphere(MB mb, Vector3 pos, float r, Color col, float glow,
                       Vector3? scale = null, int seg = 20, int ring = 14)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        verts.Add(new Vector3(0, r, 0));
        for (int i = 1; i < ring; i++)
        {
            float phi = Mathf.PI * i / ring;
            for (int j = 0; j < seg; j++)
            {
                float th = 2f * Mathf.PI * j / seg;
                verts.Add(new Vector3(r * Mathf.Sin(phi) * Mathf.Cos(th), r * Mathf.Cos(phi), r * Mathf.Sin(phi) * Mathf.Sin(th)));
            }
        }
        verts.Add(new Vector3(0, -r, 0));
        int top = 0, bot = verts.Count - 1;
        for (int j = 0; j < seg; j++) tris.AddRange(new[] { top, 1 + (j + 1) % seg, 1 + j });
        for (int i = 0; i < ring - 2; i++)
        {
            int a = 1 + i * seg, b = 1 + (i + 1) * seg;
            for (int j = 0; j < seg; j++)
            {
                int j2 = (j + 1) % seg;
                tris.AddRange(new[] { a + j, b + j, b + j2, a + j, b + j2, a + j2 });
            }
        }
        int bs = 1 + (ring - 2) * seg;
        for (int j = 0; j < seg; j++) tris.AddRange(new[] { bot, bs + j, bs + (j + 1) % seg });

        // ⚠️ 统一绕序：Sphere 与 Tube 的绕序原本相反 → RecalculateNormals 算出朝内法线
        //    → 描边壳向内缩、反而盖住本体（表现：球体全黑）。翻转一次即可。
        for (int i = 0; i + 2 < tris.Count; i += 3)
        {
            int tmp = tris[i]; tris[i] = tris[i + 2]; tris[i + 2] = tmp;
        }
        mb.Add(verts.ToArray(), tris.ToArray(), col, glow, XF(pos, scale ?? Vector3.one, Vector3.zero));
    }

    // ---- 圆柱 / 圆锥 / 圆台（核心：接受任意变换矩阵） ----
    static void TubeX(MB mb, Matrix4x4 xf, float rBottom, float rTop, float h, Color col, float glow,
                      int seg = 18, bool capBottom = true, bool capTop = true)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int j = 0; j < seg; j++)
        {
            float th = 2f * Mathf.PI * j / seg;
            verts.Add(new Vector3(rBottom * Mathf.Cos(th), -h / 2f, rBottom * Mathf.Sin(th)));
        }
        for (int j = 0; j < seg; j++)
        {
            float th = 2f * Mathf.PI * j / seg;
            verts.Add(new Vector3(rTop * Mathf.Cos(th), h / 2f, rTop * Mathf.Sin(th)));
        }
        for (int j = 0; j < seg; j++)
        {
            int j2 = (j + 1) % seg;
            tris.AddRange(new[] { j, seg + j, seg + j2, j, seg + j2, j2 });
        }
        if (capBottom)
        {
            int cb = verts.Count; verts.Add(new Vector3(0, -h / 2f, 0));
            for (int j = 0; j < seg; j++) tris.AddRange(new[] { cb, j, (j + 1) % seg });
        }
        if (capTop)
        {
            int ct = verts.Count; verts.Add(new Vector3(0, h / 2f, 0));
            for (int j = 0; j < seg; j++) tris.AddRange(new[] { ct, seg + (j + 1) % seg, seg + j });
        }
        mb.Add(verts.ToArray(), tris.ToArray(), col, glow, xf);
    }

    static void Tube(MB mb, Vector3 pos, float rBottom, float rTop, float h, Color col, float glow,
                     Vector3? scale = null, Vector3 euler = default, int seg = 18, bool capBottom = true, bool capTop = true)
        => TubeX(mb, XF(pos, scale ?? Vector3.one, euler), rBottom, rTop, h, col, glow, seg, capBottom, capTop);

    // ---- 两点之间的圆棒：帽尖垂带 / 触角 / 长腿（R2 也会用到） ----
    static void Seg(MB mb, Vector3 a, Vector3 b, float r, Color col, float glow, int seg = 12)
    {
        Vector3 d = b - a; float len = d.magnitude;
        if (len < 1e-4f) return;
        var xf = Matrix4x4.TRS((a + b) * 0.5f, Quaternion.FromToRotation(Vector3.up, d / len), Vector3.one);
        TubeX(mb, xf, r, r, len, col, glow, seg);
    }

    // ---- 把一段子网格按矩阵并进主网格（用于「先造配件、再整体旋转摆位」） ----
    static void MergeInto(MB dst, MB src, Matrix4x4 xf)
    {
        int baseIdx = dst.v.Count;
        foreach (var p in src.v) dst.v.Add(xf.MultiplyPoint3x4(p));
        foreach (var c in src.c) dst.c.Add(c);
        foreach (var i in src.t) dst.t.Add(baseIdx + i);
    }

    static void Cone(MB mb, Vector3 pos, float r, float h, Color col, float glow, Vector3 euler = default)
        => Tube(mb, pos, r, 0.001f, h, col, glow, null, euler, 18, true, false);

    static void Cyl(MB mb, Vector3 pos, float r, float h, Color col, float glow, Vector3 euler = default, int seg = 18)
        => Tube(mb, pos, r, r, h, col, glow, null, euler, seg);

    // ---- 方盒 ----
    static void Box(MB mb, Vector3 pos, Vector3 size, Color col, float glow, Vector3 euler = default)
    {
        float x = size.x / 2f, y = size.y / 2f, z = size.z / 2f;
        var p = new Vector3[]
        {
            new Vector3(-x,-y,-z), new Vector3( x,-y,-z), new Vector3( x, y,-z), new Vector3(-x, y,-z),
            new Vector3(-x,-y, z), new Vector3( x,-y, z), new Vector3( x, y, z), new Vector3(-x, y, z),
        };
        var t = new int[]
        {
            0,2,1, 0,3,2,   4,5,6, 4,6,7,
            0,1,5, 0,5,4,   1,2,6, 1,6,5,
            2,3,7, 2,7,6,   3,0,4, 3,4,7,
        };
        mb.Add(p, t, col, glow, XF(pos, Vector3.one, euler));
    }

    // ============================================================ 主角：睡帽小勇士
    // 对齐概念图：米白身体与睡帽同色 + 暖色深棕枪 + 橙色配件 + 黑色豆眼
    //   —— 概念图里主角是【暖色】（米白/深棕/橙），世界是【冷紫】—— 这是「跳出来」的根源
    //
    // R1 三变体各测一条「可读性杠杆」：
    //   A 概念忠实 —— 帽与体同色，靠描边/明暗分离   （测：不靠分色行不行）
    //   B 帽子分色 —— 睡帽改珊瑚色                 （测：色相分离）
    //   C 剪影强化 —— 帽更高 / 绒球垂更远 / 枪更长 / 描边更粗（测：外轮廓占位）
    public struct HeroParams
    {
        public string name;
        public Color body, body2, hat, band, pom, gunA, gunB;
        public float hatR, hatH, hatTilt;   // 睡帽：底半径 / 高 / 前倾角
        public float pomR, pomLen;          // 绒球半径 / 帽尖垂落长度
        public float gunLen, gunR;          // 枪管长 / 粗
        public float outline;               // 描边宽
        public int   eyeStyle;              // 0 = 大眼+高光，1 = 概念图式黑豆眼
    }

    static readonly HeroParams HP_A = new HeroParams   // A · 概念图忠实
    {
        name = "GUNBOND_Hero",
        body  = new Color(0.965f, 0.949f, 0.902f),
        body2 = new Color(0.898f, 0.878f, 0.831f),
        hat   = new Color(0.945f, 0.929f, 0.878f),
        band  = new Color(0.882f, 0.851f, 0.788f),
        pom   = new Color(0.988f, 0.784f, 0.302f),
        gunA  = new Color(0.278f, 0.149f, 0.106f),
        gunB  = new Color(0.969f, 0.529f, 0.184f),
        hatR = 0.300f, hatH = 0.46f, hatTilt = -6f,
        pomR = 0.115f, pomLen = 0.32f,
        gunLen = 0.50f, gunR = 0.100f,
        outline = 0.030f, eyeStyle = 1,
    };

    static readonly HeroParams HP_B = new HeroParams   // B · 帽子分色（珊瑚）
    {
        name = "GUNBOND_Hero_B",
        body  = new Color(0.965f, 0.949f, 0.902f),
        body2 = new Color(0.898f, 0.878f, 0.831f),
        hat   = new Color(0.929f, 0.412f, 0.463f),
        band  = new Color(0.965f, 0.949f, 0.902f),
        pom   = new Color(0.988f, 0.831f, 0.373f),
        gunA  = new Color(0.278f, 0.149f, 0.106f),
        gunB  = new Color(0.969f, 0.529f, 0.184f),
        hatR = 0.300f, hatH = 0.46f, hatTilt = -6f,
        pomR = 0.115f, pomLen = 0.32f,
        gunLen = 0.50f, gunR = 0.100f,
        outline = 0.030f, eyeStyle = 1,
    };

    static readonly HeroParams HP_C = new HeroParams   // C · 剪影强化
    {
        name = "GUNBOND_Hero_C",
        body  = new Color(0.965f, 0.949f, 0.902f),
        body2 = new Color(0.898f, 0.878f, 0.831f),
        hat   = new Color(0.945f, 0.929f, 0.878f),
        band  = new Color(0.882f, 0.851f, 0.788f),
        pom   = new Color(0.988f, 0.784f, 0.302f),
        gunA  = new Color(0.251f, 0.133f, 0.094f),
        gunB  = new Color(0.980f, 0.545f, 0.180f),
        hatR = 0.345f, hatH = 0.68f, hatTilt = -10f,
        pomR = 0.155f, pomLen = 0.52f,
        gunLen = 0.66f, gunR = 0.118f,
        outline = 0.042f, eyeStyle = 1,
    };

    // 枪相对角色的固定摆位（R3 补修：整体前移到身体前方，彻底消除枪托与躯干穿模）
    const float GX = 0.36f;
    static Matrix4x4 GunXf() => Matrix4x4.TRS(new Vector3(GX, 0.70f, -0.38f),
                                              Quaternion.Euler(16f, -58f, 0f), Vector3.one);

    // 枪口位置（角色局部坐标）—— 用于放枪口火光
    static Vector3 MuzzleLocal(HeroParams p)
        => GunXf().MultiplyPoint3x4(new Vector3(0f, 0.10f, -0.34f - p.gunLen - 0.20f));

    // 枪管方向（角色局部坐标）—— 用于后坐位移
    static Vector3 BarrelLocal() => GunXf().MultiplyVector(new Vector3(0f, 0f, -1f)).normalized;

    // ---- 枪（单独一份；"武器融合"本来就要求枪是独立物体）----
    static void AddGunMB(MB mb, HeroParams p)
    {
        var gun = new MB();
        float L = p.gunLen, R = p.gunR;
        Box(gun, new Vector3(0f, 0f, -0.14f), new Vector3(0.26f, 0.26f, 0.50f), p.gunA, 0f);        // 机匣
        Box(gun, new Vector3(0f, -0.02f, 0.20f), new Vector3(0.21f, 0.25f, 0.30f), p.gunA, 0f);      // 枪托
        Box(gun, new Vector3(0f, -0.22f, -0.02f), new Vector3(0.14f, 0.32f, 0.18f), p.gunA, 0f,
            new Vector3(16f, 0f, 0f));                                                                // 握把
        Box(gun, new Vector3(0f, -0.13f, -0.16f), new Vector3(0.065f, 0.07f, 0.18f), p.gunA, 0f);     // 扳机护圈
        Seg(gun, new Vector3(0f, 0.10f, -0.34f), new Vector3(0f, 0.10f, -0.34f - L), R, p.gunA, 0f, 14); // 枪管
        Box(gun, new Vector3(0f, 0.12f + R, -0.34f - L * 0.72f),
            new Vector3(0.055f, 0.15f, 0.08f), p.gunA, 0f);                                          // 准星
        Cyl(gun, new Vector3(0f, 0.10f, -0.34f - L - 0.05f), R * 1.35f, 0.11f, p.gunB, 0.4f,
            new Vector3(90f, 0f, 0f), 14);                                                            // 枪口环
        Sphere(gun, new Vector3(0.03f, -0.13f, -0.20f), 0.125f, p.gunB, 0.3f,
               new Vector3(1f, 1f, 0.75f), 12, 9);                                                    // 橙色弹鼓
        Sphere(gun, new Vector3(0f, 0.10f, -0.34f - L - 0.13f), 0.085f, p.gunB, 1.0f, null, 12, 9);   // 枪口发光
        MergeInto(mb, gun, GunXf());
    }

    // ---- 身体（腿/躯干/头/睡帽/五官/手臂；不含枪）----
    static void AddBodyMB(MB mb, HeroParams p)
    {
        // ① 腿：两根短柱（R3 补修：加长 + 外移，1:1 下要读得出是“腿”而不是“底座”）
        for (int s = -1; s <= 1; s += 2)
            Cyl(mb, new Vector3(0.165f * s, 0.168f, 0f), 0.078f, 0.336f, p.body2, 0f, Vector3.zero, 12);
        // ② 躯干：蛋形（抬高 0.04 → 露出更多腿）
        Sphere(mb, new Vector3(0f, 0.605f, 0f), 0.285f, p.body, 0f, new Vector3(1f, 1.06f, 0.95f));
        // ③ 头：圆球，坐在躯干上
        Sphere(mb, new Vector3(0f, 1.125f, 0f), 0.235f, p.body, 0f, new Vector3(1f, 1.02f, 1f));
        // ④ 睡帽：帽檐只盖头顶约 30%，让头露出来
        const float hatBase = 1.230f;
        var hatRot = Quaternion.Euler(p.hatTilt, 0f, 0f);
        Vector3 hatC = new Vector3(0f, hatBase + p.hatH * 0.5f, 0f);
        Cone(mb, hatC, p.hatR, p.hatH, p.hat, 0f, new Vector3(p.hatTilt, 0f, 0f));
        Cyl(mb, new Vector3(0f, hatBase + 0.025f, 0f), p.hatR * 1.06f, 0.10f, p.band, 0.16f);
        // 帽尖 + 垂带 + 绒球（垂向左后，对齐概念图）
        Vector3 tip = hatC + hatRot * new Vector3(0f, p.hatH * 0.5f, 0f);
        Vector3 pom = tip + new Vector3(-p.pomLen * 0.80f, -p.pomLen * 0.30f, p.pomLen * 0.52f);
        Seg(mb, tip, pom, p.pomR * 0.34f, p.hat, 0f, 10);
        Sphere(mb, pom, p.pomR, p.pom, 0.30f, null, 14, 10);
        // ⑤ 五官（R3 补修：眼睛放大，1:1 下要看得见）
        for (int s = -1; s <= 1; s += 2)
        {
            if (p.eyeStyle == 1)
                Sphere(mb, new Vector3(0.100f * s, 1.142f, -0.198f), 0.063f, C_EYE_DARK, 0f,
                       new Vector3(1f, 1.30f, 0.7f), 14, 10);
            else
            {
                Sphere(mb, new Vector3(0.103f * s, 1.137f, -0.190f), 0.084f, C_EYE_WHITE, 0.55f, null, 14, 10);
                Sphere(mb, new Vector3(0.103f * s, 1.126f, -0.228f), 0.051f, C_EYE_DARK, 0f, null, 12, 9);
            }
        }
        // 腮红（在脸颊）
        for (int s = -1; s <= 1; s += 2)
            Sphere(mb, new Vector3(0.178f * s, 1.055f, -0.160f), 0.042f, C_HERO_BAND, 0.30f,
                   new Vector3(1f, 0.45f, 0.6f), 10, 8);
        // ⑥ 两条短手臂：从躯干两侧伸出，双手托在握把上
        var gunXf = GunXf();
        Vector3 hR = gunXf.MultiplyPoint3x4(new Vector3(0f, -0.21f, -0.02f));
        Vector3 hL = gunXf.MultiplyPoint3x4(new Vector3(0f, -0.26f, 0.02f));
        Seg(mb, new Vector3(0.245f, 0.725f, -0.05f), hR, 0.078f, p.body2, 0f, 10);
        Seg(mb, new Vector3(-0.245f, 0.725f, -0.05f), hL, 0.078f, p.body2, 0f, 10);
        Sphere(mb, hR, 0.092f, p.body2, 0f, null, 12, 9);
        Sphere(mb, hL, 0.086f, p.body2, 0f, null, 12, 9);
    }

    static Mesh BuildHero(HeroParams p)     => HeroMesh(p, true, true, p.name);
    static Mesh BuildHeroBody(HeroParams p) => HeroMesh(p, true, false, p.name + "_Body");
    static Mesh BuildHeroGun(HeroParams p)  => HeroMesh(p, false, true, p.name + "_Gun");

    static Mesh HeroMesh(HeroParams p, bool body, bool gun, string name)
    {
        var mb = new MB();
        if (body) AddBodyMB(mb, p);
        if (gun) AddGunMB(mb, p);
        return mb.ToMesh(name);
    }

    // ---- 小球（枪口火光 / 子弹 / 命中闪光）----
    static Mesh BuildBall(string name, float r, Color col, float glow)
    {
        var mb = new MB();
        Sphere(mb, Vector3.zero, r, col, glow, null, 14, 10);
        return mb.ToMesh(name);
    }

    // ============================================================ 敌人：梦魇家族（参数化）
    public struct BeanParams
    {
        public string name;
        public float bodyR, bodyH, bodyZ;      // 体型
        public float squash;                    // 瘦长<1 / 宽扁>1  —— 注意这是 Y 向压扁率
        public int   legs;                      // 0=悬浮 1=弹簧腿 2=粗短腿
        public int   horns;                     // 1=单尖刺 2=双角 3=发光触角
        public int   eyes;                      // 1 / 2
        public Color bodyA, bodyB, stripe;
        public float stripeGlow, hornGlow;
        public bool  rockSkin;                  // 岩石纹（卫士）
    }

    static readonly BeanParams P_DASH = new BeanParams   // 甲 · 快（品红）
    {
        name = "GUNBOND_Bean_Dash", bodyR = 0.30f, bodyH = 0f, bodyZ = 0.34f, squash = 0.88f,
        legs = 1, horns = 1, eyes = 1,
        bodyA = new Color(0.929f, 0.286f, 0.600f), bodyB = new Color(0.745f, 0.180f, 0.451f),
        stripe = new Color(1.000f, 0.847f, 0.353f), stripeGlow = 0.7f, hornGlow = 0.9f, rockSkin = false,
    };
    static readonly BeanParams P_TANK = new BeanParams   // 乙 · 坦（深紫）
    {
        name = "GUNBOND_Bean_Tank", bodyR = 0.40f, bodyH = 0f, bodyZ = 0.30f, squash = 1.34f,
        legs = 2, horns = 2, eyes = 2,
        bodyA = new Color(0.435f, 0.302f, 0.729f), bodyB = new Color(0.294f, 0.176f, 0.541f),
        stripe = new Color(0.400f, 0.859f, 1.000f), stripeGlow = 0.45f, hornGlow = 0.6f, rockSkin = true,
    };
    static readonly BeanParams P_SPIT = new BeanParams   // 丙 · 远程（青绿）
    {
        name = "GUNBOND_Bean_Spitter", bodyR = 0.38f, bodyH = 0f, bodyZ = 0.50f, squash = 1.00f,
        legs = 0, horns = 3, eyes = 2,
        bodyA = new Color(0.165f, 0.702f, 0.639f), bodyB = new Color(0.098f, 0.522f, 0.478f),
        stripe = new Color(0.400f, 0.941f, 1.000f), stripeGlow = 0.9f, hornGlow = 1.0f, rockSkin = false,
    };

    static Mesh BuildBean(BeanParams p)
    {
        var mb = new MB();
        float r = p.bodyR, z = p.bodyZ;
        // 身体（胶囊 = 球 + 压扁）
        Sphere(mb, new Vector3(0, z, 0), r, p.bodyA, 0f, new Vector3(1f, p.squash, 1f), 20, 14);
        // 岩石纹：几块凸起
        if (p.rockSkin)
        {
            var rng = new System.Random(7);
            for (int i = 0; i < 7; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                float e = ((float)rng.NextDouble() - 0.5f) * 1.2f;
                var dir = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e));
                Sphere(mb, new Vector3(0, z, 0) + dir * (r * 0.92f), r * 0.26f, C_ROCK, 0f, null, 8, 6);
            }
        }
        // 青蓝条纹（两道环）
        foreach (float zz in new[] { z - 0.10f, z + 0.13f })
            Cyl(mb, new Vector3(0, zz, 0), r * 1.012f, 0.045f, p.stripe, p.stripeGlow);
        // 脸部浅色地盘（内收，不做凸块）
        Sphere(mb, new Vector3(0, z + 0.02f, -r * 0.22f), r * 0.78f, C_BEAN_FACE, 0f,
               new Vector3(0.84f, 0.5f, 0.88f), 14, 10);
        // ---------- 🾠 眼睛（R2：放大，1:1 下要看得见）----------
        if (p.eyes == 1)
        {
            Sphere(mb, new Vector3(0, z + 0.07f, -r * 0.84f), r * 0.62f, C_EYE_WHITE, 0.75f, null, 16, 12);
            Sphere(mb, new Vector3(0, z + 0.06f, -r * 1.04f), r * 0.37f, C_EYE_DARK, 0f, null, 14, 10);
            Sphere(mb, new Vector3(-r * 0.13f, z + 0.17f, -r * 1.14f), r * 0.13f, Color.white, 1f, null, 8, 6);
        }
        else
        {
            for (int s = -1; s <= 1; s += 2)
            {
                Sphere(mb, new Vector3(r * 0.50f * s, z + 0.07f, -r * 0.72f), r * 0.55f, C_EYE_WHITE, 0.75f, null, 14, 10);
                Sphere(mb, new Vector3(r * 0.50f * s, z + 0.06f, -r * 0.94f), r * 0.33f, C_EYE_DARK, 0f, null, 12, 9);
                Sphere(mb, new Vector3(r * 0.50f * s - r * 0.12f, z + 0.16f, -r * 1.02f), r * 0.12f, Color.white, 1f, null, 8, 6);
            }
        }
        // ---------- 📢 头顶 / 专属剪影件（R2：三种完全不同的轮廓语言）----------
        float bh = r * p.squash;   // 身体半高
        switch (p.horns)
        {
            case 1: // 甲·跳豆：头顶单尖刺 + 左右横向长刺 + 后刺（R2b：刺加粗）
                Cone(mb, new Vector3(0, z + bh * 0.95f, 0), r * 0.32f, r * 0.72f, p.stripe, p.hornGlow);
                for (int s = -1; s <= 1; s += 2)
                    Cone(mb, new Vector3(r * 1.26f * s, z + r * 0.10f, 0f), r * 0.30f, r * 0.98f, p.stripe, p.hornGlow,
                         new Vector3(0f, 0f, -90f * s));
                Cone(mb, new Vector3(0f, z + r * 0.12f, r * 1.18f), r * 0.27f, r * 0.80f, p.stripe, p.hornGlow,
                     new Vector3(90f, 0f, 0f));
                break;
            case 2: // 乙·胖墩：两只外倾角 + 左右方形护甲板
                for (int s = -1; s <= 1; s += 2)
                {
                    Cone(mb, new Vector3(r * 0.46f * s, z + bh * 0.84f, 0f), r * 0.25f, r * 0.66f, C_ROCK, p.hornGlow,
                         new Vector3(0f, 0f, -22f * s));
                    Box(mb, new Vector3(r * 1.12f * s, z - r * 0.08f, 0f),
                        new Vector3(r * 0.30f, r * 0.98f, r * 1.20f), C_ROCK, 0f,
                        new Vector3(0f, 0f, 13f * s));
                }
                break;
            case 3: // 丙·喷吐者：发光触角（R2b：加粗 + 顶球加大，纯黑剪影里不能变成一根头发丝）
                Cyl(mb, new Vector3(0, z + bh * 0.95f + 0.14f, 0), r * 0.16f, 0.30f, p.stripe, p.hornGlow);
                Sphere(mb, new Vector3(0, z + bh * 0.95f + 0.33f, 0), r * 0.30f, p.stripe, 1.0f, null, 16, 12);
                break;
        }
        // ---------- 🦵 支撑结构（R2：三种完全不同的「底座」）----------
        if (p.legs == 1)
        {
            // 甲·弹簧腿：带膝盖折角，两段式
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 hip = new Vector3(r * 0.50f * s, z - bh * 0.50f, 0.02f);
                Vector3 knee = new Vector3(r * 0.86f * s, z * 0.52f, 0.12f);
                Vector3 foot = new Vector3(r * 0.74f * s, 0.035f, -0.04f);
                Seg(mb, hip, knee, r * 0.14f, p.bodyB, 0f, 10);
                Seg(mb, knee, foot, r * 0.11f, p.bodyB, 0f, 10);
                Sphere(mb, foot, r * 0.16f, p.bodyB, 0f, new Vector3(1f, 0.7f, 1.2f), 10, 8);
            }
        }
        else if (p.legs == 2)
        {
            // 乙·粗短腿：柱状 + 扁脚
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 hip = new Vector3(r * 0.54f * s, z - bh * 0.42f, 0f);
                Vector3 foot = new Vector3(r * 0.62f * s, 0.045f, 0f);
                Seg(mb, hip, foot, r * 0.21f, p.bodyB, 0f, 10);
                Sphere(mb, foot, r * 0.23f, p.bodyB, 0f, new Vector3(1f, 0.62f, 1.15f), 10, 8);
            }
        }
        else
        {
            // 丙·悬浮：三根垂到地面的长触须（R2b：加粗，剪影里要看得见）
            for (int k = 0; k < 3; k++)
            {
                float a = (k * 120f + 30f) * Mathf.Deg2Rad;
                Vector3 top = new Vector3(Mathf.Cos(a) * r * 0.60f, z - bh * 0.70f, Mathf.Sin(a) * r * 0.60f);
                Vector3 bot = new Vector3(Mathf.Cos(a) * r * 1.15f, 0.02f, Mathf.Sin(a) * r * 1.15f);
                Seg(mb, top, bot, r * 0.22f, p.bodyB, 0f, 8);
                Sphere(mb, bot, r * 0.20f, p.stripe, 0.85f, null, 10, 8);
            }
            Cyl(mb, new Vector3(0, z - bh * 0.92f, 0), r * 0.50f, 0.06f, p.stripe, 0.9f);
        }
        return mb.ToMesh(p.name);
    }

    // ============================================================ 场景道具
    // withProps = false 时只出纯色地板（干净判读）；desat > 0 把地面/道具往灰里拉（降背景对比）
    static Mesh BuildGround(int nx, int ny, float tile, int seed, bool withProps, float desat = 0f)
    {
        var mb = new MB();
        Color floorC = desat > 0f ? Desat(C_FLOOR * 0.66f, desat) : C_FLOOR;
        Box(mb, new Vector3(0, -0.06f, 0), new Vector3(nx * tile, 0.12f, ny * tile), floorC, 0f);
        if (withProps)
        {
            var rng = new System.Random(seed);
            var palette = new[] { C_BRICK_R, C_BRICK_B, C_BRICK_O, C_BRICK_T, C_BRICK_Y, C_BRICK_P };
            var used = new HashSet<int>();
            for (int n = 0; n < 70; n++)
            {
                int i = rng.Next(nx), j = rng.Next(ny);
                int key = i * 1000 + j;
                if (!used.Add(key)) continue;
                float cx = (i - (nx - 1) / 2f) * tile;
                float cz = (j - (ny - 1) / 2f) * tile;
                if (Mathf.Abs(cx) < 2.4f && Mathf.Abs(cz) < 2.4f) continue;
                bool outer = Mathf.Abs(cx) > 6.5f || Mathf.Abs(cz) > 5.5f;
                float h = outer ? 1.1f : 0.18f;
                Color pc = palette[rng.Next(palette.Length)];
                if (desat > 0f) pc = Desat(pc * 0.60f, desat);
                Box(mb, new Vector3(cx, h / 2f, cz), new Vector3(tile * 0.94f, h, tile * 0.94f), pc, 0f);
            }
        }
        string nm = withProps ? (desat > 0f ? "GUNBOND_Ground_Calm" : "GUNBOND_Ground")
                              : "GUNBOND_Ground_Plain";
        return mb.ToMesh(nm);
    }

    // ============================================================ 材质
    static Material MakeEmissiveMat(string name, float strength)
    {
        var sh = Shader.Find(ShaderName);
        if (sh == null) throw new Exception("找不到着色器 " + ShaderName);
        var m = new Material(sh) { name = name };
        m.SetColor("_Color", Color.white);
        m.SetFloat("_RampSteps", 1f);
        m.SetFloat("_RampLow", 1.25f);
        m.SetFloat("_RampHigh", 1.25f);
        m.SetColor("_EmissionColor", new Color(1.90f, 1.90f, 1.90f, 1f));
        m.SetFloat("_EmissionStrength", strength);
        m.SetColor("_RimColor", Color.white);
        m.SetFloat("_RimStrength", 0f);
        m.SetFloat("_OutlineWidth", 0f);
        return m;
    }

    static Material MakeToonMat(string name, bool heroStyle, float outlineWidth = -1f)
    {
        var sh = Shader.Find(ShaderName);
        if (sh == null) throw new Exception("找不到着色器 " + ShaderName);
        var m = new Material(sh) { name = name };
        m.SetColor("_Color", Color.white);
        m.SetFloat("_RampSteps", 3f);
        m.SetFloat("_RampLow", heroStyle ? 0.50f : 0.40f);
        m.SetFloat("_RampHigh", 1.0f);
        m.SetColor("_EmissionColor", new Color(1.55f, 1.55f, 1.60f, 1f));
        m.SetFloat("_EmissionStrength", heroStyle ? 1.4f : 1.8f);
        m.SetColor("_RimColor", heroStyle ? new Color(0.72f, 0.88f, 1f, 1f) : new Color(0.85f, 0.75f, 1f, 1f));
        m.SetFloat("_RimPower", 3.0f);
        m.SetFloat("_RimStrength", heroStyle ? 0.30f : 0.42f);
        m.SetColor("_OutlineColor", new Color(0.035f, 0.028f, 0.085f, 1f));
        m.SetFloat("_OutlineWidth", outlineWidth > 0f ? outlineWidth : (heroStyle ? 0.028f : 0.030f));
        return m;
    }

    static Material MakePlainMat(string name, Color col)
    {
        var sh = Shader.Find(ShaderName);
        var m = new Material(sh) { name = name };
        m.SetColor("_Color", col);
        m.SetFloat("_RampSteps", 2f);
        m.SetFloat("_RampLow", 0.72f);
        m.SetFloat("_RampHigh", 1.0f);
        m.SetColor("_EmissionColor", new Color(1.2f, 1.2f, 1.3f, 1f));
        m.SetFloat("_EmissionStrength", 0f);
        m.SetColor("_RimColor", new Color(0.60f, 0.66f, 1f, 1f));
        m.SetFloat("_RimStrength", 0.10f);
        m.SetFloat("_OutlineWidth", 0.010f);
        m.SetColor("_OutlineColor", new Color(0.06f, 0.05f, 0.10f, 1f));
        return m;
    }

    // ============================================================ 保存
    static void EnsureDirs()
    {
        foreach (var d in new[] { GenDir, MeshDir, MatDir, PrefDir })
        {
            if (!AssetDatabase.IsValidFolder(d))
            {
                var parent = Path.GetDirectoryName(d).Replace('\\', '/');
                var leaf = Path.GetFileName(d);
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }
    }

    const string ResDir = "Assets/Resources/GUNBOND";

    // 把运行时需要的网格/材质镜像到 Resources（ArtSwap 通过 Resources.Load 取，免去 Inspector 接线）
    static void MirrorResources()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(ResDir))
            AssetDatabase.CreateFolder("Assets/Resources", "GUNBOND");

        var files = new[]{
            "Meshes/GUNBOND_Hero_Body.asset", "Meshes/GUNBOND_Hero_Gun.asset",
            "Meshes/GUNBOND_Bean_Dash.asset", "Meshes/GUNBOND_Bean_Tank.asset", "Meshes/GUNBOND_Bean_Spitter.asset",
            "Materials/M_Hero.mat", "Materials/M_Bean_Dash.mat", "Materials/M_Bean_Tank.mat", "Materials/M_Bean_Spitter.mat" };
        foreach (var f in files)
        {
            string src = GenDir + "/" + f;
            string dst = ResDir + "/" + System.IO.Path.GetFileName(f);
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(dst) != null)
                AssetDatabase.DeleteAsset(dst);
            if (!AssetDatabase.CopyAsset(src, dst))
                Debug.LogWarning("[ArtGen] 镜像失败: " + src);
        }
        Debug.Log("[ArtGen] 已镜像到 " + ResDir);
    }

    // ==================== 【R5 2026-10-22】5 把基础枪的外形 ====================
    //   背景：原来 5 把枪共用 GUNBOND_Hero_Gun 一个网格 → 卡片上没法画「枪的样子」。
    //   做法：沿用同一套 MB 工具（顶点色 + 同一材质），只改枪管长/粗 + 几个特征件，
    //         保证五把“看得出是一家人”，但轮廓能一眼分开。
    public static readonly string[] GunIds = { "AR", "SR", "GL", "FT", "SG" };

    static void AddGunVariantMB(MB mb, HeroParams p, string id)
    {
        var gun = new MB();
        Color A = p.gunA, B = p.gunB;

        // 共用底子：机匣 / 枪托 / 握把 / 扳机护圈
        Box(gun, new Vector3(0f, 0f, -0.14f), new Vector3(0.26f, 0.26f, 0.50f), A, 0f);
        Box(gun, new Vector3(0f, -0.02f, 0.20f), new Vector3(0.21f, 0.25f, 0.30f), A, 0f);
        Box(gun, new Vector3(0f, -0.22f, -0.02f), new Vector3(0.14f, 0.32f, 0.18f), A, 0f, new Vector3(16f, 0f, 0f));
        Box(gun, new Vector3(0f, -0.13f, -0.16f), new Vector3(0.065f, 0.07f, 0.18f), A, 0f);

        switch (id)
        {
            case "SR":   // 狙击：长细管 + 镇筒 + 两脚架
                {
                    float L = 1.05f, R = 0.050f;
                    Seg(gun, new Vector3(0f, 0.10f, -0.34f), new Vector3(0f, 0.10f, -0.34f - L), R, A, 0f, 14);
                    Cyl(gun, new Vector3(0f, 0.25f, -0.30f), 0.058f, 0.46f, B, 0.15f, new Vector3(90f, 0f, 0f), 14);
                    Box(gun, new Vector3(0f, 0.17f, -0.34f), new Vector3(0.08f, 0.12f, 0.12f), A, 0f);
                    Seg(gun, new Vector3(0f, 0.02f, -0.70f), new Vector3(0f, -0.26f, -0.58f), 0.02f, A, 0f, 8);
                    Seg(gun, new Vector3(0f, 0.02f, -0.70f), new Vector3(0f, -0.26f, -0.82f), 0.02f, A, 0f, 8);
                }
                break;
            case "GL":   // 榴弹：粗管 + 大孔 + 侧弹鼓
                {
                    float L = 0.58f, R = 0.130f;
                    Seg(gun, new Vector3(0f, 0.10f, -0.34f), new Vector3(0f, 0.10f, -0.34f - L), R, A, 0f, 14);
                    Cyl(gun, new Vector3(0f, 0.10f, -0.34f - L - 0.05f), R * 1.45f, 0.13f, B, 0.05f, new Vector3(90f, 0f, 0f), 14);
                    Sphere(gun, new Vector3(0.04f, -0.19f, -0.22f), 0.150f, B, 0.05f, new Vector3(1f, 1f, 0.85f), 12, 9);
                }
                break;
            case "FT":   // 喷火：短管 + 喷嘴 + 两侧燃料罐
                {
                    float L = 0.44f, R = 0.100f;
                    Seg(gun, new Vector3(0f, 0.10f, -0.34f), new Vector3(0f, 0.10f, -0.34f - L), R, A, 0f, 14);
                    Cyl(gun, new Vector3(0f, 0.10f, -0.34f - L - 0.10f), R * 0.7f, 0.22f, B, 0.35f, new Vector3(90f, 0f, 0f), 14);
                    for (int s = -1; s <= 1; s += 2)
                        Cyl(gun, new Vector3(0.15f * s, -0.02f, 0.06f), 0.085f, 0.40f, B, 0.15f, new Vector3(0f, 0f, 90f), 12);
                }
                break;
            case "SG":   // 霰弹：双管 + 前护木
                {
                    float L = 0.62f, R = 0.065f;
                    for (int s = -1; s <= 1; s += 2)
                        Seg(gun, new Vector3(0.075f * s, 0.10f, -0.34f), new Vector3(0.075f * s, 0.10f, -0.34f - L), R, A, 0f, 12);
                    Box(gun, new Vector3(0f, 0.02f, -0.30f), new Vector3(0.26f, 0.16f, 0.34f), B, 0.1f);
                }
                break;
            default:     // AR：中等管 + 弹鼓 + 枪口发光（与现有 Hero_Gun 一致）
                {
                    float L = 0.72f, R = 0.092f;
                    Seg(gun, new Vector3(0f, 0.10f, -0.34f), new Vector3(0f, 0.10f, -0.34f - L), R, A, 0f, 14);
                    Cyl(gun, new Vector3(0f, 0.10f, -0.34f - L - 0.05f), R * 1.35f, 0.11f, B, 0.4f, new Vector3(90f, 0f, 0f), 14);
                    Sphere(gun, new Vector3(0.03f, -0.13f, -0.20f), 0.125f, B, 0.3f, new Vector3(1f, 1f, 0.75f), 12, 9);
                }
                break;
        }
        MergeInto(mb, gun, GunXf());
    }

    [MenuItem("Tools/GUNBOND/R5 生成 5 把枪网格")]
    public static void BuildGunVariants()
    {
        for (int i = 0; i < GunIds.Length; i++)
        {
            var mb = new MB();
            AddGunVariantMB(mb, HP_A, GunIds[i]);
            string name = "GUNBOND_Gun_" + GunIds[i];
            var m = mb.ToMesh(name);
            int vc = m.vertexCount;          // SaveMesh 会 CopySerialized + DestroyImmediate，之后再读 m 会报“已销毁”
            SaveMesh(m);
            AssetDatabase.Refresh();
            string src = MeshDir + "/" + name + ".asset";
            string dst = ResDir + "/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(dst) != null) AssetDatabase.DeleteAsset(dst);
            if (!AssetDatabase.CopyAsset(src, dst)) Debug.LogWarning("[R5] 镜像失败 " + dst);
            Debug.Log("[R5] " + name + " verts=" + vc);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[R5] 5 把枪网格完成");
    }

    static void SaveMesh(Mesh m)
    {
        var path = MeshDir + "/" + m.name + ".asset";
        var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old != null) { EditorUtility.CopySerialized(m, old); UnityEngine.Object.DestroyImmediate(m); }
        else AssetDatabase.CreateAsset(m, path);
    }

    static Material SaveMat(Material m)
    {
        var path = MatDir + "/" + m.name + ".mat";
        var old = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (old != null) { EditorUtility.CopySerialized(m, old); UnityEngine.Object.DestroyImmediate(m); return old; }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ============================================================ 主流程
    [MenuItem("GUNBOND/① 生成美术资产")]
    public static void GenerateAll()
    {
        EnsureDirs();
        AssetDatabase.StartAssetEditing();
        try
        {
            SaveMesh(BuildHero(HP_A));
            SaveMesh(BuildHero(HP_B));
            SaveMesh(BuildHero(HP_C));
            SaveMesh(BuildHeroBody(HP_A));
            SaveMesh(BuildHeroGun(HP_A));
            SaveMesh(BuildBean(P_DASH));
            SaveMesh(BuildBean(P_TANK));
            SaveMesh(BuildBean(P_SPIT));
            SaveMesh(BuildGround(33, 27, 1.0f, 11, true));
            SaveMesh(BuildGround(26, 26, 1.0f, 11, false));
            SaveMesh(BuildGround(33, 27, 1.0f, 11, true, 0.85f));          // ← 降对比版
            SaveMesh(BuildBall("GUNBOND_Ball_Flash", 0.17f, C_FLASH, 1f));
            SaveMesh(BuildBall("GUNBOND_Ball_Shot", 0.11f, C_SHOT, 1f));
            SaveMesh(BuildBall("GUNBOND_Ball_Hit", 0.24f, Color.white, 1f));

            SaveMat(MakeToonMat("M_Hero", true, HP_A.outline));
            SaveMat(MakeToonMat("M_Hero_B", true, HP_B.outline));
            SaveMat(MakeToonMat("M_Hero_C", true, HP_C.outline));
            SaveMat(MakeToonMat("M_Bean_Dash", false));
            SaveMat(MakeToonMat("M_Bean_Tank", false));
            SaveMat(MakeToonMat("M_Bean_Spitter", false));
            SaveMat(MakePlainMat("M_Ground", C_FLOOR));
            SaveMat(MakeEmissiveMat("M_Flash", 3.2f));
            SaveMat(MakeEmissiveMat("M_Shot", 3.2f));
            SaveMat(MakeEmissiveMat("M_Hit", 4.0f));
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        MirrorResources();
        Debug.Log("[ArtGen] 生成完成 -> " + GenDir);
    }

    // ============================================================ 预览渲染
    static Camera MakeCam(string name, Vector3 pos, float orthoSize)
    {
        var go = new GameObject(name);
        var c = go.AddComponent<Camera>();
        c.orthographic = true;
        c.orthographicSize = orthoSize;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.031f, 0.043f, 0.102f, 1f);
        c.nearClipPlane = 0.3f; c.farClipPlane = 200f;
        c.transform.position = pos;
        c.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        return c;
    }

    static void Snap(Camera cam, string file, int w, int h)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        rt.Create();
        var prev = RenderTexture.active;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = prev;
        Directory.CreateDirectory(PreviewOut);
        File.WriteAllBytes(Path.Combine(PreviewOut, file), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        Debug.Log("[ArtGen] 出图 -> " + Path.Combine(PreviewOut, file));
    }

    static GameObject Spawn(string meshPath, string matPath, Vector3 pos, float scale, float yaw)
    {
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        var go = new GameObject(Path.GetFileNameWithoutExtension(meshPath));
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * scale;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        return go;
    }

    // 预览统一环境（光照 / 环境色）—— 所有出图共用，保证同一场景可比
    static void SetupPreviewEnv()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.30f, 0.28f, 0.38f);
        RenderSettings.fog = false;

        var lg = new GameObject("Sun");
        var lt = lg.AddComponent<Light>();
        lt.type = LightType.Directional;
        lt.color = new Color(1.0f, 0.96f, 0.90f);
        lt.intensity = 1.25f;
        lt.shadows = LightShadows.Soft;
        lt.transform.rotation = Quaternion.Euler(48f, -34f, 0f);

        var rim = new GameObject("Fill");
        var lt2 = rim.AddComponent<Light>();
        lt2.type = LightType.Directional;
        lt2.color = new Color(0.55f, 0.62f, 1.0f);
        lt2.intensity = 0.45f;
        lt2.shadows = LightShadows.None;
        lt2.transform.rotation = Quaternion.Euler(20f, 160f, 0f);
    }

    static string[] HEROR1_MESH = { "GUNBOND_Hero", "GUNBOND_Hero_B", "GUNBOND_Hero_C" };
    static string[] HEROR1_MAT  = { "M_Hero", "M_Hero_B", "M_Hero_C" };

    // ---------------------------------------------------------------- R1 · 主角三变体对比
    // 四张图：① 特写对比（干净地面） ② 真机尺度 1:1（真实地面）
    //         ③ 真机尺度纯黑剪影（只判轮廓） ④ 特写纯黑剪影
    [MenuItem("GUNBOND/③ 主角三变体对比 (R1)")]
    public static void RenderHeroR1()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupPreviewEnv();
        const string G = GenDir;

        // ---- 区 A（z=0）：纯色地面，干净判读
        Spawn(G + "/Meshes/GUNBOND_Ground_Plain.asset", G + "/Materials/M_Ground.mat", Vector3.zero, 1f, 0f);
        var heroA = new List<Renderer>();
        for (int i = 0; i < 3; i++)
        {
            var go = Spawn(G + "/Meshes/" + HEROR1_MESH[i] + ".asset", G + "/Materials/" + HEROR1_MAT[i] + ".mat",
                           new Vector3((i - 1) * 3.2f, 0f, 0f), 1.15f, 0f);
            heroA.Add(go.GetComponent<Renderer>());
        }
        var camA = MakeCam("CamR1A", new Vector3(0f, 5.6f, -8.66f), 3.2f);
        Snap(camA, "R1_A_closeup.png", 1920, 1080);
        SnapFlat(heroA, camA, "R1_A_closeup_sil.png", 1920, 1080);

        // ---- 区 B（z=60）：真实地面（含积木），真机尺度 1:1
        const float zB = 60f;
        Spawn(G + "/Meshes/GUNBOND_Ground.asset", G + "/Materials/M_Ground.mat", new Vector3(0f, 0f, zB), 1f, 0f);
        var heroB = new List<Renderer>();
        for (int i = 0; i < 3; i++)
        {
            var go = Spawn(G + "/Meshes/" + HEROR1_MESH[i] + ".asset", G + "/Materials/" + HEROR1_MAT[i] + ".mat",
                           new Vector3((i - 1) * 3.6f, 0f, zB), 1.15f, 0f);
            heroB.Add(go.GetComponent<Renderer>());
        }
        var camB = MakeCam("CamR1B", new Vector3(0f, 15.6f, zB - 25.98f), 6.75f);
        Snap(camB, "R1_B_ingame.png", 1280, 720);
        SnapFlat(heroB, camB, "R1_B_ingame_sil.png", 1280, 720);

        Debug.Log("[ArtGen] R1 出图完成");
    }

    // 临时把所有 renderer 换成全黑材质后再拍一张 —— 只判剪影（最客观的一关）
    // ⚠️ 必须用卡通着色器（它有 FallBack "Diffuse" → 带 ShadowCaster）。
    //    若用 Unlit/Color（无 ShadowCaster，不投影），剪影图里影子会消失，
    //    差分时影子会被当成「角色像素」→ 测量全废。
    static void SnapFlat(List<Renderer> rs, Camera cam, string file, int w, int h)
    {
        var sh = Shader.Find(ShaderName);
        if (sh == null) { Debug.LogWarning("[ArtGen] 找不到着色器，跳过剪影图 " + file); return; }
        var backup = new List<Material>();
        var tmp = new List<Material>();
        foreach (var r in rs)
        {
            backup.Add(r.sharedMaterial);
            var m = new Material(sh) { name = "tmp_sil" };
            m.SetColor("_Color", Color.black);   // 顶点色 × 0 = 恒黑
            m.SetFloat("_RampSteps", 1f);
            m.SetFloat("_RampLow", 1f);
            m.SetFloat("_RampHigh", 1f);
            m.SetColor("_EmissionColor", Color.black);
            m.SetFloat("_EmissionStrength", 0f);
            m.SetFloat("_RimStrength", 0f);
            m.SetFloat("_OutlineWidth", 0f);
            m.SetColor("_OutlineColor", Color.black);
            tmp.Add(m);
            r.sharedMaterial = m;
        }
        Snap(cam, file, w, h);
        for (int i = 0; i < rs.Count; i++) rs[i].sharedMaterial = backup[i];
        foreach (var m in tmp) UnityEngine.Object.DestroyImmediate(m);
    }

    [MenuItem("GUNBOND/② 出实机预览图")]
    public static void RenderPreviews()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        SetupPreviewEnv();

        const string G = GenDir;
        Spawn(G + "/Meshes/GUNBOND_Ground.asset", G + "/Materials/M_Ground.mat", Vector3.zero, 1f, 0f);
        Spawn(G + "/Meshes/GUNBOND_Hero.asset", G + "/Materials/M_Hero.mat", new Vector3(0, 0, 0.4f), 1.15f, 0f);
        Spawn(G + "/Meshes/GUNBOND_Bean_Dash.asset", G + "/Materials/M_Bean_Dash.mat", new Vector3(-2.3f, 0, -1.2f), 1.0f, 25f);
        Spawn(G + "/Meshes/GUNBOND_Bean_Tank.asset", G + "/Materials/M_Bean_Tank.mat", new Vector3(2.2f, 0, -1.6f), 1.0f, -30f);
        Spawn(G + "/Meshes/GUNBOND_Bean_Spitter.asset", G + "/Materials/M_Bean_Spitter.mat", new Vector3(2.0f, 0, 1.8f), 1.0f, 200f);
        Spawn(G + "/Meshes/GUNBOND_Bean_Dash.asset", G + "/Materials/M_Bean_Dash.mat", new Vector3(-2.6f, 0, 1.6f), 1.0f, 150f);

        // A · 特写
        var camA = MakeCam("CamA", new Vector3(0f, 5.0f, -8.66f), 3.4f);
        Snap(camA, "01_closeup.png", 1280, 720);

        // B · 游戏真实取景（完全按 Gunbond_Main 的 Main Camera）
        var camB = MakeCam("CamB", new Vector3(0f, 15f, -25.98f), 6.75f);
        Snap(camB, "02_in_game_framing.png", 1280, 720);

        // C · 纯俯视（检查俯视可读性）
        var camC = MakeCam("CamC", new Vector3(0f, 14f, -1.0f), 6.75f);
        camC.transform.rotation = Quaternion.Euler(88f, 0f, 0f);
        Snap(camC, "03_topdown.png", 1280, 720);

        Debug.Log("[ArtGen] 预览图完成 -> " + PreviewOut);
    }

    // 主角拆成 Body + Gun 两个物体（枪可单独动画 —— 后坐 / 换枪都靠它）
    static GameObject SpawnHero(string G, string variant, Vector3 pos, float yaw, float scale, out GameObject gun)
    {
        var body = Spawn(G + "/Meshes/GUNBOND_Hero" + variant + "_Body.asset",
                         G + "/Materials/M_Hero" + variant + ".mat", pos, scale, yaw);
        gun = Spawn(G + "/Meshes/GUNBOND_Hero" + variant + "_Gun.asset",
                    G + "/Materials/M_Hero" + variant + ".mat", pos, scale, yaw);
        gun.transform.SetParent(body.transform, true);
        return body;
    }

    // 自写后处理出图：HDR 渲染 → 亮部提取 → 双向模糊 → 合成（ACES + Bloom + 暗角）
    static Material _postMat;
    public static void SnapPostPreset(Camera cam, string file, int w, int h)
        => SnapPost(cam, file, w, h, 0.70f, 0.95f, 1.20f, 0.50f, 1.15f);

    // 暗部参数由调用方先设（SnapPost 不会覆盖它们）
    public static void SnapPostShadow(Camera cam, string file, int w, int h,
        float exposure, float sDesat, float sDarken, float vignette)
    {
        var sh = Shader.Find("GUNBOND/PostFx");
        if (_postMat == null) _postMat = new Material(sh);
        _postMat.SetFloat("_ShadowStart", 0.14f);
        _postMat.SetFloat("_ShadowWidth", 0.34f);
        _postMat.SetFloat("_ShadowDesat", sDesat);
        _postMat.SetFloat("_ShadowDarken", sDarken);
        SnapPost(cam, file, w, h, 0.70f, 0.95f, exposure, vignette, 1.15f);
    }

    public static void SnapPost(Camera cam, string file, int w, int h,
                         float threshold, float bloom, float exposure, float vignette, float sat)
    {
        var sh = Shader.Find("GUNBOND/PostFx");
        if (sh == null) throw new Exception("找不到 GUNBOND/PostFx");
        if (_postMat == null) _postMat = new Material(sh);
        var mat = _postMat;
        mat.SetFloat("_Threshold", threshold);
        mat.SetFloat("_BloomStrength", bloom);
        mat.SetFloat("_Exposure", exposure);
        mat.SetFloat("_Vignette", vignette);
        mat.SetFloat("_Saturation", sat);

        var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.DefaultHDR);
        cam.targetTexture = rt;
        cam.Render();

        int bw = Mathf.Max(2, w / 2), bh = Mathf.Max(2, h / 2);
        var a = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.DefaultHDR);
        var b = RenderTexture.GetTemporary(bw, bh, 0, RenderTextureFormat.DefaultHDR);
        Graphics.Blit(rt, a, mat, 0);
        for (int i = 0; i < 2; i++)
        {
            mat.SetVector("_BlurDir", new Vector4(1f, 0f, 0f, 0f));
            Graphics.Blit(a, b, mat, 1);
            mat.SetVector("_BlurDir", new Vector4(0f, 1f, 0f, 0f));
            Graphics.Blit(b, a, mat, 2);
        }
        mat.SetTexture("_BloomTex", a);

        var outRt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
        Graphics.Blit(rt, outRt, mat, 3);

        var prev = RenderTexture.active;
        RenderTexture.active = outRt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        cam.targetTexture = null;
        RenderTexture.active = prev;

        Directory.CreateDirectory(PreviewOut);
        File.WriteAllBytes(Path.Combine(PreviewOut, file), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        RenderTexture.ReleaseTemporary(rt);
        RenderTexture.ReleaseTemporary(a);
        RenderTexture.ReleaseTemporary(b);
        RenderTexture.ReleaseTemporary(outRt);
    }

    // 正交相机的世界→屏幕投影（PNG 坐标，y 向下）
    static Vector2 ProjectOrtho(Camera cam, Vector3 world, int w, int h)
    {
        Vector3 rel = world - cam.transform.position;
        float aspect = (float)w / h;
        float nx = Vector3.Dot(rel, cam.transform.right) / (cam.orthographicSize * aspect);
        float ny = Vector3.Dot(rel, cam.transform.up) / cam.orthographicSize;
        return new Vector2((nx * 0.5f + 0.5f) * w, (1f - (ny * 0.5f + 0.5f)) * h);
    }

    // ============================================================ 测试 2 · 画面上限
    [MenuItem("GUNBOND/④ 测试2 · 画面上限")]
    public static void RenderT2()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupPreviewEnv();
        const string G = GenDir;

        // 舞台 A（z=0）：当前方案
        Spawn(G + "/Meshes/GUNBOND_Ground.asset", G + "/Materials/M_Ground.mat", Vector3.zero, 1f, 0f);
        GameObject g0; SpawnHero(G, "", new Vector3(0f, 0f, 0.4f), 0f, 1.15f, out g0);
        Spawn(G + "/Meshes/GUNBOND_Bean_Dash.asset", G + "/Materials/M_Bean_Dash.mat", new Vector3(-2.3f, 0, -1.2f), 1f, 25f);
        Spawn(G + "/Meshes/GUNBOND_Bean_Tank.asset", G + "/Materials/M_Bean_Tank.mat", new Vector3(2.2f, 0, -1.6f), 1f, -30f);
        Spawn(G + "/Meshes/GUNBOND_Bean_Spitter.asset", G + "/Materials/M_Bean_Spitter.mat", new Vector3(2.0f, 0, 1.8f), 1f, 200f);
        var camA = MakeCam("CamT2A", new Vector3(0f, 15f, -25.98f), 6.75f);
        Snap(camA, "T2_A_当前.png", 1280, 720);
        SnapPost(camA, "T2_A_当前_后处理.png", 1280, 720, 0.85f, 1.10f, 1.15f, 0.42f, 1.10f);

        // 舞台 B（z=60）：降背景对比 + 后处理
        const float zB = 60f;
        Spawn(G + "/Meshes/GUNBOND_Ground_Calm.asset", G + "/Materials/M_Ground.mat", new Vector3(0f, 0f, zB), 1f, 0f);
        GameObject g1; SpawnHero(G, "", new Vector3(0f, 0f, zB + 0.4f), 0f, 1.15f, out g1);
        Spawn(G + "/Meshes/GUNBOND_Bean_Dash.asset", G + "/Materials/M_Bean_Dash.mat", new Vector3(-2.3f, 0, zB - 1.2f), 1f, 25f);
        Spawn(G + "/Meshes/GUNBOND_Bean_Tank.asset", G + "/Materials/M_Bean_Tank.mat", new Vector3(2.2f, 0, zB - 1.6f), 1f, -30f);
        Spawn(G + "/Meshes/GUNBOND_Bean_Spitter.asset", G + "/Materials/M_Bean_Spitter.mat", new Vector3(2.0f, 0, zB + 1.8f), 1f, 200f);
        var camB = MakeCam("CamT2B", new Vector3(0f, 15f, zB - 25.98f), 6.75f);
        Snap(camB, "T2_B_降背景.png", 1280, 720);
        SnapPost(camB, "T2_B_降背景_后处理.png", 1280, 720, 0.70f, 0.95f, 1.20f, 0.50f, 1.15f);

        Debug.Log("[ArtGen] T2 出图完成");
    }

    // ============================================================ 测试 1 · 动态序列
    [MenuItem("GUNBOND/⑤ 测试1 · 动态序列")]
    public static void RenderT1()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupPreviewEnv();
        const string G = GenDir;
        const int NF = 16;
        const int W = 1280, H = 720;
        Vector3 OFF = new Vector3(0f, -500f, 0f);

        Spawn(G + "/Meshes/GUNBOND_Ground_Calm.asset", G + "/Materials/M_Ground.mat", Vector3.zero, 1f, 0f);

        GameObject gunObj;
        var hero = SpawnHero(G, "", Vector3.zero, 0f, 1.15f, out gunObj);
        var dash = Spawn(G + "/Meshes/GUNBOND_Bean_Dash.asset", G + "/Materials/M_Bean_Dash.mat", new Vector3(-2.0f, 0, 3.4f), 1f, 0f);
        var tank = Spawn(G + "/Meshes/GUNBOND_Bean_Tank.asset", G + "/Materials/M_Bean_Tank.mat", new Vector3(4.6f, 0, 0.6f), 1f, 0f);
        var spit = Spawn(G + "/Meshes/GUNBOND_Bean_Spitter.asset", G + "/Materials/M_Bean_Spitter.mat", new Vector3(2.4f, 0, -4.2f), 1f, 0f);

        var flash = Spawn(G + "/Meshes/GUNBOND_Ball_Flash.asset", G + "/Materials/M_Flash.mat", OFF, 1f, 0f);
        var shot  = Spawn(G + "/Meshes/GUNBOND_Ball_Shot.asset",  G + "/Materials/M_Shot.mat",  OFF, 1f, 0f);
        var hitFx = Spawn(G + "/Meshes/GUNBOND_Ball_Hit.asset",   G + "/Materials/M_Hit.mat",   OFF, 1f, 0f);

        var cam = MakeCam("CamT1", new Vector3(0f, 15f, -25.98f), 6.75f);
        var marks = new List<string>();

        for (int f = 0; f < NF; f++)
        {
            float t = f / (float)NF;
            float ph = t * Mathf.PI * 2f;

            // 主角：左右摆动 + 上下弹跳（挤压/拉伸）+ 身体转动
            hero.transform.position = new Vector3(Mathf.Sin(ph) * 1.5f, Mathf.Abs(Mathf.Sin(ph * 2f)) * 0.09f, 0f);
            float bob = Mathf.Sin(ph * 2f);
            hero.transform.localScale = new Vector3(1.15f * (1f - 0.05f * bob), 1.15f * (1f + 0.08f * bob), 1.15f * (1f - 0.05f * bob));
            hero.transform.rotation = Quaternion.Euler(0f, Mathf.Sin(ph) * 10f, 0f);

            // 射击：后坐（枪沿枪管反方向退）+ 枪口火光
            bool bigFire = (f == 3 || f == 10);
            bool smallFire = (f == 4 || f == 11);
            gunObj.transform.localPosition = -BarrelLocal() * (bigFire ? 0.16f : (smallFire ? 0.07f : 0f));

            Vector3 muz = hero.transform.TransformPoint(MuzzleLocal(HP_A));
            if (bigFire || smallFire)
            {
                flash.transform.position = muz;
                flash.transform.localScale = Vector3.one * (bigFire ? 1.0f : 0.55f);
            }
            else flash.transform.position = OFF;

            // 子弹 f=4,5
            if (f == 4 || f == 5)
            {
                Vector3 tg = new Vector3(dash.transform.position.x, 0.5f, dash.transform.position.z);
                shot.transform.position = Vector3.Lerp(muz, tg, (f - 4) / 1.6f);
            }
            else shot.transform.position = OFF;

            // 敌人
            float dprog = Mathf.Min(1f, (f + 1) / 7f);
            dash.transform.position = Vector3.Lerp(new Vector3(-2.0f, 0f, 3.4f), new Vector3(-0.9f, 0f, 0.2f), dprog);
            dash.transform.localScale = new Vector3(1f, 1f + 0.20f * Mathf.Sin(ph * 3f), 1f);
            tank.transform.position = new Vector3(4.6f - f * 0.22f, 0f, 0.6f - f * 0.05f);
            tank.transform.localScale = new Vector3(1f + 0.06f * Mathf.Sin(ph * 2f), 1f - 0.06f * Mathf.Sin(ph * 2f), 1f);
            spit.transform.position = new Vector3(2.4f + 0.35f * Mathf.Sin(ph), 0f, -4.2f);
            spit.transform.rotation = Quaternion.Euler(0f, 180f + 20f * Mathf.Sin(ph), 0f);

            // 命中闪光 f=6,7
            if (f == 6 || f == 7)
            {
                hitFx.transform.position = new Vector3(dash.transform.position.x, 0.55f, dash.transform.position.z);
                hitFx.transform.localScale = Vector3.one * (f == 6 ? 1.0f : 1.7f);
            }
            else hitFx.transform.position = OFF;

            SnapPost(cam, string.Format("T1_f{0:d2}.png", f), W, H, 0.70f, 0.95f, 1.20f, 0.50f, 1.15f);

            if (f == 6)
            {
                Vector2 sp1 = ProjectOrtho(cam, new Vector3(dash.transform.position.x, 1.30f, dash.transform.position.z), W, H);
                marks.Add(string.Format("{0} {1} {2} 42", f, Mathf.RoundToInt(sp1.x), Mathf.RoundToInt(sp1.y)));
            }
        }

        Directory.CreateDirectory(PreviewOut);
        File.WriteAllLines(Path.Combine(PreviewOut, "t1_marks.txt"), marks.ToArray());
        Debug.Log("[ArtGen] T1 出图完成");
    }

    // ============================================================ R2 · 敌人三骨架对比
    static readonly string[] ENEMY_MESH = { "GUNBOND_Bean_Dash", "GUNBOND_Bean_Tank", "GUNBOND_Bean_Spitter" };
    static readonly string[] ENEMY_MAT  = { "M_Bean_Dash", "M_Bean_Tank", "M_Bean_Spitter" };

    [MenuItem("GUNBOND/⑪ 敌人三骨架对比 (R2)")]
    public static void RenderEnemiesR2()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupPreviewEnv();
        const string G = GenDir;

        // 区 A（z=0）：纯色地面 → 特写
        Spawn(G + "/Meshes/GUNBOND_Ground_Plain.asset", G + "/Materials/M_Ground.mat", Vector3.zero, 1f, 0f);
        var rsA = new List<Renderer>();
        for (int i = 0; i < 3; i++)
            rsA.Add(Spawn(G + "/Meshes/" + ENEMY_MESH[i] + ".asset", G + "/Materials/" + ENEMY_MAT[i] + ".mat",
                          new Vector3((i - 1) * 2.6f, 0f, 0f), 1.0f, 0f).GetComponent<Renderer>());
        var camA = MakeCam("CamR2A", new Vector3(0f, 5f, -8.66f), 3.4f);
        Snap(camA, "R2_A_closeup.png", 1920, 1080);
        SnapFlat(rsA, camA, "R2_A_closeup_sil.png", 1920, 1080);

        // 区 B（z=60）：真实地面 → 真机尺度 1:1
        const float zB = 60f;
        Spawn(G + "/Meshes/GUNBOND_Ground.asset", G + "/Materials/M_Ground.mat", new Vector3(0f, 0f, zB), 1f, 0f);
        var rsB = new List<Renderer>();
        for (int i = 0; i < 3; i++)
            rsB.Add(Spawn(G + "/Meshes/" + ENEMY_MESH[i] + ".asset", G + "/Materials/" + ENEMY_MAT[i] + ".mat",
                          new Vector3((i - 1) * 3.2f, 0f, zB), 1.0f, 0f).GetComponent<Renderer>());
        var camB = MakeCam("CamR2B", new Vector3(0f, 15f, zB - 25.98f), 6.75f);
        Snap(camB, "R2_B_ingame.png", 1280, 720);
        SnapFlat(rsB, camB, "R2_B_ingame_sil.png", 1280, 720);

        Debug.Log("[ArtGen] R2 出图完成");
    }

    // ============================================================ CLI 入口
    public static void GenerateCLI() { GenerateAll(); }
    public static void PreviewCLI() { GenerateAll(); RenderPreviews(); }
    public static void HeroR1CLI() { GenerateAll(); RenderHeroR1(); }
    public static void T1CLI() { GenerateAll(); RenderT1(); }
    public static void T2CLI() { GenerateAll(); RenderT2(); }
    public static void R2CLI() { GenerateAll(); RenderEnemiesR2(); }
}
