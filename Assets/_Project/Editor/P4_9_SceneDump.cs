// P4-9 场景现状 dump（只读）：相机 / 地面 / 玩家 / ENV_Dungeon 各子树件与包围盒
// ★ 只读，绝不 SaveScene
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P4_9_SceneDump
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutPath = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\p4_9_dump.txt";

    [MenuItem("Tools/GUNBOND/P4-9 场景现状 dump(只读)", false, 30)]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        var sb = new StringBuilder();

        var cam = Camera.main;
        if (cam != null)
        {
            sb.AppendLine("CAM " + cam.name + " pos=" + cam.transform.position.ToString("F2")
                + " euler=" + cam.transform.eulerAngles.ToString("F1")
                + " fov=" + cam.fieldOfView.ToString("F1") + " ortho=" + cam.orthographic);
        }
        else sb.AppendLine("CAM none");

        sb.AppendLine("SHADOW: type=" + QualitySettings.shadows + " dist=" + QualitySettings.shadowDistance
            + " cascades=" + QualitySettings.shadowCascades + " mode=" + QualitySettings.shadowProjection);

        // 光照
        foreach (var l in Object.FindObjectsOfType<Light>(true))
            sb.AppendLine("LIGHT " + l.name + " type=" + l.type + " pos=" + l.transform.position.ToString("F1")
                + " color=" + l.color.ToString("F2") + " I=" + l.intensity.ToString("F2")
                + " shadow=" + l.shadows + " range=" + l.range.ToString("F1"));

        var pl = GameObject.FindGameObjectWithTag("Player");
        if (pl != null) sb.AppendLine("PLAYER " + pl.name + " pos=" + pl.transform.position.ToString("F2")
            + " bounds=" + Union(pl).ToString("F2") + " scale=" + pl.transform.lossyScale.ToString("F2"));
        else sb.AppendLine("PLAYER none");

        // 敌人预制体/对象
        foreach (var e in Object.FindObjectsOfType<MonoBehaviour>(true))
        {
            var n = e.GetType().Name;
            if (n.Contains("Enemy") && e.transform.parent == null)
                sb.AppendLine("ENEMYROOT " + e.gameObject.name + " @" + e.transform.position.ToString("F1"));
        }

        var env = GameObject.Find("ENV_Dungeon");
        if (env == null) { sb.AppendLine("ENV_Dungeon none"); System.IO.File.WriteAllText(OutPath, sb.ToString(), new UTF8Encoding(false)); Debug.Log(sb.ToString()); return; }

        foreach (Transform sub in env.transform)
        {
            int cnt = sub.GetComponentsInChildren<Renderer>(true).Length;
            sb.AppendLine("-- SUB " + sub.name + " children=" + sub.childCount + " renderers=" + cnt + " bounds=" + Union(sub.gameObject).ToString("F2"));
            if (sub.name == "Tiles") continue;
            if (sub.childCount > 40) { sb.AppendLine("   (many children, list first 40) "); }
            int i = 0;
            foreach (Transform c in sub)
            {
                if (i++ > 60) break;
                var b = Union(c.gameObject);
                var col = c.GetComponent<Collider>();
                sb.AppendLine("   . " + c.name + " pos=" + c.transform.position.ToString("F2")
                    + " scale=" + c.transform.localScale.ToString("F2")
                    + " size=" + b.size.ToString("F2") + " maxY=" + b.max.y.ToString("F2")
                    + " col=" + (col != null ? col.GetType().Name : "-"));
            }
        }

        // 全场渲染物（找阴影/装饰）
        foreach (var r in Object.FindObjectsOfType<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            string top = r.transform.root.name;
            if (top == "ENV_Dungeon") continue;
            sb.AppendLine("OBJ " + r.name + " root=" + top + " bounds=" + r.bounds.ToString("F2") + " shadow=" + r.shadowCastingMode + " recv=" + r.receiveShadows);
        }

        System.IO.File.WriteAllText(OutPath, sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[P4-9-DUMP] DONE");
    }

    static Bounds Union(GameObject root)
    {
        bool first = true; Bounds b = default;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        if (first) b = new Bounds(root.transform.position, Vector3.one);
        return b;
    }
}
