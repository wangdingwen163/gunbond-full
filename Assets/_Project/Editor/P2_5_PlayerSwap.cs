// P2.5-⑤ 玩家换 Ranger（KayKit CC0）+ 枪挂 handslot.r（3 种朝向出图对比）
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
    const string CharName   = "Engineer";
    const string GunName    = "SpaceRanger_Rifle";

    [MenuItem("Tools/GUNBOND/换玩家-Ranger+挂枪（P2.5-⑤）", false, 33)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("================ P2.5-⑤ 玩家 Ranger + 挂枪 ================");
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        sb.AppendLine("场景: " + scene.path + " 根对象=" + scene.rootCount);

        var pm = Object.FindObjectOfType<PlayerMovement>();
        if (pm == null) { Debug.LogError("[P2.5-⑤] 找不到 PlayerMovement"); return; }
        var player = pm.gameObject;
        sb.AppendLine("玩家: " + player.name);

        // 0) 清掉上一次的 Visual_*
        var kill = new List<GameObject>();
        foreach (Transform c in player.transform) if (c.name.StartsWith("Visual_")) kill.Add(c.gameObject);
        foreach (var g in kill) { sb.AppendLine("  移除旧外观 " + g.name); Object.DestroyImmediate(g); }

        // 1) 参考尺寸 = 原始 Player.fbx 身体（排除 Visual_* / gun）
        bool first = true; Bounds ob = default; int oldN = 0;
        foreach (var r in player.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (IsUnderVisualOrGun(r.transform)) continue;
            if (first) { ob = r.bounds; first = false; } else ob.Encapsulate(r.bounds);
            r.enabled = false; oldN++;
        }
        sb.AppendLine("  原始身体渲染器 " + oldN + " 个，参考高 " + ob.size.y.ToString("F3"));

        // 2) 控制器
        SetLoop(ArtRoot + "/Anim/Rig_Medium_CombatRanged.fbx", n => n.Contains("Aiming") || n.Contains("Shooting") || n.Contains("Idle"), sb);
        SetLoop(ArtRoot + "/Anim/Rig_Medium_MovementAdvanced.fbx", n => n.Contains("HoldingRifle") || n.Contains("HoldingBow"), sb);
        AssetDatabase.Refresh();
        var ctrl = MakeCtrl(sb);

        // 3) 挂 Ranger
        string charPath = ArtRoot + "/Adventurers/" + CharName + ".fbx";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(charPath);
        if (model == null) { Debug.LogError("[P2.5-⑤] 缺 " + charPath); return; }
        var vis = (GameObject)Object.Instantiate(model, player.transform);
        vis.name = "Visual_" + CharName;
        vis.transform.localPosition = Vector3.zero; vis.transform.localRotation = Quaternion.identity; vis.transform.localScale = Vector3.one;
        FixTex(vis, CharName.ToLowerInvariant(), ArtRoot + "/Adventurers", sb);
        Bounds vb = UnionBounds(vis);
        float scl = (vb.size.y > 1e-4f) ? (ob.size.y / vb.size.y) : 1f;
        vis.transform.localScale = Vector3.one * scl;
        Bounds vb2 = UnionBounds(vis);
        vis.transform.position += new Vector3(ob.center.x - vb2.center.x, ob.min.y - vb2.min.y, ob.center.z - vb2.center.z);
        sb.AppendLine("  Ranger 原始高 " + vb.size.y.ToString("F3") + " -> 缩放 " + scl.ToString("F3"));

        var rootAn = player.GetComponent<Animator>();
        if (rootAn != null) { Object.DestroyImmediate(rootAn); sb.AppendLine("  移除根上旧 Animator"); }
        var an = vis.GetComponent<Animator>(); if (an == null) an = vis.AddComponent<Animator>();
        an.runtimeAnimatorController = ctrl; an.applyRootMotion = false;

        // 4) 挂枪到 handslot.r
        var hand = FindBone(vis, "handslot.r");
        sb.AppendLine("  handslot.r = " + (hand != null));
        GameObject gun = null;
        if (hand != null)
        {
            string gp = ArtRoot + "/Adventurers/" + GunName + ".fbx";
            var gm = AssetDatabase.LoadAssetAtPath<GameObject>(gp);
            if (gm == null) sb.AppendLine("  X 缺枪 " + gp);
            else
            {
                gun = (GameObject)Object.Instantiate(gm, hand);
                gun.name = "Gun_" + GunName;
                gun.transform.localPosition = Vector3.zero;
                gun.transform.localRotation = Quaternion.identity;
                gun.transform.localScale = Vector3.one;
                var gb = UnionBounds(gun);
                float longest = Mathf.Max(gb.size.x, Mathf.Max(gb.size.y, gb.size.z));
                float k = (longest > 1e-5f) ? (0.75f / longest) : 1f;   // 【P2.5-⑦】1.10 -> 0.75（用户反馈偏大）
                gun.transform.localScale = Vector3.one * k;
                FixGunLook(gun, sb);
        var gb2 = UnionBounds(gun);
                sb.AppendLine("  枪原始最长边 " + longest.ToString("F4") + " -> 缩放 x" + k.ToString("F1") + " -> 世界尺寸 " + gb2.size.ToString("F3"));
            }
        }

        // 5) 出图：3 种枪朝向（特写）
        var aimClip0 = Clip("Medium", "CombatRanged", "Ranged_2H_Aiming");
        if (aimClip0 != null) { aimClip0.SampleAnimation(vis, aimClip0.length * 0.5f); sb.AppendLine("  先采样瞄准姿势，再在姿势里选枪朝向"); }
        // 【客观选朝向】枪的长轴=Y，算它与角色前向的点积，取最大者 = 枪口朝前
        if (gun != null)
        {
            float bestDot = -2f, bestZ = 0f;
            float[] cands = { 0f, 45f, 90f, 135f, 180f, -45f, -90f, -135f };
            foreach (var rz in cands)
            {
                gun.transform.localRotation = Quaternion.Euler(0f, 0f, rz);
                float dot = Vector3.Dot(gun.transform.up, player.transform.forward);
                sb.AppendLine("  rotZ=" + rz.ToString("F0") + "  枪管·前向 = " + dot.ToString("F3"));
                if (dot > bestDot) { bestDot = dot; bestZ = rz; }
            }
            gun.transform.localRotation = Quaternion.Euler(0f, 0f, bestZ);
            sb.AppendLine("  >>> 选定 rotZ=" + bestZ.ToString("F0") + "  (dot=" + bestDot.ToString("F3") + ")");
        }
        // 【P2.5-⑦】编辑器里 Animator 不求值 -> 手动采样瞄准姿势，才能验"双手端枪"
        var aimClip = Clip("Medium", "CombatRanged", "Ranged_2H_Aiming");
        sb.AppendLine("  aim clip = " + (aimClip == null ? "NULL" : aimClip.name + " len=" + aimClip.length.ToString("F2")));
        if (aimClip != null) aimClip.SampleAnimation(vis, aimClip.length * 0.5f);
        if (gun != null) sb.AppendLine("  枪最终世界尺寸 " + UnionBounds(gun).size.ToString("F3"));
        // 【P2.5-⑧】客观对齐：枪的轴心不在握把 -> 让枪轴对准「右手->左手」连线，并把枪身居中到两手之间
        var handL = FindBone(vis, "handslot.l");
        if (gun != null && handL != null)
        {
            Vector3 pR = hand.position, pL = handL.position;
            Vector3 dir = pL - pR;
            sb.AppendLine("  两手间距 " + dir.magnitude.ToString("F3"));
            if (dir.sqrMagnitude > 1e-6f)
            {
                dir.Normalize();
                gun.transform.rotation = Quaternion.FromToRotation(gun.transform.up, dir) * gun.transform.rotation;
                Bounds gb3 = UnionBounds(gun);
                float ext = Mathf.Max(gb3.size.x, Mathf.Max(gb3.size.y, gb3.size.z));
                float k2 = (ext > 1e-5f) ? (0.75f / ext) : 1f;
                gun.transform.localScale = gun.transform.localScale * k2;
                Bounds gb4 = UnionBounds(gun);
                Vector3 mid = (pR + pL) * 0.5f;
                gun.transform.position += (mid - gb4.center);
                Bounds gb5 = UnionBounds(gun);
                sb.AppendLine("  对齐后 枪尺寸 " + gb5.size.ToString("F3") + "  中心与两手中点距离 " + (gb5.center - mid).magnitude.ToString("F4"));
            }
        }
        CaptureClose(player.transform.position, 1.5f, "ranger_final_back", sb);
        CaptureSide(player.transform.position, 1.5f, "ranger_final_side", sb);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        sb.AppendLine("场景已保存");
        if (Camera.main != null) Shot(Camera.main, "ranger_wide.png", sb);

        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "rangerswap_report.txt"), sb.ToString(), new UTF8Encoding(false));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log("[P2.5-5] DONE");
    }

    static bool IsUnderVisualOrGun(Transform t)
    {
        while (t != null)
        {
            string n = t.name.ToLowerInvariant();
            if (n.StartsWith("visual_") || n.Contains("gun")) return true;
            t = t.parent;
        }
        return false;
    }
    static Transform FindBone(GameObject go, string name)
    {
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }
    static void FixTex(GameObject inst, string key, string dir, StringBuilder sb)
    {
        Texture2D tex = null;
        if (Directory.Exists(dir))
            foreach (var f in Directory.GetFiles(dir, "*.png"))
            {
                string n = System.IO.Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                if (n == key + "_texture" || n == key) { tex = AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\','/')); break; }
            }
        if (tex == null) { sb.AppendLine("  ! 缺贴图 " + key); return; }
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m == null || m.shader == null || m.shader.name.Contains("InternalError")) { m = new Material(Shader.Find("Standard")); r.sharedMaterial = m; }
            if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white); }
        }
        sb.AppendLine("  贴图 " + tex.name);
    }
    static AnimatorController MakeCtrl(StringBuilder sb)
    {
        string p = CtrlFolder + "/" + CharName + "_player.controller";
        AssetDatabase.DeleteAsset(p);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(p);
        ctrl.AddParameter("walk", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("die", AnimatorControllerParameterType.Trigger);
        var sm = ctrl.layers[0].stateMachine;
        var idle = sm.AddState("Idle"); var walk = sm.AddState("Walk"); var die = sm.AddState("Die");
        // 【P2.5-⑥】改成双手持枪姿势（原来 Idle_A/Walking_A 是空手，枪就"拎着"）
        idle.motion = Clip("Medium", "CombatRanged", "Ranged_2H_Aiming");
        walk.motion = Clip("Medium", "MovementAdvanced", "Running_HoldingRifle");
        die.motion  = Clip("Medium", "General", "Death_A");
        sm.defaultState = idle;
        var t1 = idle.AddTransition(walk); t1.AddCondition(AnimatorConditionMode.If, 0f, "walk"); t1.hasExitTime = false; t1.duration = 0.12f;
        var t2 = walk.AddTransition(idle); t2.AddCondition(AnimatorConditionMode.IfNot, 0f, "walk"); t2.hasExitTime = false; t2.duration = 0.12f;
        var t3 = sm.AddAnyStateTransition(die); t3.AddCondition(AnimatorConditionMode.If, 0f, "die"); t3.hasExitTime = false; t3.duration = 0.1f; t3.canTransitionToSelf = false;
        sb.AppendLine("  控制器 " + p + " idle=" + (idle.motion != null) + " walk=" + (walk.motion != null) + " die=" + (die.motion != null));
        return ctrl;
    }
    static AnimationClip Clip(string rig, string group, string name)
    {
        string p = ArtRoot + "/Anim/Rig_" + rig + "_" + group + ".fbx";
        AnimationClip loose = null;
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
        { var c = o as AnimationClip; if (c == null || c.name.StartsWith("__preview__")) continue;
          if (c.name == name) return c;
          if (loose == null && c.name.ToLowerInvariant().Contains(name.ToLowerInvariant())) loose = c; }
        return loose;
    }
    static void FixGunLook(GameObject gun, StringBuilder sb)
    {
        // 枪原本是白模（无贴图）。优先找枪自己的贴图，找不到就上深色枪金属材质。
        Texture2D tex = null;
        string dir = ArtRoot + "/Adventurers";
        if (Directory.Exists(dir))
            foreach (var f in Directory.GetFiles(dir, "*.png"))
            {
                string n = System.IO.Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
                if (n.Contains("space") || n.Contains("rifle") || n.Contains("gun") || n.Contains("weapon") || n.Contains("blaster"))
                { tex = AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\','/')); break; }
            }
        foreach (var r in gun.GetComponentsInChildren<Renderer>(true))
        {
            var m = new Material(Shader.Find("Standard"));
            if (tex != null)
            {
                m.mainTexture = tex; m.color = Color.white;
                sb.AppendLine("  枪贴图 " + tex.name);
            }
            else
            {
                m.color = new Color(0.16f, 0.17f, 0.19f);          // 枪金属深灰
                m.SetFloat("_Metallic", 0.55f);
                m.SetFloat("_Glossiness", 0.55f);
                sb.AppendLine("  枪无贴图 -> 用深色枪金属材质");
            }
            r.sharedMaterial = m;
        }
    }
    static void SetLoop(string path, System.Func<string, bool> want, StringBuilder sb)
    {
        var mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) { sb.AppendLine("  ! 无 importer: " + path); return; }
        var arr = mi.clipAnimations;
        if (arr == null || arr.Length == 0) arr = mi.defaultClipAnimations;
        if (arr == null || arr.Length == 0) { sb.AppendLine("  ! 无 clip: " + path); return; }
        bool changed = false;
        for (int i = 0; i < arr.Length; i++)
        { bool w = want(arr[i].name); if (arr[i].loopTime != w) { arr[i].loopTime = w; changed = true; } }
        if (changed) { mi.clipAnimations = arr; mi.SaveAndReimport(); sb.AppendLine("  loop 已设: " + System.IO.Path.GetFileName(path)); }
        else sb.AppendLine("  loop 无需改: " + System.IO.Path.GetFileName(path));
    }
    static Bounds UnionBounds(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        { if (r is ParticleSystemRenderer) continue; if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
        return b;
    }
    static void CaptureSide(Vector3 focus, float ortho, string tag, StringBuilder sb)
    {
        var tmp = new GameObject("P2_5_SideCam");
        var c = tmp.AddComponent<Camera>();
        c.orthographic = true; c.orthographicSize = ortho;
        c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.50f, 0.50f, 0.55f);
        float d = 6f;
        c.transform.position = focus + new Vector3(d * 0.866f, d * 0.5f, 0f);
        c.transform.rotation = Quaternion.Euler(30f, 90f, 0f);
        Shot(c, tag + ".png", sb);
        Object.DestroyImmediate(tmp);
    }
    static void CaptureClose(Vector3 focus, float ortho, string tag, StringBuilder sb)
    {
        var tmp = new GameObject("P2_5_CloseCam3");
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