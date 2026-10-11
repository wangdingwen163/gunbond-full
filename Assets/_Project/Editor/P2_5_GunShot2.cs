// P2.5-65d 只读：定位旧教程枪 Player/Gun，出「隐藏/不隐藏」对照（不存盘）
using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class P2_5_GunShot2
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ArtRoot = "Assets/_Project/Art/KayKit";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    [MenuItem("Tools/GUNBOND/P2.5-65d 旧枪对照(只读)", false, 78)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null, vis = null, oldGun = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
            else if (t.name == "Visual_Engineer") vis = t;
            else if (t.name == "Gun" && t.parent != null && t.parent.name == "Player") oldGun = t;
        }
        sb.AppendLine("== 旧枪定位 ==");
        sb.AppendLine("玩家 pos=" + pl.transform.position.ToString("F3"));
        if (oldGun == null) sb.AppendLine("!! 找不到 Player/Gun");
        else
        {
            var r = oldGun.GetComponent<Renderer>();
            sb.AppendLine("Player/Gun worldPos=" + oldGun.position.ToString("F3") + " localPos=" + oldGun.localPosition.ToString("F3"));
            if (r != null) sb.AppendLine("  Renderer enabled=" + r.enabled + " center=" + r.bounds.center.ToString("F3")
                + " size=" + r.bounds.size.ToString("F3") + " mat=" + (r.sharedMaterial != null ? r.sharedMaterial.name : "null"));
            sb.AppendLine("  子物体数=" + oldGun.childCount);
            foreach (var c in oldGun.GetComponentsInChildren<Transform>(true))
                sb.AppendLine("    - " + c.name + " pos=" + c.position.ToString("F3")
                    + " 渲染器=" + (c.GetComponent<Renderer>() != null ? "有" : "无")
                    + (c.GetComponent<Renderer>() != null ? " enabled=" + c.GetComponent<Renderer>().enabled : "")
                    + (c.GetComponent<Light>() != null ? " [Light]" : "")
                    + (c.GetComponent<ParticleSystem>() != null ? " [PS]" : ""));
        }
        // 角色躯干中心参考
        var body = FindDeep(pl.transform, "Engineer_Body");
        if (body != null && body.GetComponent<Renderer>() != null)
            sb.AppendLine("躯干中心=" + body.GetComponent<Renderer>().bounds.center.ToString("F3"));

        var aim = Clip("CombatRanged", "Ranged_2H_Aiming");
        if (aim != null) aim.SampleAnimation(vis.gameObject, aim.length * 0.5f);

        if (oldGun != null) { SetRenders(oldGun, true); }
        Shot("I_oldgun_ON", 0.30f, 1000, 1000);
        if (oldGun != null) { SetRenders(oldGun, false); sb.AppendLine("已把 Player/Gun 渲染器关掉出第二张"); }
        Shot("I_oldgun_OFF", 0.30f, 1000, 1000);
        if (oldGun != null) SetRenders(oldGun, true);

        // 纯侧视（相机绕角色 90°，同高）
        ShotSide("I_side", 1000, 1000);

        AssetDatabase.Refresh();
        File.WriteAllText(Path.Combine(OutDir, "gunshot2_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[65d] DONE");
    }

    static void SetRenders(Transform t, bool on)
    { foreach (var r in t.GetComponentsInChildren<Renderer>(true)) r.enabled = on; }
    static Transform FindDeep(Transform root, string name)
    { foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t; return null; }

    static void Shot(string tag, float k, int W, int H)
    {
        var pl = GameObject.FindGameObjectWithTag("Player");
        Vector3 camPos = pl.transform.position + new Vector3(1f, 15f, -22f) * k;
        var go = new GameObject("S2Cam"); var c = go.AddComponent<Camera>();
        c.transform.position = camPos; c.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        c.fieldOfView = 60f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
        c.nearClipPlane = 0.05f; c.farClipPlane = 400f; c.cullingMask = -1; c.allowHDR = false;
        Shoot(c, tag + ".png", W, H); Object.DestroyImmediate(go);
    }
    static void ShotSide(string tag, int W, int H)
    {
        var pl = GameObject.FindGameObjectWithTag("Player");
        Vector3 c0 = pl.transform.position + Vector3.up * 1.05f;
        var go = new GameObject("S2Side"); var c = go.AddComponent<Camera>();
        c.transform.position = c0 + new Vector3(2.6f, 0.15f, 0f);
        c.transform.rotation = Quaternion.LookRotation(c0 - c.transform.position);
        c.fieldOfView = 40f; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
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
    static AnimationClip Clip(string group, string name)
    {
        string p = ArtRoot + "/Anim/Rig_Medium_" + group + ".fbx";
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
        { var c = o as AnimationClip; if (c == null || c.name.StartsWith("__preview__")) continue; if (c.name == name) return c; }
        return null;
    }
}
