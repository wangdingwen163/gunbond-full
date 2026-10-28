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
            tris.Add(o0); tris.Add(o1); tris.Add(i0);
            tris.Add(i1); tris.Add(i0); tris.Add(o1);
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

    /// <summary>建一个挂好的环对象（不带 Collider，不投影）。
    /// 【2026-10-28】clearance = 环面离「看得见的地板顶面」的高度（米），不是离脚底的高度：
    ///   以前传 0.15/0.16 是当作「离脚底 0.15」，但脚底在碰撞面 y=0、地板顶面在 y≈0.188，
    ///   环就埋在地砖里 → 只在砖缝露一条亮线（鼎文 2026-10-28：「左边的怪没光环，右边的有个别怪有」）。</summary>
    public static GameObject Spawn(string name, Transform parent, Material mat, float outerRadius, float innerRatio, float clearance)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        var mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = Get(innerRatio);

        var mr = go.AddComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // 父物体可能被非均匀缩放（Golem 根缩放 0.18）→ 按世界尺寸反算
        float s = Mathf.Max(0.01f, parent.lossyScale.x);
        go.transform.localScale = new Vector3(outerRadius / s, 1f / s, outerRadius / s);

        // 【2026-10-28】用世界坐标直接压在「地板顶面 + clearance」上，不再用 localPosition
        //   （怪物根可能在 y=0，也可能被抬高，localPosition 算不准）
        float y = GroundLevel.Top(parent.position) + clearance;
        go.transform.position = new Vector3(parent.position.x, y, parent.position.z);
        return go;
    }
}
