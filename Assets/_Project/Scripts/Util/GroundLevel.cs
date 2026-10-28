using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>【2026-10-28】「地面到底在哪个高度」——地面特效/地面标记的统一参照。
///
/// 为什么需要它：整个工程的逻辑地平面是**碰撞体** y=0（`ground` 平面），
///   但**看得见的地板顶面在 y≈0.188**（地砖是一块块 5x5x0.188 的箱子铺在 y=0 上）。
///   两套高度差了 0.19 米，于是所有「放在地上」的东西都被埋进地砖里：
///     · 精英金环 y=0.15 / 守卫长红环 y=0.16 → 只从砖缝里露一条线（鼎文看到的「地砖缝冒光」）
///     · 入场洞口/冲击环/土块 y=0.10 左右 → 同样被埋
///   症状就是「有时候脚下有光环、有时候没有」——取决于怪是不是正好站在砖缝上。
///
/// 这里给出一个按位置查询的「地板顶面高度」，谁要贴地就查这里，不要再写死 0。
/// </summary>
public static class GroundLevel
{
    const string TileMat = "M_Tile_Dark";
    public const float Fallback = 0.19f;      // 查不到地砖时的兜底（= 实测 0.188）

    static readonly List<Renderer> tiles = new List<Renderer>();
    static bool built;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) { built = false; tiles.Clear(); }

    static void Ensure()
    {
        if (built) return;
        built = true;
        tiles.Clear();
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null) continue;
            if (r.sharedMaterial == null || r.sharedMaterial.name != TileMat) continue;
            tiles.Add(r);
        }
        Debug.Log("[GroundLevel] 地砖 " + tiles.Count + " 块已登记");
    }

    /// <summary>【2026-10-28】圆盘范围内最高的地板顶面。
    /// 为什么需要：竞技场地砖有 **两种高度**（0.188 和 0.261，实测都有）。只按圆心取高度时，
    ///   1.1~1.7 米宽的光环会有一半压在更高的那块砖下面 → 被裁成「270° 扇形/月牙」。
    ///   所以按「半径内所有砖的最高点」来放，环就整圈都在面上。</summary>
    public static float TopWithin(Vector3 pos, float radius, float fallback = Fallback)
    {
        Ensure();
        float top = float.MinValue;
        float r2 = radius * radius;
        for (int i = 0; i < tiles.Count; i++)
        {
            Renderer r = tiles[i];
            if (r == null) continue;
            Bounds b = r.bounds;
            float nx = Mathf.Clamp(pos.x, b.min.x, b.max.x);
            float nz = Mathf.Clamp(pos.z, b.min.z, b.max.z);
            float dx = pos.x - nx, dz = pos.z - nz;
            if (dx * dx + dz * dz > r2) continue;
            if (b.max.y > top) top = b.max.y;
        }
        if (top < -1000f) return fallback;
        return Mathf.Max(0f, top);
    }

    /// <summary>某个 XZ 位置上方「看得见的地板顶面」的世界 y（查不到返回 fallback）。</summary>
    public static float Top(Vector3 pos, float fallback = Fallback)
    {
        Ensure();
        float top = float.MinValue;
        for (int i = 0; i < tiles.Count; i++)
        {
            Renderer r = tiles[i];
            if (r == null) continue;
            Bounds b = r.bounds;
            if (pos.x < b.min.x || pos.x > b.max.x) continue;
            if (pos.z < b.min.z || pos.z > b.max.z) continue;
            if (b.max.y > top) top = b.max.y;
        }
        if (top < -1000f) return fallback;
        return Mathf.Max(0f, top);
    }
}
