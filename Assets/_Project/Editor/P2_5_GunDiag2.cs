// P2.5-65b 只读诊断：量「瞄准 / 走路」两个 clip 的手部几何（不存盘）
using System.IO; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement;
using UnityEngine;

public static class P2_5_GunDiag2
{
    const string Scene  = "Assets/_Project/Scenes/Gunbond_Main.unity";
    const string ArtRoot = "Assets/_Project/Art/KayKit";
    const string OutDir = @"E:\openclaw\workspace\study-agent\.openclaw\tmp\gunbond\P2.5\shots\gun";

    [MenuItem("Tools/GUNBOND/P2.5-65b 手部几何只读诊断", false, 76)]
    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var pl = GameObject.FindGameObjectWithTag("Player");
        Transform rifle = null, handR = null, handL = null, vis = null;
        foreach (var t in pl.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "Gun_SpaceRanger_Rifle") rifle = t;
            else if (t.name == "handslot.r") handR = t;
            else if (t.name == "handslot.l") handL = t;
            else if (t.name == "Visual_Engineer") vis = t;
        }
        sb.AppendLine("== 手部几何诊断 ==");
        sb.AppendLine("玩家 forward=" + pl.transform.forward.ToString("F3"));
        sb.AppendLine("枪 localPos=" + rifle.localPosition.ToString("F4") + " localRot=" + rifle.localEulerAngles.ToString("F2")
            + " localScale=" + rifle.localScale.ToString("F3") + " 父=" + rifle.parent.name);

        Test("aim:Ranged_2H_Aiming", "CombatRanged", "Ranged_2H_Aiming", vis, handR, handL, pl, sb);
        Test("aim2:Ranged_2H_Shooting", "CombatRanged", "Ranged_2H_Shooting", vis, handR, handL, pl, sb);
        Test("walk:Running_HoldingRifle", "MovementAdvanced", "Running_HoldingRifle", vis, handR, handL, pl, sb);
        Test("walk2:Running_HoldingBow", "MovementAdvanced", "Running_HoldingBow", vis, handR, handL, pl, sb);
        Test("idle2:Ranged_Bow_Idle", "CombatRanged", "Ranged_Bow_Idle", vis, handR, handL, pl, sb);

        AssetDatabase.Refresh();
        File.WriteAllText(Path.Combine(OutDir, "gundiag.txt"), sb.ToString(), new UTF8Encoding(false));
        Debug.Log(sb.ToString());
        Debug.Log("[65b] DONE");
    }

    static void Test(string tag, string group, string clip, Transform vis, Transform handR, Transform handL, GameObject pl, StringBuilder sb)
    {
        var c = Clip(group, clip);
        sb.AppendLine();
        sb.AppendLine("---- " + tag + " ----");
        if (c == null) { sb.AppendLine("  clip=NULL"); return; }
        sb.AppendLine("  len=" + c.length.ToString("F2"));
        for (int i = 0; i <= 4; i++)
        {
            float t = c.length * (i / 5f);
            c.SampleAnimation(vis.gameObject, t);
            Vector3 pR = handR.position, pL = handL.position;
            Vector3 d = pL - pR;
            float ang = Vector3.Angle(d, pl.transform.forward);
            sb.AppendLine("  t=" + t.ToString("F2") + "  两手距=" + d.magnitude.ToString("F3")
                + "  右=" + pR.ToString("F3") + "  左=" + pL.ToString("F3")
                + "  (左-右)与角色前向夹角=" + ang.ToString("F1") + "°");
        }
    }

    static AnimationClip Clip(string group, string name)
    {
        string p = ArtRoot + "/Anim/Rig_Medium_" + group + ".fbx";
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(p))
        {
            var c = o as AnimationClip; if (c == null || c.name.StartsWith("__preview__")) continue;
            if (c.name == name) return c;
        }
        return null;
    }
}
