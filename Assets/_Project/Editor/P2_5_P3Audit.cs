// P2.5-81 【只读】P3 现状审计：场景里到底挂了哪些 P3 组件
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_P3Audit
{
    [MenuItem("Tools/GUNBOND/P2.5-81 P3 现状审计")]
    public static void Run()
    {
        var sb = new StringBuilder();
        sb.AppendLine("==== [P3] 场景组件审计 ====");
        EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);

        var cam = Camera.main;
        sb.AppendLine("[P3] Main Camera = " + (cam != null ? cam.gameObject.name : "null"));
        if (cam != null)
            sb.AppendLine("[P3]   PostFxCamera 在相机上 = " + (cam.GetComponent<PostFxCamera>() != null));
        sb.AppendLine("[P3] 场景里 PostFxCamera 总数 = " + Object.FindObjectsOfType<PostFxCamera>(true).Length);
        sb.AppendLine("[P3] 场景里 GameOverManager 总数 = " + Object.FindObjectsOfType<GameOverManager>(true).Length);
        var gom = Object.FindObjectOfType<GameOverManager>(true);
        if (gom != null)
            sb.AppendLine("[P3]   GameOverManager.gameOverPanel = "
                + (gom.gameOverPanel != null ? gom.gameOverPanel.name : "!! null")
                + "   scoreText=" + (gom.gameOverScoreText != null ? "有" : "!! null"));
        sb.AppendLine("[P3] 场景里 ScoreBoard 总数 = " + Object.FindObjectsOfType<ScoreBoard>(true).Length);
        sb.AppendLine("[P3] 场景里 EnemySpawner 总数 = " + Object.FindObjectsOfType<EnemySpawner>(true).Length);
        foreach (var s in Object.FindObjectsOfType<EnemySpawner>(true))
            sb.AppendLine("[P3]   " + s.name + "  interval=" + s.spawnInterval.ToString("F2") + "  entrance=" + s.entrance);
        sb.AppendLine("[P3] 后处理 shader GUNBOND/PostFx 可找到 = " + (Shader.Find("GUNBOND/PostFx") != null));
        sb.AppendLine("[P3] PlayerHealth 是否有 ispd 死亡流程 —— 见代码");
        sb.AppendLine("==== [P3] end ====");
        Debug.Log(sb.ToString());
        EditorApplication.Exit(0);
    }
}
