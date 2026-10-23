// P4-10c 把 A2 look 烘进场景（唯一会写盘的 P4-10 工具）
// 用法：Unity.exe -batchmode -projectPath <proj> -logFile <log> -executeMethod P4_10c_BakeLook.Run -quit
// 只改光照/环境/雾 4 组全局量，不动几何、不动材质
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P4_10c_BakeLook
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";

    [MenuItem("Tools/GUNBOND/P4-10c 烘 A2 look 进场景", false, 33)]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);

        var keyGo = GameObject.Find("GUNBOND_KeyLight");
        var fillGo = GameObject.Find("GUNBOND_FillLight");
        var key = keyGo != null ? keyGo.GetComponent<Light>() : null;
        var fill = fillGo != null ? fillGo.GetComponent<Light>() : null;

        if (key == null) Debug.LogError("[BAKE] 找不到 GUNBOND_KeyLight");
        if (fill == null) Debug.LogError("[BAKE] 找不到 GUNBOND_FillLight");

        // A2
        if (key != null) { key.color = new Color(1f, 0.90f, 0.92f); key.intensity = 1.28f; }
        if (fill != null) { fill.color = new Color(0.38f, 0.50f, 0.74f); fill.intensity = 0.70f; }

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.19f, 0.23f, 0.30f);
        RenderSettings.ambientEquatorColor = new Color(0.13f, 0.16f, 0.22f);
        RenderSettings.ambientGroundColor = new Color(0.06f, 0.07f, 0.095f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.085f, 0.11f, 0.16f);
        RenderSettings.fogDensity = 0.0105f;

        Debug.Log("[BAKE] key=" + (key != null ? key.color.ToString("F2") + " I=" + key.intensity.ToString("F2") : "-")
            + " fill=" + (fill != null ? fill.color.ToString("F2") + " I=" + fill.intensity.ToString("F2") : "-")
            + " ambient=" + RenderSettings.ambientSkyColor.ToString("F2")
            + " fog=" + RenderSettings.fogColor.ToString("F3") + "/" + RenderSettings.fogDensity.ToString("F4"));

        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene, Scene);
        Debug.Log("[BAKE] SaveScene=" + ok);
    }
}
