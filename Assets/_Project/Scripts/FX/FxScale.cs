using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 【P2-C5】战斗特效强度总控。
///
/// 为什么需要：
///   * 导入包的敌人 HitParticles 默认 startLifetime = 5 秒、startSpeed = 10
///     → 每次受击都在玩家眼前撒一把 5 秒不散的火花。
///   * 爆炸特效（ExplosionEffect04/002）**没有 Light**，但一个 prefab 里有
///     5~9 个粒子系统、每个 maxParticles 高达 1000~3000，而且靠 **Burst 爆发**
///     出粒子 → 合成武器（爆裂 / 破片）一开火就整屏过曝。
///
/// 做法：每个粒子系统在「创建 / 初始化」时调一次 Apply()，
///       按 value 缩放 尺寸 / 速度 / 寿命 / 发射量 / **Burst 爆发数** / maxParticles。
/// **幂等** —— 记住原始值，反复调不会越缩越小，所以调试面板可以随时改并立即看效果。
/// </summary>
public static class FxScale
{
    /// <summary>特效强度。1 = 原始大小，越小越清爽。默认 0.35。</summary>
    public static float value = 0.35f;

    /// <summary>爆炸额外再乘一档（爆炸的粒子量基数太大，同样倍数还是过曝）。
    ///   鼎文实测：全局调到 0.1 时爆炸才舒服（当时本系数 0.5 → 爆炸实际 0.05），
    ///   而普通枪口 0.35 正好。
    ///   调试面板可按 **8 / 9** 实时调这个值。
    ///   → 所以把爆炸单独压到 0.35 x 0.3 ≈ 0.105，普通枪口维持 0.35。</summary>
    public static float explosionExtra = 0.15f;   // 0.35 x 0.15 ≈ 0.0525，对上鼎文的口味

    /// <summary>可选的档位，给调试面板循环用。</summary>
    public static readonly float[] Steps = { 1.0f, 0.7f, 0.5f, 0.35f, 0.2f, 0.1f };

    sealed class Orig
    {
        public float size, speed, life, rateOT, rateOD;
        public int maxParticles;
        public float[] burstCounts;   // <0 = 该 burst 不是常数，跳过
    }

    static readonly Dictionary<int, Orig> originals = new Dictionary<int, Orig>();

    public static void Apply(ParticleSystem ps)
    {
        Apply(ps, 1f);
    }

    /// <summary>mul 是额外倍率（爆炸用 ExplosionExtra）。基于原始值计算，所以可重复调用。</summary>
    public static void Apply(ParticleSystem ps, float mul)
    {
        if (ps == null)
            return;

        float s = Mathf.Clamp(value, 0.05f, 1f) * Mathf.Clamp(mul, 0.05f, 1f);
        int id = ps.GetInstanceID();

        Orig o;
        if (!originals.TryGetValue(id, out o))
        {
            var m0 = ps.main;
            var e0 = ps.emission;
            o = new Orig
            {
                size = m0.startSizeMultiplier,
                speed = m0.startSpeedMultiplier,
                life = m0.startLifetimeMultiplier,
                rateOT = e0.rateOverTimeMultiplier,
                rateOD = e0.rateOverDistanceMultiplier,
                maxParticles = m0.maxParticles,
                burstCounts = new float[e0.burstCount],
            };
            for (int i = 0; i < e0.burstCount; i++)
            {
                ParticleSystem.Burst b = e0.GetBurst(i);
                if (b.count.mode == ParticleSystemCurveMode.Constant)
                    o.burstCounts[i] = b.count.constant;
                else if (b.count.mode == ParticleSystemCurveMode.TwoConstants)
                    o.burstCounts[i] = b.count.constantMax;
                else
                    o.burstCounts[i] = -1f;
            }
            originals[id] = o;
        }

        var main = ps.main;
        main.startSizeMultiplier = o.size * s;
        // 速度不按同比例缩：缩太狠火花会「贴脸不散」，看着更糊
        main.startSpeedMultiplier = o.speed * Mathf.Lerp(0.45f, 1f, s);
        main.startLifetimeMultiplier = o.life * s;
        main.maxParticles = Mathf.Max(1, Mathf.RoundToInt(o.maxParticles * Mathf.Max(0.12f, s)));

        var em = ps.emission;
        em.rateOverTimeMultiplier = o.rateOT * s;
        em.rateOverDistanceMultiplier = o.rateOD * s;

        // ★ 爆炸主要靠 burst 出粒子，不缩 burst = 白缩
        int n = Mathf.Min(o.burstCounts.Length, em.burstCount);
        for (int i = 0; i < n; i++)
        {
            if (o.burstCounts[i] < 0f)
                continue;
            ParticleSystem.Burst b = em.GetBurst(i);
            b.count = new ParticleSystem.MinMaxCurve(Mathf.Max(1f, Mathf.Round(o.burstCounts[i] * s)));
            em.SetBurst(i, b);
        }
    }

    /// <summary>对整个层级里的所有粒子系统生效（爆炸 prefab 有 5~9 个）。</summary>
    public static void ApplyIn(GameObject go, float mul)
    {
        if (go == null)
            return;
        ParticleSystem[] list = go.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < list.Length; i++)
            Apply(list[i], mul);
    }

    /// <summary>爆炸专用：额外再压一档。</summary>
    public static void ApplyExplosion(GameObject go)
    {
        ApplyIn(go, explosionExtra);
    }

    /// <summary>对场景里所有粒子系统生效（含未激活）。给调试面板实时调参用。</summary>
    public static void ApplyAll()
    {
        ParticleSystem[] all = Object.FindObjectsOfType<ParticleSystem>(true);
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
