// P2.5-③ 换敌人：骷髅三态（快/肉/大）—— 克隆现有 prefab 当模板，只换外观 + 接动画
// 铁律：先接新资产 → 验证 → 再断旧引用 → 最后才删文件。本工具只「禁用」旧渲染器，旧 prefab 不动。
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class P2_5_SkeletonSwap
{
    const string OutDir     = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string ArtRoot    = "Assets/_Project/Art/KayKit";
    const string OutFolder  = "Assets/_Project/Prefabs/Enemies";
    const string CtrlFolder = "Assets/_Project/Art/KayKit/Controllers";

    class Spec
    {
        public string label, template, model, rig, walk, idle, death, outPrefab;
        public EnemyKind kind;
    }

    static readonly Spec[] Specs = new[]
    {
        new Spec{ label="快·小兵", kind=EnemyKind.Bunny,
            template="Assets/_Imported/Prefabs/Enemies/Zombunny.prefab", model="Skeleton_Minion",
            rig="Medium", walk="Walking_A", idle="Idle_A", death="Death_A",
            outPrefab=OutFolder+"/Enemy_Fast_SkeletonMinion.prefab" },
        new Spec{ label="肉·勇士", kind=EnemyKind.Bear,
            template="Assets/_Imported/Prefabs/Enemies/ZomBear.prefab", model="Skeleton_Warrior",
            rig="Medium", walk="Walking_A", idle="Idle_A", death="Death_A",
            outPrefab=OutFolder+"/Enemy_Tank_SkeletonWarrior.prefab" },
        new Spec{ label="大·魔像", kind=EnemyKind.Elephant,
            template="Assets/_Imported/Prefabs/Enemies/Hellephant.prefab", model="Skeleton_Golem",
            rig="Large", walk="Walking_A", idle="Idle_A", death="Death_A",
            outPrefab=OutFolder+"/Enemy_Big_SkeletonGolem.prefab" },
    };

    [MenuItem("Tools/GUNBOND/换敌人-骷髅三态（P2.5-③）", false, 31)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var scenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
        var opened = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        sb.AppendLine("打开场景: " + opened.path + "  根对象=" + opened.rootCount);
        sb.AppendLine("================ P2.5-③ 换敌人：骷髅三态 ================");

        // ---------- 1) 动画 fbx：设 Loop（走/待机循环，死亡不循环）----------
        SetLoop(ArtRoot + "/Anim/Rig_Medium_MovementBasic.fbx", n => true, sb);
        SetLoop(ArtRoot + "/Anim/Rig_Large_MovementBasic.fbx",  n => true, sb);
        SetLoop(ArtRoot + "/Anim/Rig_Medium_General.fbx", n => n.ToLowerInvariant().Contains("idle"), sb);
        SetLoop(ArtRoot + "/Anim/Rig_Large_General.fbx",  n => n.ToLowerInvariant().Contains("idle"), sb);
        AssetDatabase.Refresh();

        if (!AssetDatabase.IsValidFolder(CtrlFolder))
            AssetDatabase.CreateFolder(ArtRoot, "Controllers");

        var made = new Dictionary<EnemyKind, GameObject>();
        var live = new List<GameObject>();

        foreach (var s in Specs)
        {
            sb.AppendLine("\n---- " + s.label + " : " + s.model + " ----");
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(s.template);
            var model    = AssetDatabase.LoadAssetAtPath<GameObject>(ArtRoot + "/Skeletons/" + s.model + ".fbx");
            if (template == null) { sb.AppendLine("  X 模板缺失 " + s.template); continue; }
            if (model == null)    { sb.AppendLine("  X 模型缺失 " + s.model); continue; }

            // 控制器
            var ctrl = MakeCtrl(s, sb);

            // 克隆模板
            var go = (GameObject)Object.Instantiate(template);
            go.name = Path.GetFileNameWithoutExtension(s.outPrefab);
            go.transform.position = Vector3.zero;
            go.transform.rotation = Quaternion.identity;

            // 旧外观：量尺寸后禁用（不删）
            Bounds ob = default; bool first = true; int oldN = 0;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                if (first) { ob = r.bounds; first = false; } else ob.Encapsulate(r.bounds);
                r.enabled = false; oldN++;
            }
            sb.AppendLine("  旧外观渲染器 " + oldN + " 个  bounds size=" + ob.size.ToString("F2"));

            // 挂新外观
            var vis = (GameObject)Object.Instantiate(model, go.transform);
            vis.name = "Visual_" + s.model;
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;
            vis.transform.localScale = Vector3.one;

            Bounds vb = UnionBounds(vis);
            float scl = (vb.size.y > 1e-4f) ? (ob.size.y / vb.size.y) : 1f;
            vis.transform.localScale = Vector3.one * scl;
            Bounds vb2 = UnionBounds(vis);
            vis.transform.position += new Vector3(ob.center.x - vb2.center.x,
                                                   ob.min.y    - vb2.min.y,
                                                   ob.center.z - vb2.center.z);
            sb.AppendLine("  模型原始高 " + vb.size.y.ToString("F3") + " -> 缩放 " + scl.ToString("F3"));

            var rootAn = go.GetComponent<Animator>();
            if (rootAn != null) { Object.DestroyImmediate(rootAn); sb.AppendLine("  移除根上旧 Animator（否则 EnemyHealth 会拿到旧的）"); }

            // Animator 落在「模型根」
            var an = vis.GetComponent<Animator>();
            if (an == null) an = vis.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl;
            an.applyRootMotion = false;

            // 显式种类标记
            var tag = go.GetComponent<EnemyKindTag>();
            if (tag == null) tag = go.AddComponent<EnemyKindTag>();
            tag.kind = s.kind;
            sb.AppendLine("  EnemyKindTag.kind = " + tag.kind);

            // 存 prefab
            var saved = PrefabUtility.SaveAsPrefabAsset(go, s.outPrefab);
            sb.AppendLine("  新 prefab: " + s.outPrefab + "  ok=" + (saved != null));
            if (saved != null) made[s.kind] = saved;
            live.Add(go);
        }

        // ---------- 2) 三态并排出图 ----------
        if (live.Count == 3)
        {
            float[] xs = { -2.1f, 0f, 2.3f };
            for (int i = 0; i < 3; i++) live[i].transform.position = new Vector3(xs[i], 0f, 4f);
            Capture(Camera.main, "swap_skeletons_wide", sb);
            CaptureClose(new Vector3(0f, 0f, 4f), 3.1f, "swap_skeletons_close", sb);
        }
        foreach (var g in live) Object.DestroyImmediate(g);

        // ---------- 3) 刷怪器改指 ----------
        int swapped = 0;
        foreach (var sp in Object.FindObjectsOfType<EnemySpawner>(true))
        {
            if (sp.enemy == null) continue;
            var t = sp.enemy.GetComponent<EnemyKindTag>();
            EnemyKind k = (t != null) ? t.kind : Detect(sp.enemy.name);
            GameObject np;
            if (!made.TryGetValue(k, out np)) { sb.AppendLine("  [跳过] " + sp.name + " kind=" + k); continue; }
            sb.AppendLine("  刷怪器 " + sp.name + "  " + sp.enemy.name + " -> " + np.name + "  (间隔 " + sp.spawnInterval + "s)");
            Undo.RecordObject(sp, "P2.5-3 swap enemy");
            sp.enemy = np;
            EditorUtility.SetDirty(sp);
            swapped++;
        }
        sb.AppendLine("\n已改刷怪器数 = " + swapped);

        // ---------- 4) 存场景 ----------
        var sc = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc);
        sb.AppendLine("场景已保存: " + sc.path);

        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "skeletonswap_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[P2.5-3] DONE");
    }

    static EnemyKind Detect(string n)
    {
        n = n.ToLowerInvariant();
        if (n.Contains("bear")) return EnemyKind.Bear;
        if (n.Contains("elephant") || n.Contains("helle")) return EnemyKind.Elephant;
        return EnemyKind.Bunny;
    }

    static AnimatorController MakeCtrl(Spec s, StringBuilder sb)
    {
        string p = CtrlFolder + "/" + s.model + "_enemy.controller";
        AssetDatabase.DeleteAsset(p);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(p);
        ctrl.AddParameter("DEA", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("playerdie", AnimatorControllerParameterType.Trigger);
        var sm = ctrl.layers[0].stateMachine;

        var move  = sm.AddState("Move");
        var idle  = sm.AddState("Idle");
        var death = sm.AddState("Death");
        move.motion  = Clip(s.rig, "MovementBasic", s.walk);
        idle.motion  = Clip(s.rig, "General", s.idle);
        death.motion = Clip(s.rig, "General", s.death);
        sm.defaultState = move;

        var t1 = move.AddTransition(death);
        t1.AddCondition(AnimatorConditionMode.If, 0f, "DEA");
        t1.hasExitTime = false; t1.duration = 0.12f;
        var t2 = move.AddTransition(idle);
        t2.AddCondition(AnimatorConditionMode.If, 0f, "playerdie");
        t2.hasExitTime = false; t2.duration = 0.25f;

        sb.AppendLine("  控制器 " + p + "  walk=" + (move.motion != null) + " idle=" + (idle.motion != null) + " death=" + (death.motion != null));
        return ctrl;
    }

    static AnimationClip Clip(string rig, string group, string name)
    {
        string p = ArtRoot + "/Anim/Rig_" + rig + "_" + group + ".fbx";
        AnimationClip loose = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
        {
            var c = o as AnimationClip;
            if (c == null || c.name.StartsWith("__preview__")) continue;
            if (c.name == name) return c;
            if (loose == null && c.name.ToLowerInvariant().Contains(name.ToLowerInvariant())) loose = c;
        }
        return loose;
    }

    static void SetLoop(string path, System.Func<string, bool> want, StringBuilder sb)
    {
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) { sb.AppendLine("  ! 无 importer: " + path); return; }
        var arr = mi.clipAnimations;
        if (arr == null || arr.Length == 0) arr = mi.defaultClipAnimations;
        if (arr == null || arr.Length == 0) { sb.AppendLine("  ! 无 clip: " + Path.GetFileName(path)); return; }
        bool changed = false;
        for (int i = 0; i < arr.Length; i++)
        {
            bool w = want(arr[i].name);
            if (arr[i].loopTime != w) { arr[i].loopTime = w; changed = true; }
        }
        if (changed) { mi.clipAnimations = arr; mi.SaveAndReimport(); sb.AppendLine("  loop 设置已改: " + Path.GetFileName(path) + " (" + arr.Length + " clips)"); }
        else sb.AppendLine("  loop 无需改: " + Path.GetFileName(path));
    }

    static Bounds UnionBounds(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static void Capture(Camera cam, string tag, StringBuilder sb)
    {
        if (cam == null) { sb.AppendLine("  ! 没有 Main Camera"); return; }
        Shot(cam, tag + "_wide.png", sb);
    }

    static void CaptureClose(Vector3 focus, float ortho, string tag, StringBuilder sb)
    {
        var tmp = new GameObject("P2_5_CloseCam");
        var c = tmp.AddComponent<Camera>();
        c.orthographic = true; c.orthographicSize = ortho;
        c.clearFlags = CameraClearFlags.SolidColor;
        c.backgroundColor = new Color(0.50f, 0.50f, 0.55f);
        float d = 6f;
        c.transform.position = focus + new Vector3(0f, d * 0.5f, -d * 0.866f);
        c.transform.rotation = Quaternion.Euler(30f, 0f, 0f);
        Shot(c, tag + ".png", sb);
        Object.DestroyImmediate(tmp);
    }

    static void Shot(Camera c, string file, StringBuilder sb)
    {
        const int W = 1600, H = 900;
        var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32);
        var prev = c.targetTexture;
        c.targetTexture = rt;
        c.Render();
        c.targetTexture = prev;
        var pa = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = pa;
        Object.DestroyImmediate(tex);
        RenderTexture.ReleaseTemporary(rt);
        sb.AppendLine("  出图: " + file);
    }
}