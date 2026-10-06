// GUNBOND · P2.5-② · 修「熊走路滑行」
//
// 病根（已取证）：
//   P2_5_EnemySwap 把 Kenney 模型实例化成 Visual_Kenney（= 模型根 GO），
//   但 Animator 留在**上一层** Enemy_Bear_Kenney 上。
//   Unity 的模型动画 clip 绑定路径是**相对 Animator 所在 GO** 的，
//   → 路径变成 "Visual_Kenney/root/body"，而 clip 里写的是 "root/body" → 一条都没绑上 → 滑行。
//
// 修法（零几何改动、零代码改动风险最小）：
//   把 Animator 从根 GO **搬到模型根 Visual_Kenney** 上。相对模型根，路径天然对齐。
//   代码侧配合：EnemyHealth / EnemyAttack 的 GetComponent<Animator>() 改为「先自己再子级」。
//
// Kenney cube-pets 无 Attack/Hit/Death 动画（已实测 8 个 clip）：
//   Move  = walk   （默认态；敌人一直在追）
//   Idle  = idle   （playerdie 触发）
//   Death = static （Kenney 没有死亡动画，用「定格」；配 DeathParticles + 音效）
//
// 菜单：Tools ▸ GUNBOND ▸ P2.5-② ▸ 修复熊走路动画（并出报告）

