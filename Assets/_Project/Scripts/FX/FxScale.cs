using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 【P2-C5】战斗特效强度总控。
///
/// 为什么需要：导入包的敌人 HitParticles 默认 startLifetime = **5 秒**、
/// startSpeed = 10、maxNumParticles = 20 —— 每次受击都在**玩家眼前**撒一把
/// 要飞 5 秒才散的火花。好几只敌人同时在打，屏幕就被火花糊住，看不清附近场景。
///
/// 做法：每个粒子系统在「创建 / 初始化」时调一次 Apply()，按 value 缩放
/// 尺寸 / 速度 / 寿命 / 发射量。**幂等** —— 会记住原始值，反复调不会越缩越小，
/// 所以调试面板可以随时改 value 并 ApplyAll() 立即看效果。
/// </summary>
public static class FxScale
{
    /// <summary>特效强度。1 = 原始大小，越小越清爽。默认 0.35。</summary>
    public static float value = 0.35f;

    /// <summary>可选的档位，给调试面板循环用。</summary>
    public static readonly float[] Steps = { 1.0f, 0.7f, 0.5f, 0.35f, 0.2f, 0.1f };

    // 原始倍率缓存（InstanceID -> [size, speed, lifetime, rateOverTime, rateOverDistance]）
    static readonly Dictionary<int, float[]> originals = new Dictionary<int, float[]>();

    public static void Apply(ParticleSystem ps)
    {
        if (ps == null)
            return;

        float s = Mathf.Clamp(value, 0.05f, 1f);
        int id = ps.GetInstanceID();

        float[] o;
        if (!originals.TryGetValue(id, out o))
        {
            var m0 = ps.main;
            var e0 = ps.emission;
            o = new float[]
            {
                m0.startSizeMultiplier,
                m0.startSpeedMultiplier,
                m0.startLifetimeMultiplier,
                e0.rateOverTimeMultiplier,
                e0.rateOverDistanceMultiplier,
            };
            originals[id] = o;
        }

        var main = ps.main;
        main.startSizeMultiplier = o[0] * s;
        // 速度不按同比例缩：缩太狠火花会「贴脸不散」，看着更糊
        main.startSpeedMultiplier = o[1] * Mathf.Lerp(0.45f, 1f, s);
        main.startLifetimeMultiplier = o[2] * s;

        var em = ps.emission;
        em.rateOverTimeMultiplier = o[3] * s;
        em.rateOverDistanceMultiplier = o[4] * s;
    }

    /// <summary>对场景里所有粒子系统生效（含未激活）。给调试面板实时调参用。</summary>
    public static void ApplyAll()
    {
        var all = Object.FindObjectsOfType<ParticleSystem>(true);
        for (int i = 0; i < all.Length; i++)
            Apply(all[i]);
    }

    /// <summary>按倍率缩放一盏灯（枪口火光那种）。</summary>
    public static void ApplyLight(Light l)
    {
        if (l == null)
            return;
        float s = Mathf.Clamp(value, 0.05f, 1f);
        l.intensity *= s;
        l.range *= Mathf.Lerp(0.5f, 1f, s);
    }

    /// <summary>换档位（调试面板用）。</summary>
    public static void SetValue(float v)
    {
        value = Mathf.Clamp(v, 0.05f, 1f);
        ApplyAll();
    }
}
