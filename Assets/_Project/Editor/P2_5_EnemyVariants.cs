// P2.5-⑨ 敌人外观变体（纯视觉，数值不变）：快=Minion|Rogue  肉=Warrior|Mage|Necromancer  大=Golem
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_EnemyVariants
{
    const string OutDir    = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string ArtRoot   = "Assets/_Project/Art/KayKit";
    const string PrefabDir = "Assets/_Project/Prefabs/Enemies";

    class Spec { public string model, template, basePrefab, outName; public EnemyKind kind; }

    static readonly Spec[] Specs = new[]
    {
        new Spec{ model="Skeleton_Rogue", template="Assets/_Imported/Prefabs/Enemies/Zombunny.prefab",
                  basePrefab=PrefabDir+"/Enemy_Fast_SkeletonMinion.prefab", outName="Enemy_Fast_SkeletonRogue", kind=EnemyKind.Bunny },
        new Spec{ model="Skeleton_Mage", template="Assets/_Imported/Prefabs/Enemies/ZomBear.prefab",
                  basePrefab=PrefabDir+"/Enemy_Tank_SkeletonWarrior.prefab", outName="Enemy_Tank_SkeletonMage", kind=EnemyKind.Bear },
        new Spec{ model="Necromancer", template="Assets/_Imported/Prefabs/Enemies/ZomBear.prefab",
                  basePrefab=PrefabDir+"/Enemy_Tank_SkeletonWarrior.prefab", outName="Enemy_Tank_Necromancer", kind=EnemyKind.Bear },
    };

    [MenuItem("Tools/GUNBOND/敌人外观变体（P2.5-⑨）", false, 34)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("================ P2.5-9 enemy variants ================");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        sb.AppendLine("scene: " + scene.path + " roots=" + scene.rootCount);

        var made = new Dictionary<string, GameObject>();
        foreach (var s in Specs)
        {
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(s.template);
            var model    = AssetDatabase.LoadAssetAtPath<GameObject>(ArtRoot + "/Skeletons/" + s.model + ".fbx");
            var basePf   = AssetDatabase.LoadAssetAtPath<GameObject>(s.basePrefab);
            if (template == null || model == null || basePf == null) { sb.AppendLine("  X missing " + s.outName); continue; }

            AnimatorController ctrl = null;
            foreach (var a in basePf.GetComponentsInChildren<Animator>(true)) ctrl = a.runtimeAnimatorController as AnimatorController;
            sb.AppendLine("");
            sb.AppendLine("---- " + s.outName + " reuse ctrl=" + (ctrl != null ? ctrl.name : "NULL"));

            var go = (GameObject)Object.Instantiate(template);
            go.name = s.outName; go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;

            bool first = true; Bounds ob = default; int oldN = 0;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (first) { ob = r.bounds; first = false; } else ob.Encapsulate(r.bounds);
                r.enabled = false; oldN++;
            }
            sb.AppendLine("  oldRenderers=" + oldN + " refHeight=" + ob.size.y.ToString("F3"));

            var vis = (GameObject)Object.Instantiate(model, go.transform);
            vis.name = "Visual_" + s.model;
            vis.transform.localPosition = Vector3.zero; vis.transform.localRotation = Quaternion.identity; vis.transform.localScale = Vector3.one;
            FixTex(vis, s.model, sb);
            Bounds vb = UnionBounds(vis);
            float scl = (vb.size.y > 1e-4f) ? (ob.size.y / vb.size.y) : 1f;
            vis.transform.localScale = Vector3.one * scl;
            Bounds vb2 = UnionBounds(vis);
            vis.transform.position += new Vector3(ob.center.x - vb2.center.x, ob.min.y - vb2.min.y, ob.center.z - vb2.center.z);
            sb.AppendLine("  modelH=" + vb.size.y.ToString("F3") + " -> scale=" + scl.ToString("F3"));

            var rootAn = go.GetComponent<Animator>();
            if (rootAn != null) Object.DestroyImmediate(rootAn);
            var an = vis.GetComponent<Animator>(); if (an == null) an = vis.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl; an.applyRootMotion = false;

            var tag = go.GetComponent<EnemyKindTag>(); if (tag == null) tag = go.AddComponent<EnemyKindTag>();
            tag.kind = s.kind;

            var clip = FindClip("Rig_Medium_MovementBasic", "Walking_A");
            if (clip != null)
            {
                clip.SampleAnimation(vis, 0f); var s0 = Snap(vis);
                clip.SampleAnimation(vis, clip.length * 0.5f); var s1 = Snap(vis);
                sb.AppendLine("  BIND-CHECK delta=" + Diff(s0, s1).ToString("F1") + " clip=" + clip.name);
            }

            var saved = PrefabUtility.SaveAsPrefabAsset(go, PrefabDir + "/" + s.outName + ".prefab");
            sb.AppendLine("  saved " + s.outName + " ok=" + (saved != null) + " kind=" + s.kind);
            if (saved != null) made[s.outName] = saved;
            Object.DestroyImmediate(go);
        }

        sb.AppendLine("");
        sb.AppendLine("---- spawners ----");
        int n = 0;
        foreach (var sp in Object.FindObjectsOfType<EnemySpawner>(true))
        {
            if (sp.enemy == null) continue;
            var t = sp.enemy.GetComponent<EnemyKindTag>();
            EnemyKind k = (t != null) ? t.kind : EnemyKind.Bunny;
            var list = new List<GameObject>();
            if (k == EnemyKind.Bunny && made.ContainsKey("Enemy_Fast_SkeletonRogue")) list.Add(made["Enemy_Fast_SkeletonRogue"]);
            if (k == EnemyKind.Bear)
            {
                if (made.ContainsKey("Enemy_Tank_SkeletonMage")) list.Add(made["Enemy_Tank_SkeletonMage"]);
                if (made.ContainsKey("Enemy_Tank_Necromancer")) list.Add(made["Enemy_Tank_Necromancer"]);
            }
            Undo.RecordObject(sp, "P2.5-9 variants");
            sp.variants = list.ToArray();
            EditorUtility.SetDirty(sp);
            sb.AppendLine("  " + sp.name + " kind=" + k + " base=" + sp.enemy.name + " variants=" + list.Count + " [" + string.Join(",", list.ConvertAll(x => x.name).ToArray()) + "]");
            n++;
        }
        sb.AppendLine("spawners set = " + n);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved");

        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "variants_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[P2.5-9] DONE");
    }

    static AnimationClip FindClip(string rigFile, string name)
    {
        string p = ArtRoot + "/Anim/" + rigFile + ".fbx";
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
        { var c = o as AnimationClip; if (c != null && !c.name.StartsWith("__preview__") && c.name == name) return c; }
        return null;
    }
    static void FixTex(GameObject inst, string key, StringBuilder sb)
    {
        Texture2D tex = null;
        string dir = ArtRoot + "/Skeletons";
        if (Directory.Exists(dir))
        {
            foreach (var f in Directory.GetFiles(dir, "*.png"))
            { string nm = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
              if (nm == key.ToLowerInvariant() + "_texture") { tex = AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\','/')); break; } }
            if (tex == null) foreach (var f in Directory.GetFiles(dir, "*.png"))
            { if (Path.GetFileName(f).ToLowerInvariant().Contains("skeleton")) { tex = AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\','/')); break; } }
        }
        if (tex == null) { sb.AppendLine("  ! no texture"); return; }
        sb.AppendLine("  tex=" + tex.name);
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m == null || m.shader == null || m.shader.name.Contains("InternalError")) { m = new Material(Shader.Find("Standard")); r.sharedMaterial = m; }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white); }
        }
    }
    static float[] Snap(GameObject go)
    {
        var ts = go.GetComponentsInChildren<Transform>(true);
        var v = new float[ts.Length * 6];
        for (int i = 0; i < ts.Length; i++)
        { var e = ts[i].localEulerAngles; var p = ts[i].localPosition;
          v[i*6]=e.x; v[i*6+1]=e.y; v[i*6+2]=e.z; v[i*6+3]=p.x; v[i*6+4]=p.y; v[i*6+5]=p.z; }
        return v;
    }
    static float Diff(float[] a, float[] b)
    { int n = Mathf.Min(a.Length, b.Length); float d = 0; for (int i = 0; i < n; i++) d += Mathf.Abs(a[i] - b[i]); return d; }
    static Bounds UnionBounds(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        return b;
    }
}