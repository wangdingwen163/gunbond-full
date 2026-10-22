using UnityEditor;
using UnityEngine;
using System.Collections.Generic;
using System.IO;

/// <summary>【R3a 2026-10-22】清掉预制体上「丢了脚本」的 MonoBehaviour。
///
/// 背景：每次爆炸都会刷 4~6 条
///   `The referenced script on this Behaviour (Game Object 'FlashLight') is missing!`
/// 来源是 `Resources/GUNBOND/FX/FX_Explosion.prefab` 里的 FlashLight 上挂了一个找不到的脚本。
/// 代价：白烧 CPU/IO + 把真错误埋进噪音 + 测试日志难解析。
///
/// 做法：用 Unity 自带的 GameObjectUtility.RemoveMonoBehavioursWithMissingScript，
///   对指定目录下所有 prefab 逐个清理，改完立即保存。
/// </summary>
public static class P3_6f_FixMissingScripts
{
    static readonly string[] Roots =
    {
        "Assets/_Project/Resources/GUNBOND/FX",
        "Assets/_Project/Resources"
    };

    [MenuItem("Tools/GUNBOND/R3a 清理丢失脚本(Lost Script)")]
    public static void Run()
    {
        int fixedAssets = 0, removed = 0;
        var seen = new HashSet<string>();

        foreach (var root in Roots)
        {
            if (!Directory.Exists(root)) continue;
            foreach (var f in Directory.GetFiles(root, "*.prefab", SearchOption.AllDirectories))
            {
                string path = f.Replace('\\', '/');
                if (!seen.Add(path)) continue;

                var contents = PrefabUtility.LoadPrefabContents(path);
                if (contents == null) continue;
                try
                {
                    int before = CountMissing(contents);
                    if (before == 0) continue;
                    // 该 API 只清「传入的那个 GameObject」上的丢失脚本 → 要逐个孩子调
                    var all = contents.GetComponentsInChildren<Transform>(true);
                    foreach (var tr in all)
                        if (tr != null) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(tr.gameObject);
                    int after = CountMissing(contents);
                    PrefabUtility.SaveAsPrefabAsset(contents, path);
                    fixedAssets++;
                    removed += (before - after);
                    Debug.Log("[R3a] " + path + "  丢失脚本 " + before + " -> " + after);
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[R3a] 跳过 " + path + " : " + e.Message);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(contents);
                }
            }
        }

        Debug.Log("[R3a] 完成：清理 " + fixedAssets + " 个预制体 / 移除 " + removed + " 个丢失脚本");
    }

    static int CountMissing(GameObject root)
    {
        int n = 0;
        foreach (var c in root.GetComponentsInChildren<Component>(true))
            if (c == null) n++;
        return n;
    }
}
