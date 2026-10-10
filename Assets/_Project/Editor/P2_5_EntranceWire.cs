// P2.5-42 把三种「登场方式」绑到三个出怪点：西=破土 / 东=跳落 / 北=雾现
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_EntranceWire
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";

    [MenuItem("Tools/GUNBOND/敌人登场 - 接线", false, 44)]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var all = Resources.FindObjectsOfTypeAll<EnemySpawner>();
        int n = 0;
        foreach (var s in all)
        {
            if (s == null || s.point == null) continue;
            if (!s.gameObject.scene.IsValid()) continue;          // 跳过 prefab 资源
            Vector3 p = s.point.transform.position;
            EntranceStyle st;
            if (Mathf.Abs(p.x + 20.5f) < 2.5f && Mathf.Abs(p.z - 12.5f) < 2.5f) st = EntranceStyle.Burst;
            else if (Mathf.Abs(p.x - 22.5f) < 2.5f && Mathf.Abs(p.z - 15f) < 2.5f) st = EntranceStyle.Drop;
            else if (Mathf.Abs(p.x) < 2.5f && Mathf.Abs(p.z - 32f) < 2.5f) st = EntranceStyle.Mist;
            else { Debug.LogWarning("[entrance] 未匹配的出怪点 " + p); continue; }
            s.entrance = st;
            EditorUtility.SetDirty(s);
            n++;
            Debug.Log("[entrance] " + s.gameObject.name + " @" + p.ToString("F1") + " -> " + st);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[entrance] DONE 共接线 " + n + " 个");
        EditorApplication.Exit(0);
    }
}
