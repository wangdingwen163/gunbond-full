// P2.5-69：枪换深色金属材质（3 档实拍对照）+ 枪口点光加强
using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_GunMat69
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string MatDir = "Assets/_Project/Art/Generated/Materials";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    struct MatDef { public string name; public Color c; public float metal; public float gloss; public string label; }

    static readonly MatDef[] Defs = new MatDef[]
    {
        new MatDef{ name="M_Gun_Dark",      c=new Color(0.105f,0.115f,0.135f), metal=0.15f, gloss=0.25f, label="深色哑光" },
        new MatDef{ name="M_Gun_Gunmetal",  c=new Color(0.175f,0.190f,0.225f), metal=0.45f, gloss=0.50f, label="枪金属(推荐)" },
        new MatDef{ name="M_Gun_Steel",     c=new Color(0.440f,0.465f,0.520f), metal=0.85f, gloss=0.65f, label="亮钢" },
    };

    [MenuItem("Tools/GUNBOND/P2.5-69 枪换深色金属材质", false, 83)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null, vis = null, barrelEnd = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
            else if (t.name == "Visual_Engineer") vis = t;
            else if (t.name == "GunBarrelEnd") barrelEnd = t;
        }
        if (rifle == null) { Debug.LogError("[69] 找不到枪"); return; }

        sb.AppendLine("== P2.5-69 枪材质 ==");
        var rends = rifle.GetComponentsInChildren<Renderer>(true);
        sb.AppendLine("枪渲染器数=" + rends.Length + " 当前材质=" + (rends.Length > 0 && rends[0].sharedMaterial != null ? rends[0].sharedMaterial.name : "null"));

        // 把角色转向相机（看得清枪）
        pl.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        var aim = Clip("CombatRanged", "Ranged_2H_Aiming");
        if (aim != null && vis != null) aim.SampleAnimation(vis.gameObject, aim.length * 0.5f);

        var made = new Material[Defs.Length];
        for (int i = 0; i < Defs.Length; i++)
        {
            string p = MatDir + "/" + Defs[i].name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                var sh = Shader.Find("Standard");
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, p);
                sb.AppendLine("  新建材质 " + p);
            }
            m.shader = Shader.Find("Standard");
            m.color = Defs[i].c;
            m.SetFloat("_Metallic", Defs[i].metal);
            m.SetFloat("_Glossiness", Defs[i].gloss);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
            EditorUtility.SetDirty(m);
            made[i] = m;

            foreach (var r in rends) r.sharedMaterial = m;
            Shot("M" + (i + 1) + "_gun_" + Defs[i].name, 0.30f, 1000, 1000);
            Shot("M" + (i + 1) + "_gun_side_" + Defs[i].name, -1f, 1000, 1000);
            sb.AppendLine("  [" + Defs[i].label + "] color=" + Defs[i].c + " metallic=" + Defs[i].metal + " gloss=" + Defs[i].gloss);
        }

        // 定稿：枪金属
        foreach (var r in rends) r.sharedMaterial = made[1];
        sb.AppendLine("定稿用: " + Defs[1].name + "（" + Defs[1].label + "）");

        // 枪口点光加强
        if (barrelEnd != null)
        {
            var lg = barrelEnd.GetComponentInChildren<Light>(true);
            if (lg != null)
            {
                sb.AppendLine("枪口点光 原: range=" + lg.range + " intensity=" + lg.intensity + " color=" + lg.color);
                lg.range = 7f; lg.intensity = 2.4f; lg.color = new Color(1f, 0.88f, 0.55f);
                sb.AppendLine("枪口点光 改: range=" + lg.range + " intensity=" + lg.intensity + " color=" + lg.color);
            }
            else sb.AppendLine("!! GunBarrelEnd 下没有 Light");
        }

        Shot("M_final_gunmetal_zoom", 0.30f, 1000, 1000);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        sb.AppendLine("场景已保存");
        File.WriteAllText(Path.Combine(OutDir, "gunmat69_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[69] DONE");
    }

    static void Shot(string tag, float k, int W, int H)
    {
        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true)) if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
        Vector3 pos; Quaternion rot;
        if (k < 0f)
        {
            Vector3 c0 = Bounds(rifle).center;
            pos = c0 + pl.transform.right * 2.4f + Vector3.up * 0.25f;
            rot = Quaternion.LookRotation(c0 - pos);
        }
        else
        {
            pos = pl.transform.position + new Vector3(1f, 15f, -22f) * k;
            rot = Quaternion.Euler(30f, 0f, 0f);
        }
        var go = new GameObject("M69Cam"); var c = go.AddComponent<Camera>();
        c.transform.position = pos; c.transform.rotation = rot;
        c.fieldOfView = k < 0f ? 42f : 60f;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.08f, 0.08f, 0.10f);
        c.nearClipPlane = 0.03f; c.farClipPlane = 400f; c.cullingMask = -1; c.allowHDR = false;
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
