// 【S3 · B03 · 2026-11-26】「敌人贴墙一条线」量化探针。
//
// 背景：v0.2gh10 真机日志里 `[越界拦截]` 出现 44 次，坐标恒为 ±38.2（= EnemyMovement 的
//   ArenaClamp 值本身）——这说明敌人每帧都被 clamp 往回推几十次（看到的 D1 小数位相同）。
//   「被推回来」本身不一定是 bug：玩家贴墙时怪也会跟到墙边。真正要区分的是两种情形：
//     ① 观感问题：怪确实站在墙边，但仍在**接近**/+**攻击**玩家 → 只是挤在一条线上；
//     ② 真 bug：怪被 clamp 与 NavMeshAgent 互相拉扯，**停在墙边不再前进**（僵死）。
//   靠猜没用，所以这里每 0.25s 采样一次，跑完一局打**一行**汇总，用数字判定属于哪种。
//
// 口径：
//   * 贴墙 = max(|x|,|z|) > ArenaClamp - 1.6（离钳制线 1.6m 内）
//   * 「接近」= 与玩家距离比上次采样小 0.05m 以上；「停滞」= 距离没变小（含停在原地）
//   * 最长连续贴墙时长 —— 直接回答「是不是一条线杵着」
//   * 贴墙且距玩家 > 12m 的样本数 —— 玩家在远处时怪还贴墙，基本就是寻路问题
//
// 只在跑局中采样；一局结束打一行、清零。**零玩法影响**（只读 transform，不写任何状态）。
// 关闭方式：环境变量 `GB_WALL=0`（发布包里就是正常日志的一行，便于以后回归对比）。

using System.Collections.Generic;
using UnityEngine;

public class ArenaWallTelemetry : MonoBehaviour
{
    public static ArenaWallTelemetry instance;

    const float SampleInterval = 0.25f;
    // 【S3·B03g · 2026-11-27】1.6 → 0.9：钳制线从 38.2 抬到 39.0 之后，1.6 的带子变成 37.4~39.0，
    //   把「只是沿着墙走路」的怪全算成贴墙（gh16 真机 39.1% / 远处 35% 其实大半是这个）。
    //   0.9m 才是「身体真的压到墙边」；带子随钳制线自动走，不再跟着数值漂。
    const float HugBand = 0.9f;          // 距钳制线多少米算「贴墙」
    const float NearPlayer = 12f;        // 玩家在这么近时贴墙属正常围殴
    // 钳制线只有一份真源：EnemyMovement.ArenaClamp（38.2）
    static float ArenaClamp { get { return EnemyMovement.ArenaClamp; } }

    float nextSample;

    // 一局的累计量
    int samples;          // 采样轮数（含空场）
    int enemySamples;     // 敌·样本数
    int hugSamples;
    int hugAdvance;
    int hugStall;
    int hugFar;           // 贴墙且玩家在远处
    int hugFarStall;      // 【新增】贴墙 + 距玩家远 + 没在接近 = 真·卡墙（这一项才是 bug 判据）
    float longestHugSec;
    readonly Dictionary<int, float> hugStart = new Dictionary<int, float>();   // 实例 id → 开始贴墙时间
    readonly Dictionary<int, float> lastDist = new Dictionary<int, float>();  // 实例 id → 上次与玩家距离
    readonly Dictionary<int, float> stallSince = new Dictionary<int, float>();   // 【S3·B03g】停滞起始时刻
    readonly HashSet<int> aliveScratch = new HashSet<int>();
    readonly List<int> staleScratch = new List<int>();

