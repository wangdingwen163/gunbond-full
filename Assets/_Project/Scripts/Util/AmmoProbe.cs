// GUNBOND · 料耗探针（试玩取证用 · 2026-11-14）
//
// 目的：你试玩时把「每一把枪每秒吃多少料、什么时候见底、枯竭窗口多久」记成数字，
//   玩完我从 Player.log 直接算，不用你报数。
//
// 开关：启动前设 **GB_AMMOLOG=1**（试玩_开料耗探针.bat 已替你设好）。
//   不开 = 完全惰性（只有一次字符串比较）。
//
// 产出（Player.log 里）：
//   [AMMO·发] 每发一条太长 → 改成**每 15 秒一段汇总**
//   [AMMO] t=15s | SG 弹 42 发 耗 24.9 料 最紧 3.1 | AR 弹 30 发 耗 5.4 料 ...
//   [AMMO·枯竭] 进入/离开枯竭窗口（0 料）
//   [AMMO·补给] 每次补给
using System.Collections.Generic;
using System.Text;
using UnityEngine;

public static class AmmoProbe
{
    /// <summary>默认**开启**（试玩取证期）。要关掉：启动前设 `GB_AMMOLOG=0`。
    ///   为什么默认开：环境变量靠启动器传，实测 .bat 在中文 Windows 上会把
    ///   `start "" "GUNBOND.exe"` 的引号解析成"窗口标题" → 开出一个空白 cmd 窗口，
    ///   玩家以为是游戏坏了。改成默认开 = 双击 exe 就能取证。</summary>
    public static readonly bool On =
        System.Environment.GetEnvironmentVariable("GB_AMMOLOG") != "0";

    class Row
    {
        public int shots;          // 正常射击次数
        public int weak;           // 0 料保底弱射次数
        public int hitZero;        // 打完后料归零的次数
        public decimal spent;      // 累计消耗（料）
        public decimal minMat = decimal.MaxValue;
        public float firstT = -1f, lastT;
    }

    static readonly Dictionary<string, Row> rows = new Dictionary<string, Row>();
    static readonly List<string> events = new List<string>();
    static decimal supplyTotal;
    static int supplyCount;
    static float lastDump;
    static Ticker ticker;

    class Ticker : MonoBehaviour
    {
        void Update()
        {
            // 【2026-11-20·暂停不刷】Time.timeScale=0（封面/暂停/结算）时 Time.time 是冻的，
            //   旧版照样每 15 秒（unscaled）打一行同一个 t=557s → 结算后日志被刷成废纸。
            if (Time.timeScale <= 0f) { lastDump = Time.unscaledTime; return; }
            if (Time.unscaledTime - lastDump >= 15f) Dump("定时");
        }
        void OnApplicationQuit() { Dump("退出"); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (!On || ticker != null) return;
        var go = new GameObject("AmmoProbe");
        Object.DontDestroyOnLoad(go);
        ticker = go.AddComponent<Ticker>();
        lastDump = Time.unscaledTime;
        Debug.Log("[AMMO] 料耗探针就绪（每 15s 一段汇总）");
    }

    static Row R(string id)
    {
        if (string.IsNullOrEmpty(id)) id = "?";
        Row r;
        if (!rows.TryGetValue(id, out r)) { r = new Row(); rows[id] = r; }
        return r;
    }

    /// <summary>每次真正扣料后调用。</summary>
    public static void Record(string id, decimal cost, decimal before, decimal after)
    {
        if (!On) return;
        var r = R(id);
        r.shots++;
        r.spent += cost;
        if (before < r.minMat) r.minMat = before;
        if (after <= 0m) r.hitZero++;
        if (r.firstT < 0f) r.firstT = Time.time;
        r.lastT = Time.time;
    }

    /// <summary>0 料保底弱射。</summary>
    public static void Weak(string id)
    {
        if (!On) return;
        R(id).weak++;
    }

    /// <summary>补给到账。</summary>
    public static void Supply(int amount, float t)
    {
        if (!On || amount <= 0) return;
        supplyTotal += amount;
        supplyCount++;
        events.Add("t=" + t.ToString("0") + "s 补给 +" + amount);
        if (events.Count > 40) events.RemoveAt(0);
    }

    /// <summary>枯竭窗口开关。</summary>
    public static void Famine(bool on, decimal mat)
    {
        if (!On) return;
        events.Add("t=" + Time.time.ToString("0") + "s " + (on ? "枯竭开始" : "枯竭结束")
                   + " 料=" + ((long)mat));
        Debug.Log("[AMMO·枯竭] " + (on ? "进入" : "离开") + " t=" + Time.time.ToString("0")
                  + "s 料=" + ((long)mat));
    }


    public static void Dump(string tag)
    {
        if (!On) return;
        lastDump = Time.unscaledTime;

        var sb = new StringBuilder();
        sb.Append("[AMMO] ").Append(tag).Append(" t=").Append(Time.time.ToString("0")).Append("s");
        if (rows.Count == 0) { sb.Append(" （还没开过枪）"); }
        else
        {
            foreach (var kv in rows)
            {
                var r = kv.Value;
                float span = Mathf.Max(1f, r.lastT - Mathf.Max(0f, r.firstT));
                sb.Append(" | ").Append(kv.Key)
                  .Append(" 射").Append(r.shots)
                  .Append(" 弱射").Append(r.weak)
                  .Append(" 耗").Append(r.spent.ToString("0.0"))
                  .Append(" 最紧").Append(r.minMat == decimal.MaxValue ? "-" : ((long)r.minMat).ToString())
                  .Append(" 见底").Append(r.hitZero)
                  .Append(" 均").Append((r.spent / (decimal)Mathf.Max(1f, span)).ToString("0.00")).Append("/s");
            }
        }
        sb.Append(" | 总补给 ").Append((long)supplyTotal).Append("（").Append(supplyCount).Append(" 次）");
        Debug.Log(sb.ToString());

        if (events.Count > 0)
        {
            var ev = new StringBuilder("[AMMO·事件] ");
            for (int i = 0; i < events.Count; i++) { if (i > 0) ev.Append(" / "); ev.Append(events[i]); }
            Debug.Log(ev.ToString());
            events.Clear();
        }
    }
}
