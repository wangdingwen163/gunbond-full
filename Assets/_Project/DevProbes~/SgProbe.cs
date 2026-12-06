// 【2026-11-14 · SG 重做自证】GB_SGTEST=1：不开局、不打怪，只验「霰弹几何 + 卡面数值」。
//   验三件事：
//   ① 7 把霰弹系资产字段真读进来（damage 3 / pelletCount 5 / 不吃 closeBonus）
//   ② WeaponRuntime.SpreadDir 的偏角真在 spreadDeg 圆锥内（纯函数，抽 3000 次看最大值）
//   ③ 各距离弹着圆半径 → 换算期望命中发数与伤害（0.25m 小怪 / 0.45m 壮汉两种判定）
//   只在 GB_SGTEST=1 时挂载，正常游戏零影响。
using System.Collections;
using UnityEngine;

public class SgProbe : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_SGTEST") != "1") return;
        var go = new GameObject("SgProbe");
        DontDestroyOnLoad(go);
        go.AddComponent<SgProbe>();
    }

    static void L(string s) { Debug.Log("[SGPROBE] " + s); }

    IEnumerator Start()
    {
        yield return new WaitForSecondsRealtime(1.0f);

        var db = Resources.Load<WeaponDatabase>("Data/WeaponDatabase");
        if (db == null) { L("失败：载不到 WeaponDatabase"); Application.Quit(); yield break; }
        db.Rebuild();

        WeaponDefinition baseSg = db.Find("SG");
        if (baseSg == null) { L("失败：找不到 SG"); Application.Quit(); yield break; }
        float spread = baseSg.spreadDeg;

        string[] ids = { "SG", "SG+BLAST", "SG+BURN", "SG+FROST", "SG+FRAG", "SG+PIERCE", "SG+SIPHON" };
        int okCount = 0;
        foreach (var id in ids)
        {
            WeaponDefinition d = db.Find(id);
            if (d == null) { L("缺失：" + id); continue; }
            float perShot = d.damage * Mathf.Max(1, d.pelletCount);
            float dps = perShot / Mathf.Max(0.01f, d.fireInterval);
            bool pass = Mathf.Abs(d.damage - 3f) < 0.01f && d.pelletCount == 5
                        && Mathf.Abs(d.spreadDeg - spread) < 0.01f && d.closeBonusRange <= 0f;
            if (pass) okCount++;
            L("资产 " + id + "：单发=" + d.damage + " 弹丸=" + d.pelletCount + " 散射=" + d.spreadDeg + "°"
              + " 全中=" + perShot + " DPS=" + dps.ToString("0.#")
              + " 穿透/弹=" + d.pierceLimit + " 近距倍率=" + d.closeBonusMul
              + " → " + (pass ? "PASS" : "FAIL"));
        }
        L("资产整体：" + okCount + "/" + ids.Length + "（基准散射 " + spread + "°）");

        // ② 偏角分布：用资产里的真实 spreadDeg
        float maxDeg = 0f, sumDeg = 0f;
        int n = 3000, inside = 0;
        Vector3 fwd = Vector3.forward;
        for (int i = 0; i < n; i++)
        {
            Vector3 v = WeaponRuntime.SpreadDir(fwd, spread);
            float a = Vector3.Angle(fwd, v);
            if (a > maxDeg) maxDeg = a;
            sumDeg += a;
            if (a <= spread + 0.01f) inside++;
        }
        L("SpreadDir(" + spread + "°)：抽 " + n + " 次 最大偏角=" + maxDeg.ToString("0.000")
          + "° 平均=" + (sumDeg / n).ToString("0.00") + "° 在锥内=" + inside + "/" + n
          + " → " + (inside == n && maxDeg <= spread + 0.01f ? "PASS" : "FAIL"));

        // ③ 弹着圆 → 期望命中（圆盘均匀采样：命中概率 = (判定半径 / 弹着圆半径)^2）
        float tanS = Mathf.Tan(spread * Mathf.Deg2Rad);
        int pellets = Mathf.Max(1, baseSg.pelletCount);
        float[] dists = { 2f, 3f, 5f, 6f, 8f, 12f, 15f };
        foreach (var dd in dists)
        {
            float r = tanS * dd;
            float pS = Mathf.Clamp01(Mathf.Pow(0.25f / Mathf.Max(0.01f, r), 2f));
            float pB = Mathf.Clamp01(Mathf.Pow(0.45f / Mathf.Max(0.01f, r), 2f));
            L("距离 " + dd + "m：弹着圆半径=" + r.ToString("0.00") + "m"
              + " ｜小怪 中" + (pS * pellets).ToString("0.0") + "/" + pellets + " 伤" + (pS * pellets * baseSg.damage).ToString("0.0")
              + " ｜壮汉 中" + (pB * pellets).ToString("0.0") + "/" + pellets + " 伤" + (pB * pellets * baseSg.damage).ToString("0.0"));
        }

        yield return new WaitForSecondsRealtime(0.3f);
        L("测试结束（以上为纯几何推算，实际手感仍需一局实打）");
        Application.Quit();
    }
}