    bool wasRunning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Environment.GetEnvironmentVariable("GB_WALL") == "0") return;
        if (instance != null) return;
        var go = new GameObject("ArenaWallTelemetry");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<ArenaWallTelemetry>();
    }

    void Update()
    {
        var ld = LevelDirector.instance;
        bool running = ld != null && ld.IsRunning;

        if (running && !wasRunning) ResetRun();       // 新一局开始
        if (!running && wasRunning) Flush("局终");     // 一局结束 → 打一行
        wasRunning = running;

        if (!running) return;
        if (Time.unscaledTime < nextSample) return;
        nextSample = Time.unscaledTime + SampleInterval;
        Sample();
    }

    void ResetRun()
    {
        samples = 0; enemySamples = 0; hugSamples = 0;
        hugAdvance = 0; hugStall = 0; hugFar = 0; hugFarStall = 0;
        longestHugSec = 0f;
        hugStart.Clear();
        lastDist.Clear();
        stallSince.Clear();
        EnemyMovement.ClampCount = 0;   // 【S3·B03】每局重新计
    }

    void Sample()
    {
        GameObject pl = null;
        try { pl = GameObject.FindGameObjectWithTag("Player"); } catch { }
        Vector3 ppos = pl != null ? pl.transform.position : Vector3.zero;

        samples++;
        var all = EnemyHealth.All;
        if (all == null) return;

        // 【S3·B03 修】把本帧没出现的 id（死了/被回收）从两张表里踢掉。
        //   不踢会让「最长连续贴墙」跨局累加（实测出现过 742.7s > 整局 554.9s 的荒唐值）。
        if (aliveScratch.Count > 0 || all.Count > 0)
        {
            aliveScratch.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i] == null || all[i].isdead) continue;
                aliveScratch.Add(all[i].GetInstanceID());
            }
            staleScratch.Clear();
            foreach (var kv in hugStart) if (!aliveScratch.Contains(kv.Key)) staleScratch.Add(kv.Key);
            for (int i = 0; i < staleScratch.Count; i++) hugStart.Remove(staleScratch[i]);
            staleScratch.Clear();
            foreach (var kv in lastDist) if (!aliveScratch.Contains(kv.Key)) staleScratch.Add(kv.Key);
            for (int i = 0; i < staleScratch.Count; i++) lastDist.Remove(staleScratch[i]);
        }

        for (int i = 0; i < all.Count; i++)
        {
            var e = all[i];
            if (e == null || e.isdead) continue;

            int id = e.GetInstanceID();
            Vector3 p = e.transform.position;
            float edge = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.z));
            bool hug = edge > ArenaClamp - HugBand;

            enemySamples++;

            if (!hug)
            {
                if (hugStart.ContainsKey(id))
                {
                    float d = Time.unscaledTime - hugStart[id];
                    if (d > longestHugSec) longestHugSec = d;
                    hugStart.Remove(id);
                }
                lastDist.Remove(id);
                continue;
            }

            hugSamples++;
            if (!hugStart.ContainsKey(id)) hugStart[id] = Time.unscaledTime;

            float dist = pl != null ? Vector3.Distance(p, ppos) : -1f;
            if (dist > NearPlayer) hugFar++;

            float prev;
            if (lastDist.TryGetValue(id, out prev))
            {
                if (dist >= 0f && dist < prev - 0.05f) { hugAdvance++; stallSince.Remove(id); }   // 还在往玩家那边挪
                else
                {
                    hugStall++;                                         // 距离没变小 → 停着
                    // 但「停在玩家旁边打人」是正常围殴，只有「停在远处墙边」才是卡住
                    // 【S3·B03g】再加一个时间门槛：连续 2s 才算"卡住"，路过/绕路的 0.25s 采样不算
                    if (dist > NearPlayer)
                    {
                        float st;
                        if (!stallSince.TryGetValue(id, out st)) stallSince[id] = Time.time;
                        else if (Time.time - st >= 2f) hugFarStall++;
                    }
                }
            }
            if (dist >= 0f) lastDist[id] = dist;
        }
    }

    /// <summary>退出/切场景也要落一行 —— 否则探针那种「跑到一半直接 Quit」永远看不到数据。</summary>
    void OnApplicationQuit()
    {
        if (wasRunning) Flush("退出");
    }

    void Flush(string why)
    {
        // 仍在贴墙的也算进「最长连续」
        foreach (var kv in hugStart)
        {
            float d = Time.unscaledTime - kv.Value;
            if (d > longestHugSec) longestHugSec = d;
        }

        if (enemySamples <= 0)
        {
            Debug.Log("[贴墙] " + why + "：本局无敌人样本（采样 " + samples + " 轮）");
            return;
        }

        float pct = 100f * hugSamples / Mathf.Max(1, enemySamples);
        int judged = hugAdvance + hugStall;
        float advPct = judged > 0 ? 100f * hugAdvance / judged : 0f;
        float farPct = hugSamples > 0 ? 100f * hugFar / hugSamples : 0f;
        float farStallPct = hugSamples > 0 ? 100f * hugFarStall / hugSamples : 0f;

        // 【S3·B03 修 · 判据换口径】
        //   旧判据用「接近占比 ≤50% → 需修」—— 但**站在玩家旁边打人的怪本来就不接近**，
        //   真机两局分别报 30%/32% 就全被判成「需修」，把正常围殴当成了 bug。
        //   新判据只看「真·卡墙」＝ 贴墙 + 距玩家 >12m + 没在接近：
        //     ≤8%  → 正常（远处墙边的零星样本是路过/出生）
        //     ≥25% → 真卡墙，要修
        string verdict;
        if (hugSamples == 0) verdict = "正常（本局无贴墙样本）";
        else if (judged == 0) verdict = "灰色地带（贴墙但没采到距离）";
        else if (farStallPct <= 8f) verdict = "正常（远处卡墙 ≤8%）";
        else if (farStallPct >= 25f) verdict = "!! 真卡墙，需修";
        else verdict = "灰色地带（远处卡墙 " + farStallPct.ToString("F0") + "%）";

        Debug.Log("[贴墙] " + why + "：采样 " + samples + " 轮 · 敌·样本 " + enemySamples
            + " · 贴墙 " + hugSamples + "（" + pct.ToString("F1") + "%）"
            + " · 贴墙时接近 " + advPct.ToString("F0") + "% / 停滞 " + (100f - advPct).ToString("F0") + "%"
            + " · 贴墙且距玩家>" + NearPlayer.ToString("F0") + "m " + farPct.ToString("F0") + "%"
            + " · 贴墙+远+停 " + farStallPct.ToString("F0") + "%"
            + "（带=" + (ArenaClamp - HugBand).ToString("F1") + "~" + ArenaClamp.ToString("F1") + "）"
            + " · 最长连续 " + longestHugSec.ToString("F1") + "s"
            + " · 越界推回 " + EnemyMovement.ClampCount + " 次"
            + " → " + verdict);

        // Flush 之后清干净：一局一行，不跨局污染（再战时 IsRunning 可能一直是 true）
        hugStart.Clear();
        lastDist.Clear();
        stallSince.Clear();
        EnemyMovement.ClampCount = 0;   // 【S3·B03】每局重新计
    }
}
