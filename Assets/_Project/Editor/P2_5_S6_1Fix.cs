// P2.5-83 · S6-1：把「教程资产」从 build 里真正摘掉
//
// 取证结论（Python guid 引用图 + 构建包扫描）：
//   ① 7 个 _Project/Prefabs/Enemies/*.prefab 里各挂着一个**已禁用**的旧教程渲染器
//      （GO 名 Zombunny/ZomBear/Hellephant：SkinnedMeshRenderer.enabled = 0，
//        引用 _Imported/Art/Models/Characters/*.fbx + ZombunnyMaterial/ZombearMaterial/HellephantMaterial）
//      → 画面看不出，但**引用把教程模型/材质/贴图拖进了包**
//   ② golem 的 EnemyHealth.dropPrefab1 = _Imported/VFX/ExplosionEffect/Prefebs/VFX/ExplosionEffect002.prefab
//      → 把整套旧爆炸 VFX（Castle Pack）拖进包
//   ③ 19 个 Weapon_*.asset 的 explosionFx/explosionSound = 旧爆炸 prefab + 教程 ShellExplosion.wav
//      → 但 S4-1 之后 FxLibrary / SoundLibrary **全部优先命中自制件**，这两个字段已经是死回退
//      （WeaponRuntime.ExplodeAt：FxLibrary.PlayExplosion 返回 true 就不会读 def.explosionFx；
//        SoundLibrary.PlayAt("SFX_Explosion") 成功就不会读 def.explosionSound）
//
// 本工具只做上述三件，幂等（已处理过就跳过）。
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class P2_5_S6_1Fix
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\s61";
    // 注意：GO 名有大小写混用（Zombunny / Zombear / Hellephant）-> 统一小写比
    static readonly string[] LegacyNames = { "zombunny", "zombear", "hellephant" };

    [MenuItem("Tools/GUNBOND/P2.5-83 S6-1 摘教程资产", false, 45)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-83 / S6-1 摘教程资产 ==");

        // ---------- ① 敌人 prefab 里禁用的旧教程渲染器 ----------
        var prefabs = new List<string>();
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs/Enemies" }))
            prefabs.Add(AssetDatabase.GUIDToAssetPath(g));
        prefabs.Sort();
        int removed = 0;
        foreach (var path in prefabs)
        {
            if (string.IsNullOrEmpty(path)) continue;
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            if (contents == null) continue;
            var victims = new List<GameObject>();
            foreach (var t in contents.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.gameObject == contents) continue;
                string ln = t.name.ToLowerInvariant();
                bool isLegacy = false;
                foreach (var L in LegacyNames) if (ln == L) { isLegacy = true; break; }
                if (!isLegacy) continue;
                string why = null;
                if (t.GetComponentInChildren<MonoBehaviour>(true) != null) why = "带脚本";
                else
                {
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                        if (r != null && r.enabled) { why = "有启用的渲染器"; break; }
                }
                if (why != null)
                {
                    sb.AppendLine("  [skip] " + Path.GetFileName(path) + "  「" + t.name + "」未删： " + why);
                    continue;
                }
                if (t.GetComponentInChildren<MonoBehaviour>(true) != null) continue;   // 有脚本 -> 不动
                bool anyOn = false;
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    if (r != null && r.enabled) anyOn = true;
                if (anyOn) continue;                                                    // 有启用渲染器 -> 不动
                victims.Add(t.gameObject);
            }
            if (victims.Count > 0)
            {
                foreach (var v in victims)
                {
                    sb.AppendLine("  [①] " + Path.GetFileName(path) + "  删掉旧教程物体「" + v.name + "」"
                        + "（禁用渲染器 " + v.GetComponentsInChildren<Renderer>(true).Length + " 个）");
                    Object.DestroyImmediate(v);
                    removed++;
                }
                PrefabUtility.SaveAsPrefabAsset(contents, path);
            }
            PrefabUtility.UnloadPrefabContents(contents);
        }
        sb.AppendLine("  [①] 合计删除旧教程物体 = " + removed);

        // ---------- ② golem 的旧爆炸 dropPrefab1 ----------
        int clearedDrops = 0;
        foreach (var path in prefabs)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            if (contents == null) continue;
            var eh = contents.GetComponent<EnemyHealth>();
            if (eh != null && eh.dropPrefab1 != null)
            {
                string n = eh.dropPrefab1.name;
                eh.dropPrefab1 = null;
                sb.AppendLine("  [②] " + Path.GetFileName(path) + "  EnemyHealth.dropPrefab1 「" + n + "」-> null"
                    + "（击杀特效已由 FxLibrary.PlayKillDebris 负责）");
                PrefabUtility.SaveAsPrefabAsset(contents, path);
                clearedDrops++;
            }
            PrefabUtility.UnloadPrefabContents(contents);
        }
        sb.AppendLine("  [②] 清掉的旧爆炸 drop = " + clearedDrops);

        // ---------- ②b 旧教程兜底音频（S5-5 之后 SoundLibrary 全覆盖，兜底已是死路径）----------
        int clearedAudio = 0;
        foreach (var path in prefabs)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            if (contents == null) continue;
            bool dirty = false;
            var so2 = new SerializedObject(contents.GetComponent<EnemyHealth>());
            var dc = so2.FindProperty("Deaclip");
            if (dc != null && dc.objectReferenceValue != null)
            {
                var clip = dc.objectReferenceValue as AudioClip;
                string cp = clip != null ? AssetDatabase.GetAssetPath(clip) : "";
                dc.objectReferenceValue = null;
                so2.ApplyModifiedPropertiesWithoutUndo();
                sb.AppendLine("  [②b] " + Path.GetFileName(path) + "  Deaclip 「" + (clip != null ? clip.name : "?") + "」-> null");
                clearedAudio++;
                dirty = true;
            }
            var sources = contents.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] == null || sources[i].clip == null) continue;
                string cp = AssetDatabase.GetAssetPath(sources[i].clip);
                if (!cp.StartsWith("Assets/_Imported")) continue;
                sb.AppendLine("  [②b] " + Path.GetFileName(path) + "  AudioSource[" + i + "].clip 「"
                    + sources[i].clip.name + "」(" + cp + ") -> null");
                sources[i].clip = null;
                clearedAudio++;
                dirty = true;
            }
            if (dirty) PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
        }
        sb.AppendLine("  [②b] 清掉的旧教程音频引用 = " + clearedAudio);

        // ---------- ②c 其余 _Project prefab（玩家/枪/掉落物…）里的旧教程音频 ----------
        var allPrefabs = new List<string>();
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project/Prefabs" }))
            allPrefabs.Add(AssetDatabase.GUIDToAssetPath(g));
        allPrefabs.Sort();
        int clearedAudio2 = 0;
        foreach (var path in allPrefabs)
        {
            GameObject contents = PrefabUtility.LoadPrefabContents(path);
            if (contents == null) continue;
            bool dirty = false;
            var sources = contents.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < sources.Length; i++)
            {
                if (sources[i] == null || sources[i].clip == null) continue;
                string cp = AssetDatabase.GetAssetPath(sources[i].clip);
                if (!cp.StartsWith("Assets/_Imported")) continue;
                sb.AppendLine("  [②c] " + Path.GetFileName(path) + "  AudioSource[" + i + "].clip 「"
                    + sources[i].clip.name + "」-> null");
                sources[i].clip = null;
                clearedAudio2++;
                dirty = true;
            }
            var ph = contents.GetComponentInChildren<PlayerHealth>(true);
            if (ph != null)
            {
                var so3 = new SerializedObject(ph);
                var pc = so3.FindProperty("playeraudioClip");
                if (pc != null && pc.objectReferenceValue != null)
                {
                    string cp = AssetDatabase.GetAssetPath(pc.objectReferenceValue);
                    if (cp.StartsWith("Assets/_Imported"))
                    {
                        sb.AppendLine("  [②c] " + Path.GetFileName(path) + "  PlayerHealth.playeraudioClip 「"
                            + pc.objectReferenceValue.name + "」-> null");
                        pc.objectReferenceValue = null;
                        so3.ApplyModifiedPropertiesWithoutUndo();
                        clearedAudio2++;
                        dirty = true;
                    }
                }
            }
            var eh2 = contents.GetComponent<EnemyHealth>();
            if (eh2 != null)
            {
                var so4 = new SerializedObject(eh2);
                var dc2 = so4.FindProperty("Deaclip");
                if (dc2 != null && dc2.objectReferenceValue != null)
                {
                    string cp = AssetDatabase.GetAssetPath(dc2.objectReferenceValue);
                    if (cp.StartsWith("Assets/_Imported"))
                    {
                        sb.AppendLine("  [②c] " + Path.GetFileName(path) + "  EnemyHealth.Deaclip 「"
                            + dc2.objectReferenceValue.name + "」-> null");
                        dc2.objectReferenceValue = null;
                        so4.ApplyModifiedPropertiesWithoutUndo();
                        clearedAudio2++;
                        dirty = true;
                    }
                }
            }
            if (dirty) PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
        }
        sb.AppendLine("  [②c] 其余 prefab 清掉的旧教程音频引用 = " + clearedAudio2);

        // ---------- ④ 场景里的旧教程音频（Player 对象直接挂在场景里，不在 prefab 里）----------
        var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
            "Assets/_Project/Scenes/Gunbond_Main.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
        int clearedSceneAudio = 0;
        bool sceneDirty = false;
        foreach (var rootGo in scene.GetRootGameObjects())
        {
            foreach (var src in rootGo.GetComponentsInChildren<AudioSource>(true))
            {
                if (src == null || src.clip == null) continue;
                string cp = AssetDatabase.GetAssetPath(src.clip);
                if (!cp.StartsWith("Assets/_Imported")) continue;
                sb.AppendLine("  [④] 场景 '" + src.gameObject.name + "'  AudioSource.clip 「" + src.clip.name
                    + "」(" + cp + ") -> null");
                src.clip = null;
                clearedSceneAudio++;
                sceneDirty = true;
            }
            foreach (var ph2 in rootGo.GetComponentsInChildren<PlayerHealth>(true))
            {
                if (ph2 == null) continue;
                var so5 = new SerializedObject(ph2);
                var pc2 = so5.FindProperty("playeraudioClip");
                if (pc2 != null && pc2.objectReferenceValue != null)
                {
                    string cp = AssetDatabase.GetAssetPath(pc2.objectReferenceValue);
                    if (cp.StartsWith("Assets/_Imported"))
                    {
                        sb.AppendLine("  [④] 场景 PlayerHealth.playeraudioClip 「"
                            + pc2.objectReferenceValue.name + "」-> null");
                        pc2.objectReferenceValue = null;
                        so5.ApplyModifiedPropertiesWithoutUndo();
                        clearedSceneAudio++;
                        sceneDirty = true;
                    }
                }
            }
        }
        if (sceneDirty)
        {
            EditorUtility.SetDirty(scene.GetRootGameObjects()[0]);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            bool saved = UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene,
                "Assets/_Project/Scenes/Gunbond_Main.unity");
            sb.AppendLine("  [④] 场景保存 = " + saved);
        }
        sb.AppendLine("  [④] 场景里清掉的旧教程音频引用 = " + clearedSceneAudio);

        // ---------- ③ 武器表里的死回退字段 ----------
        int clearedWeap = 0;
        foreach (var g in AssetDatabase.FindAssets("t:WeaponDefinition", new[] { "Assets/_Project/Data/Weapons" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            var def = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
            if (def == null) continue;
            if (def.explosionFx == null && def.explosionSound == null) continue;
            var so = new SerializedObject(def);
            so.FindProperty("explosionFx").objectReferenceValue = null;
            so.FindProperty("explosionSound").objectReferenceValue = null;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(def);
            clearedWeap++;
        }
        AssetDatabase.SaveAssets();
        sb.AppendLine("  [③] 清掉 explosionFx/explosionSound 的武器 = " + clearedWeap);

        // ---------- 复核：这些 prefab 还依赖哪些 _Imported ----------
        sb.AppendLine("");
        sb.AppendLine("---- 复核：_Project 敌人 prefab 仍依赖的 _Imported 资产 ----");
        foreach (var path in prefabs)
        {
            var deps = AssetDatabase.GetDependencies(path, true);
            var imp = new List<string>();
            foreach (var d in deps) if (d.StartsWith("Assets/_Imported")) imp.Add(d);
            imp.Sort();
            sb.AppendLine("  " + Path.GetFileName(path) + "  依赖 _Imported " + imp.Count + " 个");
            for (int i = 0; i < Mathf.Min(8, imp.Count); i++) sb.AppendLine("      " + imp[i]);
            if (imp.Count > 8) sb.AppendLine("      ...");
        }

        // ---------- EyesMaterial 到底谁在用 ----------
        sb.AppendLine("");
        sb.AppendLine("---- EyesMaterial 的使用者（换皮后骷髅眼睛是否还用它）----");
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { "Assets/_Imported" }))
        {
            string mp = AssetDatabase.GUIDToAssetPath(g);
            if (!mp.Contains("EyesMaterial")) continue;
            var users = new List<string>();
            foreach (var g2 in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project" }))
            {
                string pp = AssetDatabase.GUIDToAssetPath(g2);
                foreach (var d in AssetDatabase.GetDependencies(pp, true))
                    if (d == mp) { users.Add(pp); break; }
            }
            sb.AppendLine("  " + mp + "  被 " + users.Count + " 个 _Project prefab 引用");
            foreach (var u in users) sb.AppendLine("      " + u);
        }

        Debug.Log(sb.ToString());
        File.WriteAllText(Path.Combine(OutDir, "s61_fix_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-83] DONE");
        EditorApplication.Exit(0);
    }
}
