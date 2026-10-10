// P2.5-46 就地修复碰撞盒：只重算 BoxCollider / NavMeshObstacle 的 center+size
// ★ 绝不改 Transform（位置/旋转/缩放），也不改外观 —— 改完把 Transform 前后逐一比对并写进报告
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class P2_5_ResizeColliders
{
    const string ScenePath = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots";

    [MenuItem("Tools/GUNBOND/布局-修复碰撞盒(就地·不动位置)", false, 42)]
    public static void Fix()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

        var sb = new StringBuilder();
        sb.AppendLine("== P2.5-46 就地修复碰撞盒 ==");
        sb.AppendLine("（只改 BoxCollider / NavMeshObstacle 的 center+size；Transform 一个字节都不动）");
        sb.AppendLine();

        var env = GameObject.Find("ENV_Dungeon");
        var cover = env != null ? env.transform.Find("Cover") : null;
        if (cover == null) { sb.AppendLine("!! 没找到 ENV_Dungeon/Cover"); Debug.LogError(sb.ToString()); return; }

        // 先记录所有 Transform，改完再比对（证明"位置没变"）
        var before = new List<string>();
        foreach (Transform c in cover)
            before.Add(c.name + "|" + c.position.ToString("F5") + "|" + c.eulerAngles.ToString("F5") + "|" + c.localScale.ToString("F5"));

        sb.AppendLine("名字 | 碰撞盒 XZ 旧 → 新 | 占地 旧 → 新 | 障碍 XZ 旧 → 新");
        int n = 0;
        foreach (Transform c in cover)
        {
            var bc = c.GetComponent<BoxCollider>();
            var ob = c.GetComponent<NavMeshObstacle>();
            if (bc == null && ob == null) continue;

            var s = c.lossyScale;
            string oldXZ = bc != null
                ? (bc.size.x * Mathf.Abs(s.x)).ToString("F1") + "x" + (bc.size.z * Mathf.Abs(s.z)).ToString("F1")
                : "-";
            string oldA = bc != null
                ? (bc.size.x * Mathf.Abs(s.x) * bc.size.z * Mathf.Abs(s.z)).ToString("F1")
                : "-";
            string oldOb = ob != null
                ? (ob.size.x * Mathf.Abs(s.x)).ToString("F1") + "x" + (ob.size.z * Mathf.Abs(s.z)).ToString("F1")
                : "无";

            var lb = P2_5_LayoutTool.LocalBounds(c.gameObject);

            string newXZ = (lb.size.x * Mathf.Abs(s.x)).ToString("F1") + "x" + (lb.size.z * Mathf.Abs(s.z)).ToString("F1");
            string newA = (lb.size.x * Mathf.Abs(s.x) * lb.size.z * Mathf.Abs(s.z)).ToString("F1");
            string newOb = ob != null ? newXZ : "无";

            if (bc != null) { bc.center = lb.center; bc.size = lb.size; }
            if (ob != null) { ob.center = lb.center; ob.size = lb.size; }

            sb.AppendLine(string.Format("{0} | {1} → {2} | {3} → {4} m² | {5} → {6}",
                c.name, oldXZ, newXZ, oldA, newA, oldOb, newOb));
            n++;
        }

        // 复核：Transform 是否一模一样
        var after = new List<string>();
        foreach (Transform c in cover)
            after.Add(c.name + "|" + c.position.ToString("F5") + "|" + c.eulerAngles.ToString("F5") + "|" + c.localScale.ToString("F5"));

        int diff = 0;
        if (before.Count != after.Count) diff = -1;
        else for (int i = 0; i < before.Count; i++) if (before[i] != after[i]) diff++;
        sb.AppendLine();
        sb.AppendLine("处理件数 = " + n + "   Transform 变化件数 = " + (diff < 0 ? "件数不一致!" : diff.ToString()));
        sb.AppendLine(diff == 0 ? "★ Transform 全部一致：位置 / 旋转 / 缩放 零改动（只动了碰撞盒数值）" : "!! 有 Transform 被改，请检查");

        EditorSceneManager.MarkSceneDirty(scene);
        bool ok = EditorSceneManager.SaveScene(scene);
        sb.AppendLine("场景保存 = " + ok);

        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Path.Combine(OutDir, "resize_colliders.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log("[P2.5-46]\n" + sb.ToString());
    }
}
