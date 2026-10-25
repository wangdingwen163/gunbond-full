#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;

/// <summary>【P4-2 · B1】把 `EnemyRoleTag` 一次性写进 7 个敌人 prefab。
///
/// 用法（批处理）：
///   Unity.exe -batchmode -projectPath <proj> -executeMethod EnemyRoleSetup.Apply -quit
///
/// 幂等：已有 tag 就只改 role，不重复挂。每个 prefab 打印一行 [ROLE-SETUP] 自证。
/// </summary>
public static class EnemyRoleSetup
{
    struct Entry { public string prefab; public EnemyRole role; }

    static readonly Entry[] Table = new Entry[]
    {
        // 兔桶（EnemyKind.Bunny，10 血）
        new Entry { prefab = "Enemy_Fast_SkeletonMinion",  role = EnemyRole.Grunt },
        new Entry { prefab = "Enemy_Fast_SkeletonRogue",   role = EnemyRole.Runner },
        // 熊桶（EnemyKind.Bear，20 血）
        new Entry { prefab = "Enemy_Tank_SkeletonWarrior", role = EnemyRole.Bulwark },
        new Entry { prefab = "Enemy_Tank_SkeletonMage",    role = EnemyRole.Caster },
        new Entry { prefab = "Enemy_Tank_Necromancer",     role = EnemyRole.Summoner },
        new Entry { prefab = "Enemy_Bear_Kenney",          role = EnemyRole.Grunt },
        // 象桶（EnemyKind.Elephant，40 血 + 骨甲）
        new Entry { prefab = "Enemy_Big_SkeletonGolem",    role = EnemyRole.Behemoth }
    };

    [MenuItem("GUNBOND/P4-2 写入敌人行为原型")]
    public static void Apply()
    {
        int ok = 0, missing = 0;
        for (int i = 0; i < Table.Length; i++)
        {
            string name = Table[i].prefab;
            string[] guids = AssetDatabase.FindAssets(name + " t:Prefab");
            string path = null;
            for (int g = 0; g < guids.Length; g++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[g]);
                if (System.IO.Path.GetFileNameWithoutExtension(p) == name) { path = p; break; }
            }
            if (path == null)
            {
                Debug.Log("[ROLE-SETUP] MISSING " + name);
                missing++;
                continue;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) { Debug.Log("[ROLE-SETUP] LOADFAIL " + path); missing++; continue; }

            EnemyRoleTag tag = root.GetComponent<EnemyRoleTag>();
            string how = "existing";
            if (tag == null) { tag = root.AddComponent<EnemyRoleTag>(); how = "added"; }
            tag.role = Table[i].role;

            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log("[ROLE-SETUP] " + name + " -> " + Table[i].role + " (" + how + ")");
            ok++;
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ROLE-SETUP] 完成：ok=" + ok + " missing=" + missing
            + "（7 个 prefab，expected ok=7）");
    }
}
#endif