using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class P2_5_BearWalk
{
    const string OutDir      = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    const string PrefabPath  = "Assets/_Project/Prefabs/Enemies/Enemy_Bear_Kenney.prefab";
    const string FbxPath     = "Assets/_Project/Art/Kenney/cube-pets/animal-polar.fbx";
    const string CtrlPath    = "Assets/_Project/Art/Kenney/cube-pets/polar_enemy.controller";
    const string VisualName  = "Visual_Kenney";

    [MenuItem("Tools/GUNBOND/P2.5-②/修复熊走路动画（并出报告）", false, 40)]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=============== P2.5-② 熊走路动画修复 ===============");
        sb.AppendLine("时间：" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("prefab: " + PrefabPath);
        sb.AppendLine("模型  : " + FbxPath);

        // ---------- 1. 模型动画循环设置（walk/idle/run 必须 Loop，否则状态播一次就定格） ----------
        sb.AppendLine("\n--- [1] 模型导入设置：Loop ---");
        var imp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (imp == null)
        {
            Debug.LogError("[P2.5-②] 找不到 ModelImporter: " + FbxPath);
            return;
        }
        var defs = imp.clipAnimations;
        if (defs == null || defs.Length == 0) defs = imp.defaultClipAnimations;
        if (defs == null || defs.Length == 0)
        {
            Debug.LogError("[P2.5-②] 该 FBX 没有 clip 定义，中止（不猜测）");
            return;
        }
        bool changed = false;
        foreach (var c in defs)
        {
            string n = (c.name ?? "").ToLowerInvariant();
            bool wantLoop = n.Contains("walk") || n.Contains("idle") || n.Contains("run");
            sb.AppendLine(string.Format("   {0,-20} loopTime {1} → {2}", c.name, c.loopTime, wantLoop));
            if (c.loopTime != wantLoop) { c.loopTime = wantLoop; changed = true; }
        }
        if (changed)
        {
            imp.clipAnimations = defs;
            imp.SaveAndReimport();
            sb.AppendLine("   已写入并 Reimport。");
        }
        else sb.AppendLine("   （无需改动）");

        // ---------- 2. 取证：clip 名 + 绑定路径 ----------
        sb.AppendLine("\n--- [2] clip 与绑定路径（证据） ---");
        var clips = new List<AnimationClip>();
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
        {
            var c = o as AnimationClip;
            if (c != null && !c.name.StartsWith("__preview__")) clips.Add(c);
        }
        clips.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
        foreach (var c in clips)
        {
            sb.AppendLine(string.Format("   {0,-20} len={1:F3}s  loop={2}  legacy={3}", c.name, c.length, c.isLooping, c.legacy));
            var paths = new SortedSet<string>();
            foreach (var b in AnimationUtility.GetCurveBindings(c)) paths.Add(b.path + " [" + b.propertyName + "]");
            foreach (var p in paths) sb.AppendLine("        " + p);
        }

        AnimationClip walk   = FindClip(clips, "walk");
        AnimationClip idle   = FindClip(clips, "idle");
        AnimationClip stand  = FindClip(clips, "static");
        sb.AppendLine(string.Format("\n   选用：Move→{0}  Idle→{1}  Death→{2}",
            walk == null ? "❌缺" : walk.name,
            idle == null ? "❌缺" : idle.name,
            stand == null ? "❌缺" : stand.name));
        if (walk == null) { Debug.LogError("[P2.5-②] 没有 walk clip，中止（不猜测）"); return; }

        // ---------- 3. 建 controller ----------
        sb.AppendLine("\n--- [3] 建 AnimatorController ---");
        if (AssetDatabase.LoadAssetAtPath<Object>(CtrlPath) != null)
        {
            AssetDatabase.DeleteAsset(CtrlPath);
            sb.AppendLine("   删除旧 controller 重建（保证幂等）");
        }
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CtrlPath);
        if (ctrl == null) { Debug.LogError("[P2.5-②] controller 创建失败"); return; }
        ctrl.AddParameter("DEA", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("playerdie", AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;
        var stMove = sm.AddState("Move", new Vector3(60, 120, 0));
        stMove.motion = walk;
        var stIdle = sm.AddState("Idle", new Vector3(260, 60, 0));
        stIdle.motion = idle != null ? (Motion)idle : walk;
        var stDead = sm.AddState("Death", new Vector3(260, 200, 0));
        stDead.motion = stand != null ? (Motion)stand : (Motion)walk;
        sm.defaultState = stMove;

        var tIdle = stMove.AddTransition(stIdle);
        tIdle.hasExitTime = false; tIdle.duration = 0.25f;
        tIdle.AddCondition(AnimatorConditionMode.If, 0f, "playerdie");
        var tDead = sm.AddAnyStateTransition(stDead);
        tDead.hasExitTime = false; tDead.duration = 0.10f;
        tDead.AddCondition(AnimatorConditionMode.If, 0f, "DEA");
        sb.AppendLine("   状态 Move / Idle / Death，参数 DEA、playerdie（与 EnemyHealth/EnemyAttack 一致）");
        EditorUtility.SetDirty(ctrl);

        // ---------- 4. 搬 Animator：根 GO → Visual_Kenney ----------
        sb.AppendLine("\n--- [4] 搬 Animator 到模型根 ---");
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
        {
            Debug.LogError("[P2.5-②] 找不到 prefab: " + PrefabPath);
            return;
        }
        var root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            GameObject visual = FindDeep(root, VisualName);
            if (visual == null)
            {
                Debug.LogError("[P2.5-②] prefab 里找不到子物体 '" + VisualName + "'，中止");
                return;
            }
            sb.AppendLine("   模型根 = " + GetPath(root, visual.transform) +
                          "   localScale=" + visual.transform.localScale);

            var oldAnim = root.GetComponent<Animator>();
            if (oldAnim != null)
            {
                sb.AppendLine("   移除根上的旧 Animator（controller=" +
                    (oldAnim.runtimeAnimatorController != null ? oldAnim.runtimeAnimatorController.name : "null") +
                    " avatar=" + (oldAnim.avatar != null ? oldAnim.avatar.name : "null") + "）");
                Object.DestroyImmediate(oldAnim, true);
            }
            var a = visual.GetComponent<Animator>();
            bool added = false;
            if (a == null) { a = visual.gameObject.AddComponent<Animator>(); added = true; }
            a.runtimeAnimatorController = ctrl;
            a.avatar = null;              // Generic，无 Avatar
            a.applyRootMotion = false;    // 位移交给 NavMeshAgent
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            sb.AppendLine("   Visual_Kenney 上 Animator " + (added ? "新增" : "已存在") +
                          " → controller=" + ctrl.name + " applyRootMotion=false");

            // 顺带报告：模型根之下的路径（应与 clip 绑定路径一致）
            sb.AppendLine("   模型根下的路径：");
            foreach (Transform t in visual.transform)
                sb.AppendLine("       " + t.name + "  （其下 " + t.childCount + " 个子物体）");

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            sb.AppendLine("   prefab 已保存");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        sb.AppendLine("\n【判据】");
        sb.AppendLine("  · clip 绑定路径首段应为 'root' → 相对 Visual_Kenney 正好对齐");
        sb.AppendLine("  · 若路径为空/异常，说明该 FBX 动画不是节点级，需另想办法");
        sb.AppendLine("  · 生效要在 Play 里看：熊四腿摆动 = 修好");

        Debug.Log(sb.ToString());
        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "bearwalk_report.txt"), sb.ToString(), new UTF8Encoding(false));
    }

    // ============================================================ 姿态采样验证
    // 不看图也能证：
    //   ① clip 本身有腿动作 → walk.SampleAnimation(root, t) 后腿角度随 t 变
    //   ② Animator 真的绑上了 → animator.Play("Move",0,t) + Update 后腿角度随 t 变
    //   两条都成，说明「搬 Animator」生效；只在 ① 成说明绑定仍未对齐。
    [MenuItem("Tools/GUNBOND/P2.5-②/验证：采样走路姿态", false, 41)]
    public static void Probe()
    {
        var sb = new StringBuilder();
        sb.AppendLine("=============== P2.5-② 走路姿态采样验证 ===============");
        sb.AppendLine("时间：" + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) { Debug.LogError("[P2.5-②] 找不到 prefab"); return; }
        var inst = Object.Instantiate(prefab);
        try
        {
            GameObject visual = FindDeep(inst, VisualName);
            if (visual == null) { Debug.LogError("[P2.5-②] 找不到 " + VisualName); return; }

            var anim = inst.GetComponentInChildren<Animator>(true);
            sb.AppendLine("Animator 所在：" + (anim == null ? "❌null" : anim.gameObject.name +
                "  controller=" + (anim.runtimeAnimatorController != null ? anim.runtimeAnimatorController.name : "null")));

            string[] legs = { "leg-front-left", "leg-front-right", "leg-back-left", "leg-back-right" };
            var lt = new Transform[legs.Length];
            for (int i = 0; i < legs.Length; i++)
            {
                var g = FindDeep(visual, legs[i]);
                lt[i] = g != null ? g.transform : null;
            }

            var clips = new List<AnimationClip>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(FbxPath))
            {
                var c = o as AnimationClip;
                if (c != null && !c.name.StartsWith("__preview__")) clips.Add(c);
            }
            var walk = FindClip(clips, "walk");
            var stand = FindClip(clips, "static");

            // ---- ① 直接采样 clip ----
            sb.AppendLine("\n[①] clip 直接采样（walk.SampleAnimation）—— 腿的 localEulerAngles.z");
            DumpSamples(sb, walk, visual, lt, legs, true);
            sb.AppendLine("    对照：static 采样");
            DumpSamples(sb, stand, visual, lt, legs, false);

            // ---- ② 走 Animator + Controller ----
            sb.AppendLine("\n[②] 走 Animator.Play(\"Move\") + Update —— 腿的 localEulerAngles.z");
            if (anim == null)
            {
                sb.AppendLine("    ⚠️ 无 Animator，跳过");
            }
            else
            {
                anim.applyRootMotion = false;
                for (int k = 0; k <= 8; k++)
                {
                    float t = k / 8f;
                    anim.Play("Move", 0, t);
                    anim.Update(1e-5f);
                    sb.AppendLine("    t=" + t.ToString("F3") + "   " + LegLine(lt) +
                                  "   root.y=" + Fmt(visual.transform.Find("root")));
                }
            }

            sb.AppendLine("\n【判据】");
            sb.AppendLine("  · [①] 数值随 t 变化 → clip 本身有腿动作");
            sb.AppendLine("  · [②] 数值随 t 变化 → Animator/Controller 绑定成功（这就是本次修复的目标）");
            sb.AppendLine("  · [②] 全为同一个值 → 绑定仍未对齐，需另想办法");
        }
        finally
        {
            Object.DestroyImmediate(inst);
        }

        Debug.Log(sb.ToString());
        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "bearwalk_probe.txt"), sb.ToString(), new UTF8Encoding(false));
    }

    static void DumpSamples(StringBuilder sb, AnimationClip c, GameObject root, Transform[] lt, string[] names, bool verbose)
    {
        if (c == null) { sb.AppendLine("    ❌ 没有该 clip"); return; }
        for (int k = 0; k <= 4; k++)
        {
            float t = k / 4f * Mathf.Max(0.0001f, c.length);
            c.SampleAnimation(root, t);
            sb.AppendLine("    t=" + t.ToString("F3") + "s  " + LegLine(lt) + "   root.y=" + Fmt(root.transform.Find("root")));
        }
    }

    static string LegLine(Transform[] lt)
    {
        var s = new StringBuilder();
        for (int i = 0; i < lt.Length; i++)
        {
            if (lt[i] == null) { s.Append((i > 0 ? " | " : "") + "?"); continue; }
            var e = lt[i].localEulerAngles;
            var p = lt[i].localPosition;
            s.Append((i > 0 ? " | " : "") + string.Format("r({0:F1},{1:F1},{2:F1}) p({3:F3},{4:F3},{5:F3})", e.x, e.y, e.z, p.x, p.y, p.z));
        }
        return s.ToString();
    }

    static string Fmt(Transform t)
    {
        return t == null ? "?" : t.localPosition.y.ToString("F3");
    }

    static AnimationClip FindClip(List<AnimationClip> clips, string key)
    {
        foreach (var c in clips)
            if (c.name.ToLowerInvariant().Contains(key)) return c;
        return null;
    }

    static GameObject FindDeep(GameObject root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t.gameObject;
        return null;
    }

    static string GetPath(GameObject root, Transform t)
    {
        var s = t.name;
        while (t.parent != null && t.parent != root.transform) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }
}
