// P2.5-69b：建 M_Tracer 加法材质（放 Resources，防 build 剥离）+ 静态实拍新弹道观感
using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_TracerShot
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ResMat = "Assets/_Project/Resources/M_Tracer.mat";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    [MenuItem("Tools/GUNBOND/P2.5-69b 弹道观感实拍", false, 84)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);

        // ---- 1) 建/更新加法材质 ----
        var m = AssetDatabase.LoadAssetAtPath<Material>(ResMat);
        if (m == null)
        {
            var sh = Shader.Find("Legacy Shaders/Particles/Additive");
            if (sh == null) sh = Shader.Find("Particles/Additive");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, ResMat);
            sb.AppendLine("新建 " + ResMat + " shader=" + (sh != null ? sh.name : "null"));
        }
        if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(1f, 0.9f, 0.55f, 0.85f));
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
        m.SetInt("_ZWrite", 0);
        m.renderQueue = 3000;
        EditorUtility.SetDirty(m);
        sb.AppendLine("M_Tracer ready: shader=" + m.shader.name + " renderQueue=" + m.renderQueue);

        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null, vis = null, barrelEnd = null, muzzlePt = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
            else if (t.name == "Visual_Engineer") vis = t;
            else if (t.name == "GunBarrelEnd") barrelEnd = t;
            else if (t.name == "MuzzlePoint") muzzlePt = t;
        }
        var aim = Clip("CombatRanged", "Ranged_2H_Aiming");
        if (aim != null && vis != null) aim.SampleAnimation(vis.gameObject, aim.length * 0.5f);

        // 角色朝 +X（侧对相机），枪口朝 +X
        pl.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        Vector3 from = muzzlePt != null ? muzzlePt.position : rifle.position;
        Vector3 fwd = pl.transform.forward;
        sb.AppendLine("枪口 from=" + from.ToString("F3") + " 前向=" + fwd.ToString("F3"));

        // ---- 2) 三种命中距离各画一条（贴地对齐 / 中距 / 远距）----
        float[] dists = { 6f, 14f, 30f };
        for (int i = 0; i < dists.Length; i++)
        {
            // 模拟「瞄地面」：终点落在地面上
            Vector3 end = GroundPoint(from, fwd, dists[i]);
            GunMuzzle.FlashOn(barrelEnd != null ? barrelEnd : rifle, from, end, 9999f);
            sb.AppendLine("tracer" + i + " from=" + from.ToString("F2") + " -> " + end.ToString("F2")
                + " 长=" + (end - from).magnitude.ToString("F2") + "m 落点Y=" + end.y.ToString("F2"));
            Shot("T_tracer_side" + i, -1f);
            if (i == 1) Shot("T_tracer_top1", 0.30f);
            foreach (var t in Object.FindObjectsOfType<Transform>())
                if (t.name == "ShotTracer") { var lr = t.GetComponent<LineRenderer>(); if (lr != null) sb.AppendLine("  实际 tracer: p0=" + lr.GetPosition(0).ToString("F2") + " p1=" + lr.GetPosition(1).ToString("F2") + " 宽=" + lr.widthMultiplier + " 材质=" + (lr.sharedMaterial != null ? lr.sharedMaterial.name : "null")); }
            foreach (var t in Object.FindObjectsOfType<Transform>())
                if (t.name == "ShotTracer") Object.DestroyImmediate(t.gameObject);
        }

        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        File.WriteAllText(Path.Combine(OutDir, "tracer_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[69b] DONE");
    }

    static Vector3 GroundPoint(Vector3 from, Vector3 fwd, float dist)
    {
        Vector3 target = from + fwd * dist;
        var pl = new Plane(Vector3.up, Vector3.zero);
        Ray r = new Ray(from, (target - from).normalized);
        float d;
        if (pl.Raycast(r, out d)) return r.GetPoint(d);
        return target;
    }

    static void Shot(string tag, float k)
    {
        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true)) if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
        Vector3 pos; Quaternion rot;
        if (k < 0f)
        {
            Vector3 c0 = Bounds(rifle).center + pl.transform.forward * 3.5f;
            pos = c0 + pl.transform.right * 7.5f + Vector3.up * 0.6f;
            rot = Quaternion.LookRotation(c0 - pos);
        }
        else
        {
            pos = pl.transform.position + new Vector3(1f, 15f, -22f) * k;
            rot = Quaternion.Euler(30f, 0f, 0f);
        }
        var go = new GameObject("TSCam"); var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot;
        c.fieldOfView = k < 0f ? 45f : 60f;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.06f, 0.06f, 0.08f);
        c.nearClipPlane = 0.03f; c.farClipPlane = 400f; c.cullingMask = -1; c.allowHDR = false;
        int W = 1200, H = 800;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, tag + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null;
        Object.DestroyImmediate(tex); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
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
        string p = "Assets/_Project/Art/KayKit/Anim/Rig_Medium_" + group + ".fbx";
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
        { var c = o as AnimationClip; if (c == null || c.name.StartsWith("__preview__")) continue; if (c.name == name) return c; }
        return null;
    }
}
