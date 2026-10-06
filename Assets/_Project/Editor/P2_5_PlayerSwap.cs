// P2.5-④ 换玩家：Knight（KayKit CC0）—— 场景里的 Player.fbx 实例只换外观
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class P2_5_PlayerSwap
{
    const string OutDir     = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string ArtRoot    = "Assets/_Project/Art/KayKit";
    const string CtrlFolder = "Assets/_Project/Art/KayKit/Controllers";
    const string KnightFbx  = ArtRoot + "/Adventurers/Knight.fbx";

    [MenuItem("Tools/GUNBOND/换玩家-Knight（P2.5-④）", false, 32)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("================ P2.5-④ 换玩家：Knight ================");

        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        sb.AppendLine("打开场景: " + scene.path + "  根对象=" + scene.rootCount);

        var pm = Object.FindObjectOfType<PlayerMovement>();
        if (pm == null) { Debug.LogError("[P2.5-④] 找不到 PlayerMovement"); return; }
        var player = pm.gameObject;
        sb.AppendLine("玩家对象: " + player.name + "  pos=" + player.transform.position.ToString("F2"));

        // 现有层级（只用来看，不删）
        sb.AppendLine("--- 现有渲染器 ---");
        foreach (var r in player.GetComponentsInChildren<Renderer>(true))
            sb.AppendLine("   " + PathOf(r.transform) + "  [" + r.GetType().Name + "] enabled=" + r.enabled);

        // 旧外观：量尺寸（跳过带 gun 的节点），再禁用
        bool first = true; Bounds ob = default; int oldN = 0;
        foreach (var r in player.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (HasGun(r.transform)) { sb.AppendLine("   [保留] " + PathOf(r.transform)); continue; }
            if (first) { ob = r.bounds; first = false; } else ob.Encapsulate(r.bounds);
            r.enabled = false; oldN++;
        }
        sb.AppendLine("旧外观禁用 " + oldN + " 个渲染器   bounds size=" + ob.size.ToString("F2"));

        // 控制器
        var ctrl = MakeCtrl(sb);

        // 挂 Knight
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(KnightFbx);
        if (model == null) { Debug.LogError("[P2.5-④] 找不到 " + KnightFbx); return; }
        var vis = (GameObject)Object.Instantiate(model, player.transform);
        vis.name = "Visual_Knight";
        vis.transform.localPosition = Vector3.zero;
        vis.transform.localRotation = Quaternion.identity;
        vis.transform.localScale = Vector3.one;
        FixTex(vis, "knight", ArtRoot + "/Adventurers", sb);

        Bounds vb = UnionBounds(vis);
        float scl = (vb.size.y > 1e-4f) ? (ob.size.y / vb.size.y) : 1f;
        vis.transform.localScale = Vector3.one * scl;
        Bounds vb2 = UnionBounds(vis);
        vis.transform.position += new Vector3(ob.center.x - vb2.center.x, ob.min.y - vb2.min.y, ob.center.z - vb2.center.z);
        sb.AppendLine("Knight 原始高 " + vb.size.y.ToString("F3") + " -> 缩放 " + scl.ToString("F3"));

        // Animator 落模型根；移除根上的旧 Animator
        var rootAn = player.GetComponent<Animator>();
        if (rootAn != null) { Object.DestroyImmediate(rootAn); sb.AppendLine("移除玩家根上的旧 Animator（Player.fbx 自带）"); }
        var an = vis.GetComponent<Animator>();
        if (an == null) an = vis.AddComponent<Animator>();
        an.runtimeAnimatorController = ctrl;
        an.applyRootMotion = false;
        sb.AppendLine("Animator 落在 " + vis.name);

        // 存场景（先存，再出图）
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("场景已保存");

        // 出图
        CaptureClose(player.transform.position, 1.6f, "swap_player_close", sb);
        if (Camera.main != null) Shot(Camera.main, "swap_player_wide.png", sb);

        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "playerswap_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[P2.5-4] DONE");
    }

    static string PathOf(Transform t)
    {
        var s = t.name;
        while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }
    static bool HasGun(Transform t)
    {
        while (t != null) { if (t.name.ToLowerInvariant().Contains("gun")) return true; t = t.parent; }
        return false;
    }
    static void FixTex(GameObject inst, string key, string dir, StringBuilder sb)
    {
        Texture2D tex = null;
        if (Directory.Exists(dir))
            foreach (var f in Directory.GetFiles(dir, "*.png"))
                if (Path2(f).Contains(key)) { tex = AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\', '/')); break; }
        if (tex == null) { sb.AppendLine("   ! 找不到 Knight 贴图"); return; }
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m == null || m.shader == null || m.shader.name.Contains("InternalError")) { m = new Material(Shader.Find("Standard")); r.sharedMaterial = m; }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white); }
        }
        sb.AppendLine("   贴图: " + tex.name);
    }
    static string Path2(string f) { return System.IO.Path.GetFileNameWithoutExtension(f).ToLowerInvariant(); }

    static AnimatorController MakeCtrl(StringBuilder sb)
    {
        string p = CtrlFolder + "/Knight_player.controller";
        AssetDatabase.DeleteAsset(p);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(p);
        ctrl.AddParameter("walk", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("die", AnimatorControllerParameterType.Trigger);
        var sm = ctrl.layers[0].stateMachine;
        var idle = sm.AddState("Idle"); var walk = sm.AddState("Walk"); var die = sm.AddState("Die");
        idle.motion = Clip("Medium", "General", "Idle_A");
        walk.motion = Clip("Medium", "MovementBasic", "Walking_A");
        die.motion  = Clip("Medium", "General", "Death_A");
        sm.defaultState = idle;
        var t1 = idle.AddTransition(walk); t1.AddCondition(AnimatorConditionMode.If, 0f, "walk"); t1.hasExitTime = false; t1.duration = 0.12f;
        var t2 = walk.AddTransition(idle); t2.AddCondition(AnimatorConditionMode.IfNot, 0f, "walk"); t2.hasExitTime = false; t2.duration = 0.12f;
        var t3 = sm.AddAnyStateTransition(die); t3.AddCondition(AnimatorConditionMode.If, 0f, "die"); t3.hasExitTime = false; t3.duration = 0.1f; t3.canTransitionToSelf = false;
        sb.AppendLine("控制器 " + p + "  idle=" + (idle.motion != null) + " walk=" + (walk.motion != null) + " die=" + (die.motion != null));
        return ctrl;
    }
    static AnimationClip Clip(string rig, string group, string name)
    {
        string p = ArtRoot + "/Anim/Rig_" + rig + "_" + group + ".fbx";
        AnimationClip loose = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
        {
            var c = o as AnimationClip; if (c == null || c.name.StartsWith("__preview__")) continue;
            if (c.name == name) return c;
            if (loose == null && c.name.ToLowerInvariant().Contains(name.ToLowerInvariant())) loose = c;
        }
        return loose;
    }
    static Bounds UnionBounds(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        return b;
    }
    static void CaptureClose(Vector3 focus, float ortho, string tag, StringBuilder sb)
    {
        var tmp = new GameObject("P2_5_CloseCam2");
        var c = tmp.AddComponent<Camera>();
        c.orthographic = true; c.orthographicSize = ortho;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.50f, 0.50f, 0.55f);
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
        var prev = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = prev;
        var pa = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
        File.WriteAllBytes(System.IO.Path.Combine(OutDir, file), tex.EncodeToPNG());
        RenderTexture.active = pa; Object.DestroyImmediate(tex); RenderTexture.ReleaseTemporary(rt);
        sb.AppendLine("  出图: " + file);
    }
}