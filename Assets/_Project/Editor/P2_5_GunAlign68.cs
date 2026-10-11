// P2.5-67b：建枪口空节点 + 给 GunBarrelEnd 挂 MuzzleSocket（开火原点/枪口灯/粒子随枪）
using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_GunAlign68
{
    const string Scene = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    [MenuItem("Tools/GUNBOND/P2.5-68 枪口跟随落地(改场景)", false, 81)]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null, barrelEnd = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
            else if (t.name == "GunBarrelEnd") barrelEnd = t;
        }
        if (rifle == null || barrelEnd == null) { Debug.LogError("[68] 缺件"); return; }

        // 枪口点 = 枪包围盒沿枪管轴的支撑点
        var b = Bounds(rifle); Vector3 ax = rifle.up.normalized;
        float half = Mathf.Abs(ax.x) * b.extents.x + Mathf.Abs(ax.y) * b.extents.y + Mathf.Abs(ax.z) * b.extents.z;
        Vector3 muzzle = b.center + ax * half;

        // 建/复用一个 MuzzlePoint 子物体
        Transform mp = null;
        foreach (var t in rifle.GetComponentsInChildren<Transform>(true)) if (t.name == "MuzzlePoint") mp = t;
        if (mp == null)
        {
            var go = new GameObject("MuzzlePoint");
            mp = go.transform; mp.SetParent(rifle, true);
        }
        mp.position = muzzle;
        mp.rotation = Quaternion.LookRotation(ax, Vector3.up);
        sb.AppendLine("MuzzlePoint 已就位: worldPos=" + mp.position.ToString("F3") + " forward=" + mp.forward.ToString("F3")
            + " 父=" + mp.parent.name);

        // 给 GunBarrelEnd 挂 MuzzleSocket
        var sock = barrelEnd.GetComponent<MuzzleSocket>();
        bool added = false;
        if (sock == null) { sock = barrelEnd.gameObject.AddComponent<MuzzleSocket>(); added = true; }
        bool okAdd = sock != null;
        if (okAdd)
        {
            sock.socket = mp;
            sb.AppendLine("MuzzleSocket " + (added ? "已添加" : "已存在") + "，socket=" + (sock.socket != null ? sock.socket.name : "null"));
        }
        else
        {
            sb.AppendLine("!! 给 GunBarrelEnd 加 MuzzleSocket 失败（prefab 限制）—— 需要换方案");
        }
        sb.AppendLine("GunBarrelEnd 父=" + barrelEnd.parent.name + " worldPos=" + barrelEnd.position.ToString("F3")
            + "（运行时会每帧贴到 MuzzlePoint）");

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        File.WriteAllText(Path.Combine(OutDir, "gunalign68_report.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[68] DONE");
    }

    static Bounds Bounds(Transform t)
    {
        bool f = true; Bounds b = default(Bounds);
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
        { if (r == null || r is ParticleSystemRenderer) continue; if (f) { b = r.bounds; f = false; } else b.Encapsulate(r.bounds); }
        if (f) b = new Bounds(t.position, Vector3.one * 0.1f);
        return b;
    }
}
