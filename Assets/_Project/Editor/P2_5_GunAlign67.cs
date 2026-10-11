// P2.5-67 落地：① 枪管对齐射击方向(B) ② 枪口 FX/开火原点搬到真枪口 ③ 关掉遗留旧教程枪 ④ 挂 GunAimAlign
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_GunAlign67
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ArtRoot = "Assets/_Project/Art/KayKit";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    static GameObject pl; static Transform rifle, handR, handL, vis, oldGun, barrelEnd;
    static Camera main;

    [MenuItem("Tools/GUNBOND/P2.5-67 枪对齐落地(改场景)", false, 80)]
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
            else if (t.name == "GunBarrelEnd") barrelEnd = t;
            else if (t.name == "Gun" && t.parent != null && t.parent.name == "Player") oldGun = t;
        }
        sb.AppendLine("== P2.5-67 枪对齐落地 ==");
        sb.AppendLine("找到: rifle=" + (rifle != null) + " handR=" + (handR != null) + " handL=" + (handL != null)
            + " vis=" + (vis != null) + " GunBarrelEnd=" + (barrelEnd != null) + " oldGun=" + (oldGun != null));
        if (rifle == null || handR == null || handL == null) { Debug.LogError("[67] 缺件"); return; }

        var aim = Clip("CombatRanged", "Ranged_2H_Aiming");
        if (aim != null && vis != null) aim.SampleAnimation(vis.gameObject, aim.length * 0.5f);

        // ---- ① 枪管轴对齐角色前向 ----
        Vector3 fwd = pl.transform.forward; fwd.y = 0f; fwd.Normalize();
        rifle.rotation = Quaternion.FromToRotation(rifle.up, fwd) * rifle.rotation;
        Vector3 mid = (handR.position + handL.position) * 0.5f;
        rifle.position += mid - Bounds(rifle).center;
        sb.AppendLine("① 枪管·前向夹角=" + Vector3.Angle(rifle.up, fwd).ToString("F2") + "°  |中-两手中点|="
            + (Bounds(rifle).center - mid).magnitude.ToString("F4"));
        sb.AppendLine("   右/左 到手枪轴垂距=" + Perp(handR.position) + "/" + Perp(handL.position)
            + "  枪世界尺寸=" + Bounds(rifle).size.ToString("F3"));

        // ---- ② 枪口点（枪管轴最前端的支撑点）----
        var b = Bounds(rifle); Vector3 ax = rifle.up.normalized;
        float half = Mathf.Abs(ax.x) * b.extents.x + Mathf.Abs(ax.y) * b.extents.y + Mathf.Abs(ax.z) * b.extents.z;
        Vector3 muzzle = b.center + ax * half;
        sb.AppendLine("② 枪口点=" + muzzle.ToString("F3") + "（离枪中心 " + half.ToString("F3") + "m）");
        sb.AppendLine("   枪口离玩家=" + (muzzle - pl.transform.position).magnitude.ToString("F3") + "m  高度=" + muzzle.y.ToString("F3"));

        // ---- ②b 把 GunBarrelEnd（含 WeaponRuntime/点光/粒子）搬到这里 ----
        if (barrelEnd != null)
        {
            sb.AppendLine("   搬前 GunBarrelEnd worldPos=" + barrelEnd.position.ToString("F3") + " 父=" + (barrelEnd.parent != null ? barrelEnd.parent.name : "null"));
            barrelEnd.SetParent(rifle, true);
            barrelEnd.position = muzzle;
            barrelEnd.rotation = Quaternion.LookRotation(ax, Vector3.up);
            sb.AppendLine("   搬后 父=" + (barrelEnd.parent != null ? barrelEnd.parent.name : "null")
                + " worldPos=" + barrelEnd.position.ToString("F3") + " forward=" + barrelEnd.forward.ToString("F3")
                + "（应≈枪管轴 " + ax.ToString("F3") + "）");
        }
        else sb.AppendLine("   !! 没找到 GunBarrelEnd");

        // ---- ③ 关掉遗留的旧教程枪 ----
        if (oldGun != null)
        {
            int n = 0;
            foreach (var r in oldGun.GetComponentsInChildren<Renderer>(true)) { if (r.enabled) { r.enabled = false; n++; } }
            sb.AppendLine("③ 旧教程枪 Player/Gun：关掉渲染器 " + n + " 个（位置 y=" + oldGun.position.y.ToString("F3") + "，贴地遗留物）");
        }
        else sb.AppendLine("③ 没找到旧枪（可能已清）");

        // ---- ④ 挂 GunAimAlign ----
        var ga = rifle.GetComponent<GunAimAlign>();
        if (ga == null) ga = rifle.gameObject.AddComponent<GunAimAlign>();
        ga.barrelLocal = Vector3.up;
        ga.aimRef = pl.transform;
        sb.AppendLine("④ GunAimAlign 已挂（barrelLocal=up, aimRef=Player）");

        // ---- 出图 ----
        ShotGame("K_aim_zoom", 0.30f, 1000, 1000);
        ShotGame("K_aim_full", 1.0f, 1280, 720);
        ShotSide("K_aim_side", 1000, 1000);
        var walk = Clip("MovementAdvanced", "Running_HoldingRifle");
        if (walk != null && vis != null)
        {
            walk.SampleAnimation(vis.gameObject, 0.36f);
            ShotGame("K_walk_zoom", 0.30f, 1000, 1000);
        }
        if (aim != null) aim.SampleAnimation(vis.gameObject, aim.length * 0.5f);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        sb.AppendLine("场景已保存");
        File.WriteAllText(Path.Combine(OutDir, "gunalign67_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[67] DONE");
    }

    static string Perp(Vector3 p)
    { var b = Bounds(rifle); Vector3 ax = rifle.up.normalized; Vector3 v = p - b.center; return (v - Vector3.Dot(v, ax) * ax).magnitude.ToString("F3"); }

    static void ShotGame(string tag, float k, int W, int H)
    {
        Vector3 camPos = pl.transform.position + new Vector3(1f, 15f, -22f) * k;
        var go = new GameObject("K1Cam"); var c = go.AddComponent<Camera>();
        c.transform.position = camPos; c.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        c.fieldOfView = 60f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.08f, 0.08f, 0.10f);
        c.nearClipPlane = 0.05f; c.farClipPlane = 400f; c.cullingMask = -1; c.allowHDR = false;
        Shoot(c, tag + ".png", W, H); Object.DestroyImmediate(go);
    }
    static void ShotSide(string tag, int W, int H)
    {
        Vector3 c0 = Bounds(rifle).center;
        var go = new GameObject("K1Side"); var c = go.AddComponent<Camera>();
        c.transform.position = c0 + pl.transform.right * 2.4f + Vector3.up * 0.3f;
        c.transform.rotation = Quaternion.LookRotation(c0 - c.transform.position);
        c.fieldOfView = 42f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.08f, 0.08f, 0.10f);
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
