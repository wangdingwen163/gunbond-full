// P2.5-65c 只读：按「游戏相机角度」出实拍（含 zoom）+ 审计旧枪 rig / WeaponRuntime（不存盘）
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class P2_5_GunShot
{
    const string Scene  = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ArtRoot = "Assets/_Project/Art/KayKit";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    static Transform rifle, handR, handL, vis; static GameObject pl; static Camera main;

    [MenuItem("Tools/GUNBOND/P2.5-65c 游戏角度实拍(只读)", false, 77)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        pl = GameObject.FindGameObjectWithTag("Player");
        main = Camera.main;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
            else if (t.name == "handslot.r") handR = t;
            else if (t.name == "handslot.l") handL = t;
            else if (t.name == "Visual_Engineer") vis = t;
        }
        sb.AppendLine("== 游戏角度实拍 + 旧枪 rig 审计 ==");
        sb.AppendLine("主相机 pos=" + main.transform.position.ToString("F2") + " euler=" + main.transform.eulerAngles.ToString("F1")
            + " fov=" + main.fieldOfView + " clear=" + main.clearFlags);

        sb.AppendLine();
        sb.AppendLine("---- 玩家身上所有 Renderer（含 enabled）----");
        foreach (var r in pl.GetComponentsInChildren<Renderer>(true))
        {
            sb.AppendLine("  " + NodePath(r.transform) + "  enabled=" + r.enabled + "  mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null")
                + "  size=" + r.bounds.size.ToString("F3") + "  (Particle=" + (r is ParticleSystemRenderer) + ")");
        }

        sb.AppendLine();
        sb.AppendLine("---- WeaponRuntime / GunBarrelEnd ----");
        var wr = pl.GetComponentInChildren<WeaponRuntime>(true);
        if (wr == null) sb.AppendLine("  !! 无 WeaponRuntime");
        else
        {
            sb.AppendLine("  挂在 " + NodePath(wr.transform) + "  worldPos=" + wr.transform.position.ToString("F3")
                + "  forward=" + wr.transform.forward.ToString("F3") + "  up=" + wr.transform.up.ToString("F3"));
            sb.AppendLine("  到枪口? 枪世界Pos=" + rifle.position.ToString("F3"));
            sb.AppendLine("  自带 Light=" + (wr.GetComponent<Light>() != null ? "有" : "无")
                + "  LineRenderer=" + (wr.GetComponent<LineRenderer>() != null ? "有" : "无")
                + "  ParticleSystem=" + (wr.GetComponent<ParticleSystem>() != null ? "有" : "无"));
            var lg = wr.GetComponent<Light>(); if (lg != null) sb.AppendLine("    Light range=" + lg.range + " intensity=" + lg.intensity + " color=" + lg.color);
            var ps = wr.GetComponent<ParticleSystem>();
            if (ps != null) sb.AppendLine("    PS " + ps.main.duration + "s loop=" + ps.main.loop + " playing=" + ps.isPlaying);
        }

        sb.AppendLine();
        sb.AppendLine("---- 枪的两端（沿枪管轴 up）----");
        var b = Bounds(rifle); Vector3 ax = rifle.up.normalized;
        float half = Longest(b) * 0.5f;
        sb.AppendLine("  枪中心=" + b.center.ToString("F3") + "  世界最长边=" + Longest(b).ToString("F3"));
        sb.AppendLine("  轴一末端=" + (b.center + ax * half).ToString("F3") + "  轴另一末端=" + (b.center - ax * half).ToString("F3"));
        sb.AppendLine("  枪 up=" + rifle.up.ToString("F3") + "  玩家 forward=" + pl.transform.forward.ToString("F3")
            + "  夹角=" + Vector3.Angle(rifle.up, pl.transform.forward).ToString("F1") + "°");
        sb.AppendLine("  枪中心到 右手=" + (b.center - handR.position).magnitude.ToString("F3")
            + "  到左手=" + (b.center - handL.position).magnitude.ToString("F3"));

        // ---------- 出图 ----------
        var aim = Clip("CombatRanged", "Ranged_2H_Aiming");
        var walk = Clip("MovementAdvanced", "Running_HoldingRifle");
        if (aim != null) aim.SampleAnimation(vis.gameObject, aim.length * 0.5f);
        ShotGame("H_game_full_aim", 1f, 1280, 720);
        ShotGame("H_game_zoom_aim", 0.30f, 1000, 1000);
        ShotGame("H_gun_detail_aim", 0.14f, 1000, 1000);
        if (walk != null)
        {
            foreach (var tt in new float[] { 0.12f, 0.60f })
            {
                walk.SampleAnimation(vis.gameObject, tt);
                ShotGame("H_game_zoom_walk" + (tt < 0.3f ? "0" : "2"), 0.30f, 1000, 1000);
            }
        }
        if (aim != null) aim.SampleAnimation(vis.gameObject, aim.length * 0.5f);
        // 侧面（看枪是否顺手）
        ShotSide("H_side_aim", 1000, 1000);

        AssetDatabase.Refresh();
        File.WriteAllText(Path.Combine(OutDir, "gunshot_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[65c] DONE");
    }

    static void ShotGame(string tag, float k, int W, int H)
    {
        Vector3 p = pl.transform.position;
        Vector3 camPos = p + new Vector3(1f, 15f, -22f) * k;
        var go = new GameObject("GSCam"); var c = go.AddComponent<Camera>();
        c.transform.position = camPos; c.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        c.fieldOfView = 60f; c.clearFlags = main.clearFlags; c.backgroundColor = main.backgroundColor;
        c.nearClipPlane = 0.05f; c.farClipPlane = 400f; c.cullingMask = -1; c.allowHDR = false;
        Shoot(c, tag + ".png", W, H); Object.DestroyImmediate(go);
    }
    static void ShotSide(string tag, int W, int H)
    {
        Vector3 c0 = Bounds(rifle).center;
        var go = new GameObject("GSSide"); var c = go.AddComponent<Camera>();
        c.transform.position = c0 + new Vector3(2.2f, 0.9f, 0.0f);
        c.transform.rotation = Quaternion.LookRotation(c0 - c.transform.position);
        c.fieldOfView = 40f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.1f, 0.1f, 0.13f);
        c.nearClipPlane = 0.03f; c.farClipPlane = 100f;
        Shoot(c, tag + ".png", W, H); Object.DestroyImmediate(go);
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
    static string NodePath(Transform t) { string s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
    static float Longest(Bounds b) { return Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)); }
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
