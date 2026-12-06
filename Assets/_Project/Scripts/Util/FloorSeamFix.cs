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

    bool done;
    float t;

    void Update()
    {
        // 【2026-10-28】不能用 Invoke：封面/暂停时 Time.timeScale = 0，缩放时间永远不走，
        //   打包版里填缝面就再也不会生成（编辑器跑 harness 没有封面，所以看不出来）。
        if (done) return;
        t += Time.unscaledDeltaTime;
        if (t < 0.2f) return;
        done = true;
        Apply();
    }

    void Apply()
    {
        // 找地面底板：优先名字带 GUNBOND_Ground 的（竞技场地板 33x27），
        //   否则选面积最接近 900 的薄片 —— 不能用「面积最大」，
        //   那会选中 100x100 的外圈地面，填缝面会顺手把墙外草坪也压黑。
        Renderer best = null;
        float bestScore = float.MaxValue;
        Renderer[] all = Object.FindObjectsOfType<Renderer>();
        for (int i = 0; i < all.Length; i++)
        {
            Renderer r = all[i];
            if (r == null || r is ParticleSystemRenderer) continue;
            Bounds b = r.bounds;
            if (b.size.y > 1.5f) continue;                 // 只认薄的东西（地面）
            float area = b.size.x * b.size.z;
            if (area < 100f) continue;
            float score = Mathf.Abs(area - 891f);          // 33 x 27
            if (r.gameObject.name.ToLower().Contains("gunbond_ground")) score -= 5000f;
            if (score < bestScore) { bestScore = score; best = r; }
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

        // 【2026-10-28 · 已证实无效，保留仅作记录】填缝面本意盖住淡紫底板，但底板顶面在 y=0、\n        //   填缝面被放在 y=-0.008（底板内部）→ 永远看不见；真实亮线也不是底板，而是地砖倒角的高光。\n        //   这一层留着的唯一作用是「万一以后地砖真有缝隙，缝里不是亮色」——不影响画面。\n        //   尺寸必须夹到竞技场（33x27）以内：
        //   FloorBase 实际是 88x88，直接铺会把墙外草坪一起压黑（第一版截图已证实）。
        float sx = Mathf.Min(gb.size.x, 34f) * 0.995f;
        float sz = Mathf.Min(gb.size.z, 28f) * 0.995f;

        GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
        plane.name = "FloorSeamFill";
        Collider c = plane.GetComponent<Collider>();
        if (c != null) Destroy(c);                          // 绝不能挡子弹/寻路
        plane.transform.SetParent(transform, false);
        plane.transform.position = new Vector3(gb.center.x, gb.max.y + 0.012f, gb.center.z);
        // 【2026-10-28】Quad 的法线是 +Z；绕 X 轴 +90° 会把法线转到 **-Y（朝下）** → 俯视时被背面剔除，
        //   面等于不存在（这就是第一版没修好的原因，截图对照实验已证实）。必须用 -90°。
        plane.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);   // 面朝上
        plane.transform.localScale = new Vector3(sx, sz, 1f);

        MeshRenderer mr = plane.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        Dbg.Log("[SEAM] 填缝平面 " + best.name + " bounds=" + gb.size.ToString("F1")
            + " 放于 y=" + (gb.max.y + 0.012f).ToString("F3") + " 色 (0.105,0.100,0.125)");
    }
}
