using System.Collections.Generic;
using UnityEngine;

/// <summary>【2026-10-27】共享的「圆环」网格工具。
///
/// 为什么需要它：之前精英/守卫长的标记是 `PrimitiveType.Cylinder` 压扁成 0.015 厚的**实心圆盘**
/// （半径 0.75 / 1.1），从俯视斜角看就是一个悬在头顶的椭圆色块 —— 鼎文 2026-10-27 实拍：
/// 「太大了就是一个椭圆色很难看」。
///
/// 改成一个**中间掏空的真环**（外半径 1、内半径由 innerRatio 决定），
/// 挂在**脚下**贴地（俯视游戏里脚下环比头顶盘好读得多，也不会和头部模型打架）。
/// 网格只建一次并缓存，所有敌人共用。
/// </summary>
public static class RingMesh
{
    static readonly Dictionary<int, Mesh> cache = new Dictionary<int, Mesh>();

    /// <summary>外半径 1、内半径 = innerRatio 的环（XZ 平面，朝上）。</summary>
    public static Mesh Get(float innerRatio, int segments = 48)
    {
        innerRatio = Mathf.Clamp(innerRatio, 0.05f, 0.98f);
        int key = Mathf.RoundToInt(innerRatio * 1000f) * 1000 + Mathf.Clamp(segments, 12, 128);
        Mesh cached;
        if (cache.TryGetValue(key, out cached) && cached != null) return cached;

        int seg = Mathf.Clamp(segments, 12, 128);
        var verts = new List<Vector3>();
        var tris = new List<int>();

        for (int i = 0; i <= seg; i++)
        {
            float a = (float)i / seg * Mathf.PI * 2f;
            float cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            verts.Add(new Vector3(cs, 0f, sn));                    // 外
            verts.Add(new Vector3(cs * innerRatio, 0f, sn * innerRatio)); // 内
        }
        for (int i = 0; i < seg; i++)
        {
            int o0 = i * 2, i0 = i * 2 + 1, o1 = (i + 1) * 2, i1 = (i + 1) * 2 + 1;
            // 【2026-10-28】绕序反了：原来的 (o0,o1,i0) 算出来法线是 **-Y（朝下）**，
            //   于是俯视看它永远是背面 —— 不透明材质（Unlit/Color）会被背面剔除，整圈直接消失。
            //   改成朝上绕序，法线 +Y。
            tris.Add(o0); tris.Add(i0); tris.Add(o1);
            tris.Add(i1); tris.Add(o1); tris.Add(i0);
        }

        Mesh m = new Mesh();
        m.name = "RingMesh_" + key;
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        cache[key] = m;
        return m;
    }

    /// <summary>【2026-10-29】把「带颜色的占位材质」换成贴花着色器：
    ///   半透明 + ZTest Always → 不会因为被更高的地砖/道具挡住而缺一圈，
    ///   也不会像 Unlit/Color 那样满亮度直给（深色地板上那就是「冒光」的观感来源）。
    /// 按颜色缓存，避免每只怪 new 一个材质。</summary>
    static readonly Dictionary<int, Material> markCache = new Dictionary<int, Material>();
    static Material GroundMark(Material src)
    {
        Color c = (src != null && src.HasProperty("_Color")) ? src.color : new Color(1f, 0.82f, 0.18f, 1f);
        // 【2026-10-29】亮度归一化：实测（1280x720 实机抓图）招牌金 (1,0.82,0.18) 在地面上
        //   比地板亮 2.84 倍 → 看起来就是「地面在冒光」。把任何颜色压到目标亮度 0.38
        //   （≈地板的 1.5 倍），红色本来就低于这个数所以不受影响。
        {
            const float TargetLum = 0.38f;
            float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            if (lum > TargetLum && lum > 1e-4f)
            {
                float k = TargetLum / lum;
                c.r *= k; c.g *= k; c.b *= k;
            }
        }
        c.a = Mathf.Clamp(c.a <= 0.01f ? 0.55f : Mathf.Min(c.a, 0.55f), 0.15f, 0.75f);
        int key = ((Mathf.RoundToInt(c.r * 100f) << 16) | (Mathf.RoundToInt(c.g * 100f) << 8) | Mathf.RoundToInt(c.b * 100f)) * 1000 + Mathf.RoundToInt(c.a * 100f);
        Material cached;
        if (markCache.TryGetValue(key, out cached) && cached != null) return cached;

        Shader gm = Shader.Find("GUNBOND/GroundMark");
        Material m;
        if (gm != null)
        {
            m = new Material(gm);
            m.name = "M_GroundMark";
            if (m.HasProperty("_Color")) m.color = c;
        }
        else
        {
            // 着色器没进包时的兜底：保持可见，只是没有贴花效果
            Shader u = Shader.Find("Unlit/Color");
            m = new Material(u != null ? u : Shader.Find("Sprites/Default"));
            m.name = "M_GroundMark_Fallback";
            if (m.HasProperty("_Color")) m.color = c;
            Debug.LogWarning("[RingMesh] 找不到 GUNBOND/GroundMark，退回 " + m.shader.name);
        }
        markCache[key] = m;
        return m;
    }

