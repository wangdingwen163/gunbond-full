// P2.5-65 枪「回挂手骨」+ 客观对齐（找回 P2.5-⑦/⑧ 那套正确姿势）
//  只读审计结论：P2_5_GunFix28 把枪硬编码世界坐标 (0.70,1.20,0.15) 且挂静态 GunMount ⇒ 丢「跟手」
//  本步：re-parent 到 handslot.r → 在 aim 姿势里客观对齐（枪长轴 = 右手→左手；枪身居中到两手中点）
//  验收：右手/左手到「枪长轴直线」的垂距 ≤ 0.06m；|枪中心-两手中点| ≈ 0
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.Animations; using UnityEditor.SceneManagement;
using UnityEngine; using UnityEngine.SceneManagement;

public static class P2_5_GunFollow
{
    const string Scene  = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ArtRoot = "Assets/_Project/Art/KayKit";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    [MenuItem("Tools/GUNBOND/P2.5-65 枪回挂手骨+客观对齐", false, 75)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("================ P2.5-65 枪回挂手骨 + 客观对齐 ================");
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);

        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl == null) { Debug.LogError("[65] 找不到 Player"); return; }
        Transform rifle = null, handR = null, handL = null, mount = null, vis = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
            else if (t.name == "handslot.r") handR = t;
            else if (t.name == "handslot.l") handL = t;
            else if (t.name == "GunMount") mount = t;
            else if (t.name == "Visual_Engineer") vis = t;
        }
        sb.AppendLine("rifle=" + (rifle != null) + " handR=" + (handR != null) + " handL=" + (handL != null)
            + " mount=" + (mount != null) + " vis=" + (vis != null));
        if (rifle == null || handR == null || handL == null) { Debug.LogError("[65] 缺件（枪/手骨）"); return; }

        // ---------- 修改前 ----------
        sb.AppendLine("---- 修改前 ----");
        sb.AppendLine("  父链: " + Chain(rifle));
        sb.AppendLine("  枪 localPos=" + rifle.localPosition.ToString("F3") + " localScale=" + rifle.localScale.ToString("F4")
            + " worldPos=" + rifle.position.ToString("F3") + " 世界尺寸=" + Bounds(rifle).size.ToString("F3"));
        var an = vis != null ? vis.GetComponent<Animator>() : null;
        sb.AppendLine("  Animator=" + (an != null) + " ctrl=" + (an != null && an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "null"));
        if (an != null && an.runtimeAnimatorController is AnimatorController ac)
            foreach (var l in ac.layers)
                foreach (var cs in l.stateMachine.states)
                    sb.AppendLine("    state " + cs.state.name + " -> " + (cs.state.motion != null ? cs.state.motion.name : "null"));
        sb.AppendLine("  右手世界坐标=" + handR.position.ToString("F3") + "  左手=" + handL.position.ToString("F3"));

        // ---------- 采样瞄准姿势 ----------
        var aim = Clip("CombatRanged", "Ranged_2H_Aiming");
        sb.AppendLine("  aim clip = " + (aim != null ? aim.name + " len=" + aim.length.ToString("F2") : "NULL"));
        Sample(aim, vis, sb);

        // ---------- 回挂到手骨 ----------
        rifle.SetParent(handR, true);
        rifle.localPosition = Vector3.zero; rifle.localRotation = Quaternion.identity; rifle.localScale = Vector3.one;
        var gb = Bounds(rifle);
        float longest = Mathf.Max(gb.size.x, Mathf.Max(gb.size.y, gb.size.z));
        float k = longest > 1e-5f ? 0.75f / longest : 1f;
        rifle.localScale = Vector3.one * k;
        sb.AppendLine("---- 回挂 handslot.r ----");
        sb.AppendLine("  枪原始最长边 " + longest.ToString("F4") + " -> x" + k.ToString("F1")
            + " -> 世界尺寸 " + Bounds(rifle).size.ToString("F3"));

        // ---------- 朝向：先点积粗选 ----------
        float bestDot = -2f, bestZ = 0f;
        foreach (var rz in new float[] { 0f, 45f, 90f, 135f, 180f, -45f, -90f, -135f })
        {
            rifle.localRotation = Quaternion.Euler(0f, 0f, rz);
            float dot = Vector3.Dot(rifle.up, pl.transform.forward);
            if (dot > bestDot) { bestDot = dot; bestZ = rz; }
        }
        rifle.localRotation = Quaternion.Euler(0f, 0f, bestZ);
        sb.AppendLine("  朝向粗选 rotZ=" + bestZ.ToString("F0") + "  dot=" + bestDot.ToString("F3"));

        // ---------- 客观精对齐 ----------
        Sample(aim, vis, sb);
        Vector3 pR = handR.position, pL = handL.position;
        Vector3 dir = pL - pR;
        sb.AppendLine("  两手间距 " + dir.magnitude.ToString("F3"));
        if (dir.sqrMagnitude > 1e-6f)
        {
            Vector3 d = dir.normalized;
            rifle.rotation = Quaternion.FromToRotation(rifle.up, d) * rifle.rotation;
            float ext = Mathf.Max(Bounds(rifle).size.x, Mathf.Max(Bounds(rifle).size.y, Bounds(rifle).size.z));
            float k2 = ext > 1e-5f ? 0.75f / ext : 1f;
            rifle.localScale = rifle.localScale * k2;
            Vector3 mid = (pR + pL) * 0.5f;
            rifle.position += (mid - Bounds(rifle).center);
        }

        // ---------- 复核 ----------
        sb.AppendLine("---- 复核（aim 姿势）----");
        Sample(aim, vis, sb);
        var gbf = Bounds(rifle);
        Vector3 c = gbf.center, ax = rifle.up.normalized;
        Vector3 mid2 = (handR.position + handL.position) * 0.5f;
        sb.AppendLine("  枪世界尺寸 " + gbf.size.ToString("F3") + "  worldEuler=" + rifle.eulerAngles.ToString("F1"));
        sb.AppendLine("  |枪中心 - 两手中点| = " + (c - mid2).magnitude.ToString("F4") + " m");
        sb.AppendLine("  右手->枪长轴 垂距 = " + Perp(handR.position, c, ax).ToString("F4") + " m");
        sb.AppendLine("  左手->枪长轴 垂距 = " + Perp(handL.position, c, ax).ToString("F4") + " m");
        var body = FindDeep(pl.transform, "Engineer_Body");
        if (body != null && body.GetComponent<Renderer>() != null)
        {
            var bc = body.GetComponent<Renderer>().bounds.center;
            sb.AppendLine("  枪中心到躯干中心 = " + (c - bc).magnitude.ToString("F3") + " m（避免插进身体）");
        }

        // ---------- 出图：aim / walk 三帧（验证「跟手」）----------
        sb.AppendLine("---- 出图 ----");
        ShotClose(rifle, "D_枪特写_aim");
        ShotBody(pl.transform, "E_身体_aim");
        var walk = Clip("MovementAdvanced", "Running_HoldingRifle");
        sb.AppendLine("  walk clip = " + (walk != null ? walk.name + " len=" + walk.length.ToString("F2") : "NULL"));
        if (walk != null && vis != null)
        {
            for (int i = 0; i < 3; i++)
            {
                float tt = walk.length * (0.15f + 0.3f * i);
                walk.SampleAnimation(vis.gameObject, tt);
                float dR = Perp(handR.position, Bounds(rifle).center, rifle.up.normalized);
                float dL = Perp(handL.position, Bounds(rifle).center, rifle.up.normalized);
                float dMid = (Bounds(rifle).center - (handR.position + handL.position) * 0.5f).magnitude;
                sb.AppendLine("  walk t=" + tt.ToString("F2") + "s  右/左垂距=" + dR.ToString("F3") + "/" + dL.ToString("F3")
                    + "  |中-中点|=" + dMid.ToString("F4"));
                ShotClose(rifle, "W_枪特写_walk" + i);
            }
        }
        if (aim != null) Sample(aim, vis, sb);
        ShotGame("G_游戏相机_aim");

        // ---------- 清理空的 GunMount ----------
        if (mount != null && mount.childCount == 0) { Object.DestroyImmediate(mount.gameObject); sb.AppendLine("  删掉空的 GunMount"); }
        else if (mount != null) sb.AppendLine("  GunMount 仍有 " + mount.childCount + " 子物体，保留");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        sb.AppendLine("场景已保存");
        File.WriteAllText(Path.Combine(OutDir, "gunfollow_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[P2.5-65] DONE");
    }

    // ---------- 工具 ----------
    static void Sample(AnimationClip c, Transform vis, StringBuilder sb)
    {
        if (c == null || vis == null) return;
        try { c.SampleAnimation(vis.gameObject, c.length * 0.5f); }
        catch (System.Exception e) { sb.AppendLine("  ! SampleAnimation 失败 " + e.Message); }
    }
    static float Perp(Vector3 p, Vector3 c, Vector3 ax)
    { Vector3 v = p - c; return (v - Vector3.Dot(v, ax) * ax).magnitude; }
    static Transform FindDeep(Transform root, string name)
    { foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }
    static string Chain(Transform t) { var l = new List<string>(); while (t != null) { l.Add(t.name); t = t.parent; } l.Reverse(); return string.Join(" > ", l.ToArray()); }
    static Bounds Bounds(Transform t)
    {
        bool f = true; Bounds b = default(Bounds);
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        { if (r == null || r is ParticleSystemRenderer) continue; if (f) { b = r.bounds; f = false; } else b.Encapsulate(r.bounds); }
        if (f) b = new Bounds(t.position, Vector3.one * 0.1f);
        return b;
    }
    static AnimationClip Clip(string group, string name)
    {
        string p = ArtRoot + "/Anim/Rig_Medium_" + group + ".fbx";
        AnimationClip loose = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
        {
            var c = o as AnimationClip; if (c == null || c.name.StartsWith("__preview__")) continue;
            if (c.name == name) return c;
            if (loose == null && c.name.ToLowerInvariant().Contains(name.ToLowerInvariant())) loose = c;
        }
        return loose;
    }
    static void ShotClose(Transform rifle, string tag)
    {
        Vector3 c = Bounds(rifle).center;
        var go = new GameObject("GFCam"); var cam = go.AddComponent<Camera>();
        cam.transform.position = c + new Vector3(0.85f, 1.15f, -1.5f);
        cam.transform.rotation = Quaternion.LookRotation(c - cam.transform.position);
        cam.fieldOfView = 42f; cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.10f, 0.13f); cam.nearClipPlane = 0.03f; cam.farClipPlane = 80f;
        Shoot(cam, tag + ".png", 900, 900); Object.DestroyImmediate(go);
    }
    static void ShotBody(Transform player, string tag)
    {
        Vector3 c = player.position + Vector3.up * 1.0f;
        var go = new GameObject("GFBody"); var cam = go.AddComponent<Camera>();
        cam.transform.position = c + new Vector3(1.6f, 1.4f, -2.6f);
        cam.transform.rotation = Quaternion.LookRotation(c - cam.transform.position);
        cam.fieldOfView = 45f; cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.10f, 0.10f, 0.13f); cam.nearClipPlane = 0.03f; cam.farClipPlane = 200f;
        Shoot(cam, tag + ".png", 1000, 1000); Object.DestroyImmediate(go);
    }
    static void ShotGame(string tag)
    {
        var m = Camera.main; if (m == null) return;
        var go = new GameObject("GFGame"); var cam = go.AddComponent<Camera>();
        cam.transform.position = m.transform.position; cam.transform.rotation = m.transform.rotation;
        cam.fieldOfView = m.fieldOfView; cam.clearFlags = m.clearFlags; cam.backgroundColor = m.backgroundColor;
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 400f; cam.cullingMask = -1; cam.allowHDR = false;
        Shoot(cam, tag + ".png", 1280, 720); Object.DestroyImmediate(go);
    }
    static void Shoot(Camera c, string file, int W, int H)
    {
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(tex); Object.DestroyImmediate(rt);
    }
}
