// P2.5-66 只读：枪朝向两方案对照实拍（不存盘）
//   A = 旧做法：枪长轴对齐「右手→左手」连线（穿过两手，但枪管偏前向 32°）
//   B = 对齐射击：枪长轴 = 角色前向（射击方向），枪身居中到两手中点
//   同时出「走路姿势」下 A/B 对照，暴露刚体挂手的固有偏差
using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class P2_5_GunCompare
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ArtRoot = "Assets/_Project/Art/KayKit";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    static GameObject pl; static Transform rifle, handR, handL, vis, oldGun;
    static Quaternion rifleRotSaved; static Vector3 riflePosSaved;

    [MenuItem("Tools/GUNBOND/P2.5-66 枪朝向两方案对照(只读)", false, 79)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        pl = GameObject.FindGameObjectWithTag("Player");
        foreach (var t in pl.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
            else if (t.name == "handslot.r") handR = t;
            else if (t.name == "handslot.l") handL = t;
            else if (t.name == "Visual_Engineer") vis = t;
            else if (t.name == "Gun" && t.parent != null && t.parent.name == "Player") oldGun = t;
        }
        rifleRotSaved = rifle.rotation; riflePosSaved = rifle.position;
        if (oldGun != null) foreach (var r in oldGun.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

        // 让角色「面向相机」：转身 180°，这样枪正向相机，看得清
        pl.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        sb.AppendLine("== 枪朝向 A/B 对照 ==");
        sb.AppendLine("角色已转身 180° 面向相机；forward=" + pl.transform.forward.ToString("F3"));
        sb.AppendLine("枪 局部尺寸(单轴最长=枪管轴) 见下");

        var aim = Clip("CombatRanged", "Ranged_2H_Aiming");
        var walk = Clip("MovementAdvanced", "Running_HoldingRifle");

        // ---- 瞄准姿势 ----
        if (aim != null) aim.SampleAnimation(vis.gameObject, aim.length * 0.5f);
        ApplyA(); sb.AppendLine("\n[A/aim] " + Metrics());
        Shot("J_A_aim_zoom", 0.30f); Shot("J_A_aim_side", -1f);
        ApplyB(); sb.AppendLine("[B/aim] " + Metrics());
        Shot("J_B_aim_zoom", 0.30f); Shot("J_B_aim_side", -1f);

        // ---- 走路姿势 ----
        if (walk != null)
        {
            walk.SampleAnimation(vis.gameObject, 0.36f);
            ApplyA(); sb.AppendLine("\n[A/walk] " + Metrics());
            Shot("J_A_walk_zoom", 0.30f);
            ApplyB(); sb.AppendLine("[B/walk] " + Metrics());
            Shot("J_B_walk_zoom", 0.30f);
        }

        // ---- 走路姿势下「运行时对齐」效果预演（B 的旋转 + 每帧强制）----
        if (walk != null)
        {
            walk.SampleAnimation(vis.gameObject, 0.36f);
            ApplyB();  // 在 walk 里再对齐一次 = 模拟运行时每帧对齐
            sb.AppendLine("\n[B+运行时对齐/walk] " + Metrics());
            Shot("J_BRT_walk_zoom", 0.30f);
        }

        AssetDatabase.Refresh();
        File.WriteAllText(Path.Combine(OutDir, "guncompare_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[66] DONE");
    }

    // A：旧做法 —— 枪长轴对齐 右手→左手
    static void ApplyA()
    {
        rifle.rotation = rifleRotSaved; rifle.position = riflePosSaved;
        Vector3 pR = handR.position, pL = handL.position; Vector3 d = (pL - pR).normalized;
        rifle.rotation = Quaternion.FromToRotation(rifle.up, d) * rifle.rotation;
        Vector3 mid = (pR + pL) * 0.5f;
        rifle.position += mid - Bounds(rifle).center;
    }
    // B：对齐射击方向 —— 枪长轴 = 角色前向
    static void ApplyB()
    {
        rifle.rotation = rifleRotSaved; rifle.position = riflePosSaved;
        Vector3 fwd = pl.transform.forward;
        rifle.rotation = Quaternion.FromToRotation(rifle.up, fwd) * rifle.rotation;
        Vector3 mid = (handR.position + handL.position) * 0.5f;
        rifle.position += mid - Bounds(rifle).center;
    }

    static string Metrics()
    {
        var b = Bounds(rifle); Vector3 c = b.center, ax = rifle.up.normalized;
        Vector3 mid = (handR.position + handL.position) * 0.5f;
        return "枪管·前向夹角=" + Vector3.Angle(ax, pl.transform.forward).ToString("F1") + "°"
            + "  右/左垂距=" + Perp(handR.position, c, ax).ToString("F3") + "/" + Perp(handL.position, c, ax).ToString("F3")
            + "  |中-两手中点|=" + (c - mid).magnitude.ToString("F3")
            + "  枪世界尺寸=" + b.size.ToString("F2");
    }

    static void Shot(string tag, float k)
    {
        if (k < 0f)
        {
            Vector3 c0 = Bounds(rifle).center;
            var go = new GameObject("CCamS"); var c = go.AddComponent<Camera>();
            c.transform.position = c0 + pl.transform.right * 2.6f + Vector3.up * 0.2f;
            c.transform.rotation = Quaternion.LookRotation(c0 - c.transform.position);
            c.fieldOfView = 42f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.08f, 0.08f, 0.10f);
            c.nearClipPlane = 0.03f; c.farClipPlane = 100f;
            Shoot(c, tag + ".png", 1000, 1000); Object.DestroyImmediate(go);
            return;
        }
        Vector3 camPos = pl.transform.position + new Vector3(1f, 15f, -22f) * k;
        var go2 = new GameObject("CCam"); var c2 = go2.AddComponent<Camera>();
        c2.transform.position = camPos; c2.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        c2.fieldOfView = 60f; c2.clearFlags = CameraClearFlags.SolidColor; c2.backgroundColor = new Color(0.08f, 0.08f, 0.10f);
        c2.nearClipPlane = 0.05f; c2.farClipPlane = 400f; c2.cullingMask = -1; c2.allowHDR = false;
        Shoot(c2, tag + ".png", 1000, 1000); Object.DestroyImmediate(go2);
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
    static float Perp(Vector3 p, Vector3 c, Vector3 ax) { Vector3 v = p - c; return (v - Vector3.Dot(v, ax) * ax).magnitude; }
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
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
        { var c = o as AnimationClip; if (c == null || c.name.StartsWith("__preview__")) continue; if (c.name == name) return c; }
        return null;
    }
}
