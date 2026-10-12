using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>【P3-11c · 走 A】融合代价自证：把全库武器的「基础间隔 -> 实际间隔」打出来。
/// 用途：证明「融合枪射速 ×0.85」真的只作用在**融合产物**上，原枪一点没变。</summary>
public static class P3_11c_FusionCost_Report
{
    [MenuItem("Tools/GUNBOND/P3-11c 融合代价自证")]
    public static void Run()
    {
        WeaponDatabase db = Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
        if (db == null || db.weapons == null)
        {
            Debug.LogError("[P3-11c] 找不到 Data/WeaponDatabase");
            EditorApplication.Exit(1);
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("[P3-11c] fusionFireRateMul = " + CombatUtil.fusionFireRateMul.ToString("F3")
            + "  （融合枪射速 " + Mathf.RoundToInt((CombatUtil.fusionFireRateMul - 1f) * 100f) + "%）");

        int total = 0, fused = 0, wrong = 0;
        for (int i = 0; i < db.weapons.Count; i++)
        {
            WeaponDefinition d = db.weapons[i];
            if (d == null)
                continue;
            total++;
            bool fz = CombatUtil.IsFusion(d);
            float baseIv = CombatUtil.FireInterval(d.fireInterval);
            float eff = CombatUtil.FireInterval(d.fireInterval, fz);
            if (fz) fused++;

            // 自检：融合件必须比基础慢；非融合件必须一模一样
            bool ok = fz ? (eff > baseIv + 1e-6f) : (Mathf.Abs(eff - baseIv) < 1e-6f);
            if (!ok) wrong++;

            sb.AppendLine(string.Format("  {0,-12} 融合={1,-5} 基础 {2:F3} -> 实际 {3:F3}  [{4}]",
                d.id, fz ? "是" : "否", baseIv, eff, ok ? "OK" : "!! 不对"));
        }
        sb.AppendLine("[P3-11c] 共 " + total + " 把 · 融合 " + fused + " 把 · 断言不通过 " + wrong);

        Debug.Log(sb.ToString());
        EditorApplication.Exit(wrong == 0 ? 0 : 2);
    }
}
