using UnityEngine;

/// <summary>【2026-10-28 · 修「地砖缝透光」】
///
/// 现象（鼎文两次反馈）：有些敌人脚下的地砖缝隙里透出光，颜色偏淡紫/浅灰。
/// 取证：
///   · 用主相机渲染截图（`GB_SHOTS`），把地面放大 3 倍 → 缝隙处是「单像素宽的淡紫亮线」。
///   · `ArtGen.BuildGround()` 里底板是一块 **y = -0.06、高 0.12（顶面正好 y = 0）** 的方块，
///     颜色 `C_FLOOR = (0.470, 0.455, 0.545)` —— **淡紫**。
///   · 地砖（`floor_tile_large`）铺在 y = 0 上但没有严丝合缝 → 缝隙直接看到底板顶面。
///   所以「透光」不是真有光源，是**缝隙露出了比地砖亮得多的淡紫底板**。
///
/// 修法：在底板顶面之上、地砖之下铺一层深色「填缝」平面（Unlit，不受光照影响），
///   只在缝隙处可见 → 缝隙读作阴影凹槽，而不是发光。
///   不改 ArtGen、不重建网格、不动任何已有材质（P4-9 冻结项一个没碰）。
/// </summary>
public class FloorSeamFix : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBoot()
    {
        var go = new GameObject("FloorSeamFix");
        go.AddComponent<FloorSeamFix>();
        DontDestroyOnLoad(go);
    }

    void Start()
    {
        // 等一帧，确保地面与地砖都已经生成
        Invoke(nameof(Apply), 0.2f);
    }

    void Apply()
    {
        // 找「面积最大」的横向渲染器 = 地面底板
        Renderer best = null;
        float bestArea = 0f;
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            Bounds b = r.bounds;
            if (b.size.y > 1.5f) continue;                 // 只认薄的东西（地面）
            float area = b.size.x * b.size.z;
            if (area > bestArea) { bestArea = area; best = r; }
        }
        if (best == null) { Debug.LogWarning("[SEAM] 找不到地面渲染器"); return; }

        Bounds gb = best.bounds;
        Material mat = null;
        Shader sh = Shader.Find("Unlit/Color");
        if (sh != null)
        {
            mat = new Material(sh);
            if (mat.HasProperty("_Color")) mat.color = new Color(0.105f, 0.100f, 0.125f, 1f);
        }

        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
        plane.name = "FloorSeamFill";
        Collider c = plane.GetComponent<Collider>();
        if (c != null) Destroy(c);                          // 绝不能挡子弹/寻路
        plane.transform.SetParent(transform, false);
        plane.transform.position = new Vector3(gb.center.x, gb.max.y + 0.012f, gb.center.z);
        plane.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 面朝上
        plane.transform.localScale = new Vector3(gb.size.x * 0.995f, gb.size.z * 0.995f, 1f);

        MeshRenderer mr = plane.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        Debug.Log("[SEAM] 填缝平面 " + best.name + " bounds=" + gb.size.ToString("F1")
            + " 放于 y=" + (gb.max.y + 0.012f).ToString("F3") + " 色 (0.105,0.100,0.125)");
    }
}