    /// <summary>建一个挂好的环对象（不带 Collider，不投影）。
    /// 【2026-10-28】clearance = 环面离「看得见的地板顶面」的高度（米），不是离脚底的高度：
    ///   以前传 0.15/0.16 是当作「离脚底 0.15」，但脚底在碰撞面 y=0、地板顶面在 y≈0.188，
    ///   环就埋在地砖里 → 只在砖缝露一条亮线（鼎文 2026-10-28：「左边的怪没光环，右边的有个别怪有」）。</summary>
    public static GameObject Spawn(string name, Transform parent, Material mat, float outerRadius, float innerRatio, float clearance)
    {
        GameObject go = new GameObject(name);
        // 【2026-10-29】不再挂到怪物身上。环是「地面贴花」，不是角色部件：
        //   挂上去会继承怪物的旋转（怪物一倾斜，半个环就扎进地板 → 只剩两段被切断的弦）
        //   和非均匀缩放（入场压扁 / 死亡 ×0.5 / 体型倍率）→ 半径乱飘。
        //   位置由 RingFollower 每帧跟随，父物体已经没用处。
        go.transform.SetParent(null, false);

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = Get(innerRatio);

        var mr = go.AddComponent<MeshRenderer>();
        // 【2026-10-28】材质兜底：调用方给的是 Sprites/Default（没有贴图）时，
        //   采样结果是透明/黑 → 环根本看不见。这种情况换成不透明的 Unlit/Color，颜色照抄。
        Material use = GroundMark(mat);
        if (use != null) mr.sharedMaterial = use;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // 现在是根物体：网格半径 1，uniform 缩放 = 外半径（世界单位，不受怪物缩放影响）
        go.transform.localScale = new Vector3(outerRadius, 1f, outerRadius);
        go.transform.rotation = Quaternion.identity;

        // 【2026-10-28 · 第二次修】不能只在生成那一刻把 y 钉死：怪是从天上掉下来 / 从地下升上来的
        //   （EntranceStyle.Drop 先把它放到 +3.4m，Start 里建环时父物体还在半空），
        //   一旦按当时的父高度算 localY，环就会跟着父物体一起沉到地板下面 3 米。
        //   实测：CaptainRing worldY=-3.265，父在地面 y=0.105，地板顶面 0.188 → 环埋在 3.4m 深。
        //   所以改成「每帧跟随父物体的 XZ、Y 永远锁在地板顶面 + clearance」。
        var f = go.AddComponent<RingFollower>();
        f.target = parent;
        f.clearance = clearance;
        f.radius = outerRadius;
        f.SnapNow();
        return go;
    }
}
/// <summary>【2026-10-28】让「贴地标记」永远跟着角色的 XZ、但 Y 锁在地板顶面上。
/// 为什么需要：怪物是掉落/升起的，生成瞬间父物体在半空或地下，用 localPosition 会把环带跑。
/// 为省开销：父物体移动超过 <see cref="refreshDist"/> 才重新查一次地板高度。</summary>
public class RingFollower : MonoBehaviour
{
    public Transform target;
    public float clearance = 0.02f;
    public float radius = 0.55f;
    public float refreshDist = 0.75f;

    float cachedY;
    Vector3 cachedAt;
    bool hasCache;

    public void SnapNow()
    {
        if (target == null) return;
        cachedY = GroundLevel.TopWithin(target.position, radius) + clearance;
        cachedAt = target.position;
        hasCache = true;
        transform.position = new Vector3(target.position.x, cachedY, target.position.z);
        transform.rotation = Quaternion.identity;   // 环面必须水平
    }

    void LateUpdate()
    {
        if (target == null) { Destroy(gameObject); return; }
        if (!hasCache) { SnapNow(); return; }

        Vector3 p = target.position;
        float dx = p.x - cachedAt.x, dz = p.z - cachedAt.z;
        if (dx * dx + dz * dz > refreshDist * refreshDist)
        {
            cachedY = GroundLevel.TopWithin(p, radius) + clearance;
            cachedAt = p;
        }
        transform.position = new Vector3(p.x, cachedY, p.z);
        transform.rotation = Quaternion.identity;   // 怪物转身/倒地都不能带歪环面
    }
}