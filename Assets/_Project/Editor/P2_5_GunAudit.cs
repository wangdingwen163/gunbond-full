// P2.5 只读审计：① 枪的挂点/姿势 ② 子弹光（tracer/muzzle light）真值 ③ 出实拍
//   ★ 绝不 SaveScene
using System.Collections.Generic; using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
using UnityEngine.Rendering;

public static class P2_5_GunAudit
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    static GameObject player; static Camera cam; static Vector3 camOffset, camEuler;

    [MenuItem("Tools/GUNBOND/枪-姿势与子弹光审计(只读)", false, 74)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        try { Lightmapping.giWorkflowMode = Lightmapping.GIWorkflowMode.OnDemand; } catch { }
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        cam = Camera.main; player = GameObject.FindGameObjectWithTag("Player");
        if (cam == null || player == null) { Debug.LogError("[GunAudit] 缺 相机/玩家"); return; }
        camOffset = cam.transform.position - player.transform.position;
        camEuler = cam.transform.eulerAngles;
        sb.AppendLine("== 枪·只读审计 ==");
        sb.AppendLine("玩家 pos=" + player.transform.position.ToString("F2")
            + "  相机偏移=" + camOffset.ToString("F2") + " euler=" + camEuler.ToString("F1"));

        // ---------- 1) 玩家子树里的关键件 ----------
        sb.AppendLine();
        sb.AppendLine("---- 玩家子树（只列有渲染/光照/粒子/线/动画的件）----");
        Transform gun = null, handR = null, handL = null, mount = null, vis = null;
        foreach (var t in player.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Gun_SpaceRanger_Rifle") gun = t;
            if (t.name == "handslot.r") handR = t;
            if (t.name == "handslot.l") handL = t;
            if (t.name == "GunMount") mount = t;
            if (t.name == "Visual_Engineer") vis = t;
            var r = t.GetComponent<Renderer>();
            if (r != null && !(r is ParticleSystemRenderer))
                sb.AppendLine("  [Mesh] " + NodePath(t) + "  mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null")
                    + "  wBounds=" + r.bounds.center.ToString("F2") + " size=" + r.bounds.size.ToString("F2"));
            var ps = t.GetComponent<ParticleSystem>();
            if (ps != null) sb.AppendLine("  [PS]   " + NodePath(t) + "  playing=" + ps.isPlaying + " loop=" + ps.main.loop
                + " dur=" + ps.main.duration.ToString("F2"));
            var psr = t.GetComponent<ParticleSystemRenderer>();
            if (psr != null) sb.AppendLine("        PSRenderer renderMode=" + psr.renderMode + " alignment=" + psr.alignment + " sortMode=" + psr.sortMode
                + " mat=" + (psr.sharedMaterial != null ? psr.sharedMaterial.name : "null"));
            var lr = t.GetComponent<LineRenderer>();
            if (lr != null) sb.AppendLine("  [LR]   " + NodePath(t) + "  enabled=" + lr.enabled + " 点数=" + lr.positionCount
                + " width=" + lr.widthMultiplier + " mat=" + (lr.sharedMaterial != null ? lr.sharedMaterial.name : "null"));
            var lg = t.GetComponent<Light>();
            if (lg != null) sb.AppendLine("  [Light]" + NodePath(t) + "  type=" + lg.type + " range=" + lg.range.ToString("F2")
                + " intensity=" + lg.intensity.ToString("F2") + " color=" + lg.color + " enabled=" + lg.enabled);
        }

        // ---------- 2) 枪的挂点与姿势 ----------
        sb.AppendLine();
        sb.AppendLine("---- 枪挂点/姿势 ----");
        if (gun != null)
        {
            sb.AppendLine("  枪 父链: " + Chain(gun));
            sb.AppendLine("  枪 localPos=" + gun.localPosition.ToString("F3") + " localRot=" + gun.localEulerAngles.ToString("F1") + " localScale=" + gun.localScale.ToString("F4"));
            sb.AppendLine("  枪 worldPos=" + gun.position.ToString("F3") + " worldEuler=" + gun.eulerAngles.ToString("F1"));
            sb.AppendLine("  枪 世界尺寸=" + Size(gun).ToString("F3"));
            if (mount != null) sb.AppendLine("  GunMount 父=" + mount.parent.name + " localPos=" + mount.localPosition.ToString("F3") + " localScale=" + mount.localScale.ToString("F3"));
            if (vis != null) sb.AppendLine("  Visual_Engineer lossyScale=" + vis.lossyScale.ToString("F4"));
            if (handR != null) sb.AppendLine("  handslot.r worldPos=" + handR.position.ToString("F3") + "  到枪中心=" + (handR.position - Center(gun)).magnitude.ToString("F3") + " m");
            if (handL != null) sb.AppendLine("  handslot.l worldPos=" + handL.position.ToString("F3") + "  到枪中心=" + (handL.position - Center(gun)).magnitude.ToString("F3") + " m");
            if (handR != null && handL != null)
                sb.AppendLine("  两手间距=" + (handL.position - handR.position).magnitude.ToString("F3") + " m   两手中点=" + ((handL.position + handR.position) * 0.5f).ToString("F3"));
        }
        else sb.AppendLine("  !! 找不到 Gun_SpaceRanger_Rifle");

        // ---------- 3) WeaponRuntime 上的 FX 引用 ----------
        sb.AppendLine();
        sb.AppendLine("---- WeaponRuntime 的 FX 字段（SerializedObject 读私有）----");
        var wr = player.GetComponentInChildren<WeaponRuntime>(true);
        if (wr == null) sb.AppendLine("  !! 找不到 WeaponRuntime");
        else
        {
            sb.AppendLine("  挂在: " + NodePath(wr.transform));
            var so = new SerializedObject(wr);
            foreach (var fn in new string[] { "muzzle", "muzzleLight", "line", "def" })
            {
                var p = so.FindProperty(fn);
                if (p == null) { sb.AppendLine("  " + fn + " = (无此字段)"); continue; }
                sb.AppendLine("  " + fn + " = " + PropVal(p));
            }
            sb.AppendLine("  def.aimMode=" + (wr.def != null ? wr.def.aimMode.ToString() + " fireMode=" + wr.def.fireMode.ToString() : "null"));
        }

        // ---------- 4) 实拍：空闲 / 开火那一帧 ----------
        sb.AppendLine();
        sb.AppendLine("---- 实拍 ----");
        Render("A_空闲");
        if (gun != null)
        {
            Vector3 from = gun.position;
            Vector3 aim = GroundAim(from + gun.forward * 20f);
            GunMuzzle.FlashOn(gun, from, aim, 999f);   // 999s：编辑器里不会被回收，能拍到
            sb.AppendLine("  tracer: from=" + from.ToString("F2") + " -> aim(地面)=" + aim.ToString("F2")
                + "  长度=" + (aim - from).magnitude.ToString("F2") + "m  Y 落差=" + (from.y - aim.y).ToString("F2") + "m");
            Render("B_开火tracer");
            foreach (var t in Object.FindObjectsOfType<Transform>())
                if (t.name == "ShotTracer") { var lr = t.GetComponent<LineRenderer>(); if (lr != null) sb.AppendLine("  ShotTracer 实际: p0=" + lr.GetPosition(0).ToString("F2") + " p1=" + lr.GetPosition(1).ToString("F2") + " width=" + lr.widthMultiplier); }
        }
        ShotClose("C_枪特写", gun);
        if (player != null) player.transform.position = new Vector3(0f, player.transform.position.y, 0f);

        File.WriteAllText(Path.Combine(OutDir, "gun_audit.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[GunAudit]\n" + sb.ToString());
    }

    static string PropVal(SerializedProperty p)
    {
        if (p.propertyType == SerializedPropertyType.ObjectReference)
            return p.objectReferenceValue != null ? p.objectReferenceValue.name + " (" + p.objectReferenceValue.GetType().Name + ")" : "null";
        if (p.propertyType == SerializedPropertyType.Enum) return p.enumNames[p.enumValueIndex];
        return p.ToString();
    }
    static string NodePath(Transform t) { string s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
    static string Chain(Transform t) { var l = new List<string>(); while (t != null) { l.Add(t.name); t = t.parent; } l.Reverse(); return string.Join(" > ", l.ToArray()); }
    static Bounds B(Transform t) { bool f = true; Bounds b = default(Bounds); foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { if (r == null || r is ParticleSystemRenderer) continue; if (f) { b = r.bounds; f = false; } else b.Encapsulate(r.bounds); } if (f) b = new Bounds(t.position, Vector3.one * 0.1f); return b; }
    static Vector3 Center(Transform t) { return B(t).center; }
    static Vector3 Size(Transform t) { return B(t).size; }
    static Vector3 GroundAim(Vector3 fallback) { var pl = new Plane(Vector3.up, Vector3.zero); Ray r = new Ray(cam.transform.position, (fallback - cam.transform.position).normalized); float d; if (pl.Raycast(r, out d)) return r.GetPoint(d); return fallback; }

    static void Render(string tag)
    {
        var go = new GameObject("GAuditCam"); var c = go.AddComponent<Camera>();
        c.transform.position = cam.transform.position; c.transform.rotation = Quaternion.Euler(camEuler);
        c.fieldOfView = cam.fieldOfView; c.clearFlags = cam.clearFlags; c.backgroundColor = cam.backgroundColor;
        c.nearClipPlane = 0.05f; c.farClipPlane = 300f; c.cullingMask = -1; c.allowHDR = false;
        int W = 1280, H = 720;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        c.targetTexture = rt; c.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, tag + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; c.targetTexture = null; Object.DestroyImmediate(go);
    }

    static void ShotClose(string tag, Transform gun)
    {
        if (gun == null) return;
        Vector3 c = Center(gun);
        var go = new GameObject("GAuditClose"); var cam2 = go.AddComponent<Camera>();
        cam2.transform.position = c + new Vector3(0.9f, 1.3f, -1.6f);
        cam2.transform.rotation = Quaternion.LookRotation(c - cam2.transform.position);
        cam2.fieldOfView = 40f; cam2.clearFlags = CameraClearFlags.SolidColor; cam2.backgroundColor = new Color(0.1f, 0.1f, 0.12f);
        cam2.nearClipPlane = 0.05f; cam2.farClipPlane = 100f; cam2.cullingMask = -1; cam2.allowHDR = false;
        int W = 900, H = 900;
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        cam2.targetTexture = rt; cam2.Render(); RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, tag + ".png"), tex.EncodeToPNG());
        RenderTexture.active = null; cam2.targetTexture = null; Object.DestroyImmediate(go);
    }
}
