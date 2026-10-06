using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;

public static class P2_5_GunFix28
{
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";
    [MenuItem("Tools/GUNBOND/P2.5-28 枪挂点定稿", false, 73)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/Gunbond_Main.unity", OpenSceneMode.Single);
        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true)) if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
        if (rifle == null) { sb.AppendLine("!! 缺枪"); Dump(sb); return; }
        rifle.position = new Vector3(0.70f, 1.20f, 0.15f);
        var b = rifle.GetComponent<Renderer>().bounds;
        sb.AppendLine("枪 定稿位置 = (0.70, 1.20, 0.15)");
        sb.AppendLine("枪包围盒 x " + b.min.x.ToString("F2") + ".." + b.max.x.ToString("F2") + " y " + b.min.y.ToString("F2") + ".." + b.max.y.ToString("F2"));
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        sb.AppendLine("scene saved"); Dump(sb);
    }
    static void Dump(StringBuilder sb) { Debug.Log(sb.ToString()); File.WriteAllText(Path.Combine(OutDir, "gunfix28_report.txt"), sb.ToString(), new UTF8Encoding(false)); Debug.Log("[P2.5-28] DONE"); }
}