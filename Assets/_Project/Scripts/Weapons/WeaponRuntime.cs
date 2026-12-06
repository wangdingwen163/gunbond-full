using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 数据驱动的武器执行器 —— P2-B3。
///
/// 【它是什么】
/// 一个类吃掉原来的 10 个武器类。行为由 <see cref="WeaponDefinition.fireMode"/> 决定，
/// 数值全部来自定义资产。**本类不存任何数值** —— 想调枪就改资产，不改代码。
///
/// 【对应关系（迁移对照表）】
///   Single     ← AssaultRifle / WeaponFlameMG
///   Pierce     ← SniperRifle / WeaponSniperAssault / WeaponFlameSniper
///   Explosion  ← GrenadeLauncher / WeaponAssaultNade / WeaponSniperNade
///   Jet        ← WeaponFlamethrower / WeaponFlameNade
///
/// 【重要：只换执行方式，不改手感】
/// 本类是「原行为 + 数据」的等价实现。与原代码的差异只有一处（有意为之）：
/// 原代码各武器自己 `GetComponent<AudioSource>()`，个别类会在缺失时 AddComponent；
/// 这里统一「缺了就补一个」，不影响听感。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(400)]
public class WeaponRuntime : MonoBehaviour
{
    [Tooltip("该武器用哪条定义。运行时可被 GunManager 换掉。")]
    public WeaponDefinition def;

    /// <summary>【v0.2e】累计真实开火次数（含保底射击 / 喷射）。
    ///   用途：准星开火反馈 + 教学切片第 3 步「开火 ≥ 5 发」判定。只增不减。</summary>
    public static int ShotsFired;
    /// <summary>【v0.2gh8】弱射发数（只作验收/遥测，HUD 不读）。</summary>
    public static int WeakShotsFired;

    // ---- 缓存组件（原代码每个类各自缓存一遍，这里只缓存一次）----
    AudioSource audioSource;
    Light muzzleLight;
    LineRenderer line;
    ParticleSystem muzzle;
    ParticleSystem jet;
    Light jetLight;

    readonly HashSet<EnemyHealth> seen = new HashSet<EnemyHealth>();

    float time;
    float lightTimer;
    float laserTimer;
    string loggedDefId;   // 【P3-11c】换枪时打一次自证
    float nextShotSound;
    float lastHitExplodeAt;
    int mask;
    bool cached;

    // 与原代码一致的时序常量
    const float LightDuration = 0.1f;
    const float LaserDuration = 0.1f;
    const float ShotSoundGap = 0.12f;
    const float MaxRayDistance = 100f;
    const float MouseAimFallback = 20f;

    /// <summary>给 GunManager 用来换枪（只换数据，不换组件）。</summary>
    /// <summary>【P2.5·S5-5】开火音事件名：融合枪（id 形如 AR_BURN）折回基础枪（AR）—— 30 融合共用基础枪开火音</summary>
    string FireEventId()
    {
        string id = def != null ? def.id : null;
        if (string.IsNullOrEmpty(id)) return null;
        // 【P2.5-79】融合枪 id 形如 AR+BURN / FT+BURN（用 '+' 拼元素名）。
        //   原来按 '_' 切 —— 融合 id 里根本没有 '_' ⇒ 切不掉 ⇒ 事件名 "SFX_Fire_AR+BURN" 库里不存在
        //   ⇒ 所有融合枪都在走「回退旧 clip」的错路（实测：FT+BURN 本该是喷火声，实际是别的）。
        int cut = id.IndexOf('+');
        if (cut <= 0) cut = id.IndexOf('_');   // 兜底：老写法 xxx_YYY
        if (cut > 0) id = id.Substring(0, cut);
        return "SFX_Fire_" + id;
    }

    public void Configure(WeaponDefinition d)
    {
        def = d;
        CombatUtil.ammoLogId = d != null ? d.id : "";   // 料耗探针按枪 id 分桶
        time = 999f;      // 【R14】首发立即就绪：以前 time=0 → 换 SR 要先干等 1.0s（SG 0.6s），点第一下没反应
        nextShotSound = 0f;
        fireBufferedUntil = 0f;
    }

    void Awake()
    {
        Cache();
    }

    void Cache()
    {
        if (cached)
            return;

        mask = LayerMask.GetMask("shootable");

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        muzzleLight = GetComponent<Light>();
        line = GetComponent<LineRenderer>();
        muzzle = GetComponent<ParticleSystem>();

        // 【P2-C5】枪口粒子 / 火光按特效总强度缩放
        //   （导入包默认开得很大，连射 / 喷火时直接糊住画面）
        FxScale.Apply(muzzle);
        FxScale.ApplyLight(muzzleLight);

        if (line != null)
            line.enabled = false;
        if (muzzleLight != null)
            muzzleLight.enabled = false;

        GunMuzzle.Ensure(this);
        cached = true;
    }

    void OnDisable()
    {
        if (line != null)
            line.enabled = false;
        if (muzzleLight != null)
            muzzleLight.enabled = false;
        SetJet(false);
        if (jet != null)
            jet.gameObject.SetActive(false);
        time = 0f;
        nextShotSound = 0f;
    }

    [Header("【P3-7 治根 · B】0 料保底射击")]
    public bool weakShotEnabled = true;
    public float weakDamageMul = 0.15f;    // 伤害 = def.damage * 此系数（**刻意不吃增益乘区**）
    public float weakIntervalMul = 1.6f;   // 射速更慢（间隔 × 此系数）

    /// <summary>【v0.2gh8 · P1】当前是不是「料不够、只能弱射」——HUD 用它，而不是「料 == 0」。</summary>
    public static bool weakNow;

    // 【R14】输入缓冲窗口（秒）：点射枪按下即记，冷好补发
    public const float FireBuffer = 0.25f;
    float fireBufferedUntil;

    void Update()
    {
        if (def == null)
            return;

        time += Time.deltaTime;

        // 枪口灯 / 激光 自动熄灭（沿用原代码）
        if (muzzleLight != null && muzzleLight.enabled)
        {
            lightTimer += Time.deltaTime;
            if (lightTimer >= LightDuration)
                muzzleLight.enabled = false;
        }
        if (line != null && line.enabled)
        {
            laserTimer += Time.deltaTime;
            if (laserTimer >= LaserDuration)
                line.enabled = false;
        }

        // 【P3-11c】换枪时打一行"融合代价"自证（只在 def 变化时打一次）
        if (def != null && loggedDefId != def.id)
        {
            loggedDefId = def.id;
            bool fz = CombatUtil.IsFusion(def);
            Debug.Log("[P3-11c] 装备 " + def.id + " 融合=" + (fz ? "是" : "否")
                + "  基础间隔 " + def.fireInterval.ToString("F3")
                + "s -> 实际 " + CombatUtil.FireInterval(def.fireInterval, fz).ToString("F3") + "s");
        }

        if (!CombatUtil.CanFire())
        {
            if (def.fireMode == WeaponFireMode.Jet)
                SetJet(false);
            return;
        }

        bool wantFire = InputHub.FireHeld;
        // 【v0.2gh8 · P1】开火前先判「付得起」。
        //   旧写法 starving 只在料正好 == 0 时成立，而下面的主分支只判冷却、不判料：
        //   SpendAmmo 把料扣成 0 就夹住 ⇒ 0 料照样开 100% 伤害的正常枪，
        //   弱射那条 else-if 永远走不到（实测 1770 发 / 0 弱射）。
        //   现在料不够就只给弱射，「材料 = 子弹」才真的成立。
        bool canAfford = MaterialWallet.mat >= CombatUtil.AmmoCost((decimal)def.ammoCost);
        bool starving = !canAfford;
        weakNow = starving;
        bool hold = wantFire && !starving;

        // 【R14 2026-10-23】输入缓冲：鼎文反馈「霰弹/狙击要点两次才出子弹」。
        //   这两个恰好是间隔最长的点射枪（SR 1.0s / SG 0.6s），玩家习惯「点一下」。
        //   点按落在冷却里 → GetButton 只真 1~2 帧 → 这一下被完全吞掉，必须再点一次。
        //   做法：记住「刚才想开火」0.25s，冷好立刻补发（按住本来就连发，不必缓冲）。
        //   只在「按下那一帧」记缓冲：按住靠 hold 本身就连发了，不需要再刷缓冲，
        //   否则松手后还会多打一发（0.2s 的枪尤其明显）。
        if (InputHub.FireDown) fireBufferedUntil = Time.time + FireBuffer;
        // 【v0.2gh8 · P1b】wantShot 必须看「想不想开火」，不能看 hold ——
        //   hold = wantFire && !starving，付不起时恒 false，于是 0 料时 wantShot 也 false，
        //   弱射分支照样进不去（实测 t=6~13s 只打出 1 发、弱射 0 发）。
        bool wantShot = wantFire || Time.time <= fireBufferedUntil;

        if (def.fireMode == WeaponFireMode.Jet)
        {
            SetJet(hold);

            if (hold && time >= CombatUtil.FireInterval(def.fireInterval, CombatUtil.IsFusion(def)))
                ShootJet();

            if (hold && Time.time >= nextShotSound)
            {
                nextShotSound = Time.time + ShotSoundGap;
                if (def != null && def.frostOnHit) FrostShotSynth.Play(audioSource);   // 【③】霜冻枪声走合成，不再复用"青蛙叫"那条 clip
        else CombatUtil.PlayGunShot(audioSource, FireEventId());
            }
            else if (!hold)
            {
                nextShotSound = 0f;
            }

            // 【P3-7 B】喷射枪在 0 料时也要有保底动作，否则锁死依旧
            if (wantShot && starving && weakShotEnabled
                && time >= CombatUtil.FireInterval(def.fireInterval, CombatUtil.IsFusion(def)) * Mathf.Max(1f, weakIntervalMul))
                ShootWeak();
            return;
        }

        if (wantShot && canAfford && time >= CombatUtil.FireInterval(def.fireInterval, CombatUtil.IsFusion(def)))
        {
            fireBufferedUntil = 0f;   // 缓冲只兑现一次，不叠成连发
            Shoot();
        }
        else if (wantShot && !canAfford && weakShotEnabled
                 && time >= CombatUtil.FireInterval(def.fireInterval, CombatUtil.IsFusion(def)) * Mathf.Max(1f, weakIntervalMul))
            ShootWeak();
    }

    /// <summary>【P3-7 治根 · B】0 料保底射击：不耗料、不吃增益乘区、伤害极低。
    ///   目的不是「能打赢」，而是**永远还有一个能推动循环的动作**（弱输出 -&gt; 能击杀 -&gt; 能回料）。
    ///   保底击杀同样会走 EnemyHealth 的掉落逻辑 =&gt; 天然满足「保底击杀也计入掉落」。</summary>
    /// <summary>【v0.2gh10 · P5】弱射伤害。
    ///   榴弹系（GL / GL+*）在资产里 `damage = 0`，伤害全在 `explosionDamage`，
    ///   旧公式 `def.damage * 0.3` 直接得 0 → Max(1,..) = **1 点**，
    ///   于是枯竭期用榴弹打 10 血小怪要 10 发（1.6s/发）＝ 5 杀永远做不到。
    ///   实测：11-25 第 7 局两次枯竭判负，全 0 杀 / 1 杀，弱射面板只涨了 2~5 发。</summary>
    public int ComputeWeakDamage(WeaponDefinition d, bool famine)
    {
        if (d == null) return 1;
        float baseDmg = d.damage > 0f ? d.damage : d.explosionDamage;
        // 枯竭期 ×3（0.15 → 0.45）：实测 ×2 时榴弹系 3 点、要 4 发一杀 = 6.4s/只，
        //   5 只 32s > 25s 窗口 ⇒ 出口②仍然不可达。×3 后最慢的 GL 也能 2 发一杀（3.2s/只）。
        float mul = weakDamageMul * (famine ? 3f : 1f);
        // 用「四舍五入（半数进位）」而不是 Mathf.RoundToInt —— 后者是银行家舍入：
        //   GL 10×0.45 = 4.5 会被舍成 4，于是又要 3 发一杀（实测表里就是这样）。
        return Mathf.Max(1, Mathf.FloorToInt(baseDmg * mul + 0.5f));
    }

    void ShootWeak()
    {
        time = 0f;
        ShotsFired++;
        WeakShotsFired++;
        AmmoProbe.Weak(def != null ? def.id : "?");
        PlayMuzzle();

        Vector3 origin, dir, vis;
        float dist;
        ComputeShot(out origin, out dir, out dist, out vis);

        // 【v0.2gc · 2026-11-20】打空时弹道终点 = 准星落点，而不是「射线上 100 米外」。
        //   打地面（没打到怪）时 hitscan 什么都打不到（地面不在射击 mask 里），
        //   旧代码 end = origin + dir*dist，于是弹道整条贴在相机射线上 ——
        //   正交相机下退化成 7 像素的一个点，看起来就是「子弹不飞向准星」。
        Vector3 end = AimSolver.HasSolution ? AimSolver.HitPoint : origin + dir * dist;
        RaycastHit hit;
        if (CombatUtil.HitscanAssist(origin, dir, dist, mask, out hit))
        {
            end = OnAimRay(origin, dir, hit.point);   // 【v0.2gc】视觉终点钉在准星上
            // 【P1 · 2026-11-23】枯竭期弱射 ×2（0.15 → 0.30）：让“站住打 7 只”从死路变高风险路，
            //   仍不吃增益乘区，只是给绝境一点反击能力。
            int dmg = ComputeWeakDamage(def, FamineGuard.isFamine);
            // 【P1 · 2026-11-23】真绕过玩家乘区：旧注释写“刻意绕过 PlayerDamage”，
            //   但 HurtEnemy 内部就是 PlayerDamage ⇒ 弱射偷偷吃 damageMul / fusedDamageMul。
            //   现在直接走 takedamage，只保留目标侧修正（首击减免 / 冰冻易伤 /
            //   处决乘区 / 正面盾 / 骨甲），不再食玩家增益。
            EnemyHealth weakTarget = FindEnemy(hit.collider);
            if (weakTarget != null) weakTarget.takedamage(dmg, hit.point);
            else CombatUtil.HurtEnemy(hit.collider, dmg, hit.point);
            if (weakTarget != null)
            {
                ConfirmHit();
                // 【P5】弱射击杀上报：脱险计数只认这条路径
                if (weakTarget.isdead) FamineGuard.NoteWeakKill();
            }
        }
        GunMuzzle.FlashOn(this, vis, end);
    }

    // ============================================================
    // 开火
    // ============================================================

    void Shoot()
    {
        time = 0f;
        ShotsFired++;
        CombatUtil.SpendAmmo((decimal)def.ammoCost);
        PlayMuzzle();

        switch (def.fireMode)
        {
            case WeaponFireMode.Single:
                FireSingle();
                break;
            case WeaponFireMode.Pierce:
                FirePierce();
                break;
            case WeaponFireMode.Explosion:
                FireExplosion();
                break;
        }
    }

    void PlayMuzzle()
    {
        if (muzzle != null)
            muzzle.Play();
        if (muzzleLight != null)
        {
            muzzleLight.enabled = true;
            lightTimer = 0f;
        }
        if (def != null && def.frostOnHit) FrostShotSynth.Play(audioSource);   // 【③】霜冻枪声走合成，不再复用"青蛙叫"那条 clip
        else CombatUtil.PlayGunShot(audioSource, FireEventId());
    }

    /// <summary>单发：一条射线打一个目标。</summary>
    void FireSingle()
    {
        Vector3 origin, dir, vis;
        float dist;
        ComputeShot(out origin, out dir, out dist, out vis);

        // 【v0.2gc · 2026-11-20】打空时弹道终点 = 准星落点，而不是「射线上 100 米外」。
        //   打地面（没打到怪）时 hitscan 什么都打不到（地面不在射击 mask 里），
        //   旧代码 end = origin + dir*dist，于是弹道整条贴在相机射线上 ——
        //   正交相机下退化成 7 像素的一个点，看起来就是「子弹不飞向准星」。
        Vector3 end = AimSolver.HasSolution ? AimSolver.HitPoint : origin + dir * dist;
        RaycastHit hit;
        if (CombatUtil.HitscanAssist(origin, dir, dist, mask, out hit))
        {
            end = OnAimRay(origin, dir, hit.point);   // 【v0.2gc】视觉终点钉在准星上
            EnemyHealth enemy = FindEnemy(hit.collider);
            bool killed = CombatUtil.HurtEnemy(hit.collider, HitDamage(hit.point), hit.point, 0f, false, def.ignoreBoneArmor);
            if (enemy != null) ConfirmHit();
            ApplyOnHit(enemy, killed, hit.point);
        }

        GunMuzzle.FlashOn(this, vis, end);
    }

    /// <summary>穿透：一条射线命中路径上多个目标（pierceLimit 限制个数，<=0 为不限）。
    ///   【2026-11-14 · SG 重做】pelletCount > 1 ⇒ 霰弹：打 pelletCount 条散射射线，每颗独立 walked 一遍本流程。
    ///   为什么不再用「近距离 ×1.4」：6 伤 ×1.4 = 8.4 取整只有 8（+33%），玩家感知不到；
    ///   改成真散射后，**贴脸全中 5×3=15、远距离只中 1~2 发**，落差靠几何自然产生，不需要魔法倍率。</summary>
    void FirePierce()
    {
        Vector3 origin, dir, vis;
        float dist;
        ComputeShot(out origin, out dir, out dist, out vis);

        int limit = def.pierceLimit <= 0 ? int.MaxValue : def.pierceLimit;
        int pellets = Mathf.Max(1, def.pelletCount);
        // 【v0.2gc · 2026-11-20】打空时弹道终点 = 准星落点，而不是「射线上 100 米外」。
        //   打地面（没打到怪）时 hitscan 什么都打不到（地面不在射击 mask 里），
        //   旧代码 end = origin + dir*dist，于是弹道整条贴在相机射线上 ——
        //   正交相机下退化成 7 像素的一个点，看起来就是「子弹不飞向准星」。
        Vector3 end = AimSolver.HasSolution ? AimSolver.HitPoint : origin + dir * dist;
        float bestDist = float.MaxValue;
        int totalHits = 0;
        float totalRaw = 0f;

        for (int p = 0; p < pellets; p++)
        {
            Vector3 pdir = pellets > 1 ? SpreadDir(dir, def.spreadDeg) : dir;
            int pierced = 0;

            seen.Clear();
            RaycastHit[] hits = CombatUtil.HitscanAllAssist(origin, pdir, dist, mask);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            for (int i = 0; i < hits.Length; i++)
            {
                EnemyHealth enemy = FindEnemy(hits[i].collider);
                if (enemy == null || enemy.isdead || !seen.Add(enemy))
                    continue;

                float raw = HitDamage(hits[i].point);
                bool killed = CombatUtil.HurtEnemy(hits[i].collider, raw, hits[i].point, 0f, false, def.ignoreBoneArmor);
                SoundLibrary.PlayAtLimited("SFX_Elem_Pierce_Hit", hits[i].point, 0.9f, 0.04f, 2);   // 霰弹 5 弹丸会叠 5 声
                ConfirmHit();
                if (hits[i].distance < bestDist) { bestDist = hits[i].distance; end = OnAimRay(origin, pdir, hits[i].point); }
                ApplyOnHit(enemy, killed, hits[i].point);

                totalHits++; totalRaw += raw;
                pierced++;
                if (pierced >= limit)
                    break;
            }
        }

        if (pellets > 1 && System.Environment.GetEnvironmentVariable("GB_SGLOG") == "1")
            Debug.Log("[SG] 弹丸=" + pellets + " 命中段=" + totalHits + " 原始总伤=" + totalRaw.ToString("0.#")
                      + " 最近命中距离=" + (bestDist == float.MaxValue ? -1f : bestDist).ToString("0.0") + "m");

        if (def.fireTrail)
            FlameTrail.Spawn(vis, end, def.trailDuration, def.trailDps, limit == int.MaxValue ? 3 : limit);

        GunMuzzle.FlashOn(this, vis, end);
    }

    /// <summary>
    /// 爆炸：可选「沿射线直伤」+ 在 anchor 处引爆。
    ///   * anchor = HitPoint  → 没打到东西就不炸（原 GrenadeLauncher / WeaponAssaultNade）
    ///   * anchor = AimPoint  → 打不打到都炸（原 WeaponSniperNade）
    ///   * damage > 0         → 先沿射线穿透直伤（原 WeaponSniperNade 的激光段）
    /// </summary>
    void FireExplosion()
    {
        Vector3 origin, dir, vis;
        float dist;
        ComputeShot(out origin, out dir, out dist, out vis);

        // 【v0.2gc · 2026-11-20】打空时弹道终点 = 准星落点，而不是「射线上 100 米外」。
        //   打地面（没打到怪）时 hitscan 什么都打不到（地面不在射击 mask 里），
        //   旧代码 end = origin + dir*dist，于是弹道整条贴在相机射线上 ——
        //   正交相机下退化成 7 像素的一个点，看起来就是「子弹不飞向准星」。
        Vector3 end = AimSolver.HasSolution ? AimSolver.HitPoint : origin + dir * dist;
        RaycastHit hit;
        bool got = CombatUtil.HitscanAssist(origin, dir, dist, mask, out hit);
        if (got)
            end = OnAimRay(origin, dir, hit.point);   // 【v0.2gc】视觉终点钉在准星上（引爆点仍用真实 hit.point）

        // 直伤段（GrenadeLauncher / AssaultNade 的 damage = 0，不走这里）
        if (def.damage > 0f)
        {
            int limit = def.pierceLimit <= 0 ? int.MaxValue : def.pierceLimit;
            int pierced = 0;
            seen.Clear();
            RaycastHit[] hits = CombatUtil.HitscanAllAssist(origin, dir, dist, mask);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                EnemyHealth enemy = FindEnemy(hits[i].collider);
                if (enemy == null || enemy.isdead || !seen.Add(enemy))
                    continue;
                bool killed = CombatUtil.HurtEnemy(hits[i].collider, HitDamage(hits[i].point), hits[i].point, 0f, false, def.ignoreBoneArmor);
                ConfirmHit();
                ApplyOnHit(enemy, killed, hits[i].point);
                pierced++;
                if (pierced >= limit)
                    break;
            }
        }

        Vector3 center;
        if (def.explosionAnchor == ExplosionAnchor.AimPoint)
        {
            center = end;
        }
        else
        {
            if (!got || hit.collider == null)
            {
                // 【P3-14c】纯榴弹打空：炮弹只飞 12m 就消失（原逻辑不引爆）。
                //   不能拿 100m 的射线终点 —— 否则炮弹会飞过整个屏幕，拖尾看起来又像一条长激光。
                Vector3 missEnd = vis + dir * Mathf.Min(dist, 12f);
                LaunchShell(vis, missEnd);
                if (def.damage > 0f)
                    GunMuzzle.FlashOn(this, vis, end);
                return;
            }
            center = hit.point;
        }

        // 【P3-14c】榴弹改成伪炮弹：飞到了才爆。snapshot 防止中途换枪把新枪的数值带进旧炮弹。
        WeaponDefinition snap = def;
        LaunchShell(vis, center, delegate { ExplodeAt(center, snap); });

        // 只有「带直伤段」的狙击榴弹保留激光；纯榴弹不再画那条线
        if (def.damage > 0f)
            GunMuzzle.FlashOn(this, vis, end);
    }

    void LaunchShell(Vector3 from, Vector3 to, System.Action onArrive = null)
    {
        ShellProjectile.Launch(from, to, onArrive);
    }

    /// <summary>喷射：沿朝向的锥 + 近身球，同一敌人只吃一次。</summary>
    void ShootJet()
    {
        time = 0f;
        ShotsFired++;
        CombatUtil.SpendAmmo((decimal)def.ammoCost);

        Vector3 origin = transform.position;
        Vector3 dir = AimSolver.HasSolution ? AimSolver.HorizontalDir : transform.forward;

        seen.Clear();

        RaycastHit[] hits = Physics.SphereCastAll(origin, CombatUtil.ScaleRadius(def.jetRadius), dir, def.jetRange, mask);
        for (int i = 0; i < hits.Length; i++)
            JetHit(seen, hits[i].collider, hits[i].point);

        Collider[] close = Physics.OverlapSphere(origin + dir * 0.4f, def.jetRadius * 0.8f, mask);
        for (int i = 0; i < close.Length; i++)
            JetHit(seen, close[i], close[i].ClosestPoint(origin));
    }

    void JetHit(HashSet<EnemyHealth> seenSet, Collider col, Vector3 point)
    {
        EnemyHealth enemy = FindEnemy(col);
        if (enemy == null || enemy.isdead || !seenSet.Add(enemy))
            return;

        bool killed = CombatUtil.HurtEnemy(col, HitDamage(point), point, def.damageMergeWindow, false, def.ignoreBoneArmor);
        ApplyOnHit(enemy, killed, point);
    }

    // ============================================================
    // 附加效果 / 爆炸
    // ============================================================

    /// <summary>【2026-11-14 · 4a】本发有效伤害：霰弹近距（≤closeBonusRange）时 × closeBonusMul。
    ///   原因：射速与单发上 SG/SR 数值几乎完全重叠，玩家分不清定位；霰弹改成「贴脸才疼」。</summary>
    /// <summary>【2026-11-14 · SG 霰弹】在以 dir 为轴、半角 deg 度的圆锥内取一个随机方向（圆盘均匀覆盖）。
    ///   纯函数，探针可直接调用验证偏角范围。</summary>
    public static Vector3 SpreadDir(Vector3 dir, float deg)
    {
        if (deg <= 0.01f) return dir;
        Vector3 f = dir.normalized;
        float r = Mathf.Sqrt(Random.value) * Mathf.Tan(deg * Mathf.Deg2Rad);
        float a = Random.value * Mathf.PI * 2f;
        Vector3 right = Vector3.Cross(Vector3.up, f);
        if (right.sqrMagnitude < 1e-6f) right = Vector3.Cross(Vector3.forward, f);
        right.Normalize();
        Vector3 up = Vector3.Cross(f, right);
        return (f + right * (Mathf.Cos(a) * r) + up * (Mathf.Sin(a) * r)).normalized;
    }

    /// <summary>【2026-11-14 · 4a】近距倍率（纯函数，供探针直接验）。</summary>
    public static float CloseBonusMul(WeaponDefinition d, float dist)
    {
        if (d == null || d.closeBonusRange <= 0f || d.closeBonusMul <= 1.001f) return 1f;
        return dist <= d.closeBonusRange ? d.closeBonusMul : 1f;
    }

    float HitDamage(Vector3 point)
    {
        return def.damage * CloseBonusMul(def, Vector3.Distance(transform.position, point));
    }

    /// <summary>命中后：点燃 + 霜冻 + 噬血 + 命中爆炸 + （KillPoint 时）击杀爆炸。</summary>
    void ApplyOnHit(EnemyHealth enemy, bool killed, Vector3 point)
    {
        if (enemy == null)
            return;

        SoundLibrary.PlayAt("SFX_Hit_Enemy", point, 0.8f);   // 【P2.5-80】命中音（一直没接过）

        bool killAnchor = def.explosionAnchor == ExplosionAnchor.KillPoint;

        if (def.burnDps > 0f && (def.burnOnHit || killAnchor))
        {
            ApplyBurn(enemy, def.burnDps, killAnchor);
            SoundLibrary.PlayAt("SFX_Elem_Burn_Ignite", point, 1f);   // 【P2.5-80】
        }

        // 【P2-C1】霜冻核心：命中减速 + 易伤
        if (def.frostOnHit)
        {
            enemy.ApplyFrost(def.frostDuration, def.frostSlow, def.frostVulnerability);
            // 【2026-11-13 二次修】鼎文定位：「基础枪没有青蛙叫，只有点霜冻合成时才出现」。
            //   基础枪不走这条分支 ⇒ 元凶就是这条 SFX_Elem_Frost_Freeze（低音"咕"一声，3.75 发/秒连成串）。
            //   上一轮只降音量没换音色 → 还是青蛙。这次直接换成程序化"结冰"音（0.12s / RMS 0.05）。
            //   GB_FROSTFREEZE_OLD=1 可回旧素材做 A/B。
            FrostFreezeSynth.PlayAt(point);
        }

        // 【P2-C1】噬血核心：命中回血 / 回材料
        if (def.siphonHealth > 0 || def.siphonMaterial > 0f)
        {
            ApplySiphon();
            SoundLibrary.PlayAt("SFX_Elem_Siphon_Drain", point, 1f);   // 【P2.5-80】
        }

        // 【P2-C1】爆裂核心：非 Explosion 模式也在命中点引爆
        //   （Explosion 模式自己在 FireExplosion 里炸；喷火这类高频武器按 hitExplosionCooldown 节流）
        if (def.explosionRadius > 0f
            && def.explosionAnchor == ExplosionAnchor.HitPoint
            && def.fireMode != WeaponFireMode.Explosion)
        {
            if (Time.time - lastHitExplodeAt >= def.hitExplosionCooldown)
            {
                lastHitExplodeAt = Time.time;
                ExplodeAt(point);
            }
        }

        if (killed && killAnchor)
        {
            SoundLibrary.PlayAt("SFX_Elem_Frag_Shards", point, 1f);   // 【P2.5-80】碎片元素
            ExplodeAt(enemy.transform.position);
        }
    }

    /// <summary>【P2-C1 · SIPHON 材料】命中回复生命 / 材料。</summary>
    void ApplySiphon()
    {
        if (def.siphonHealth > 0)
        {
            PlayerHealth ph = FindPlayer();
            if (ph != null)
                ph.Heal(def.siphonHealth);
        }
        if (def.siphonMaterial > 0f)
            MaterialWallet.mat += (decimal)def.siphonMaterial;
    }

    /// <summary>
    /// 点燃。EnemyBurn.Apply 不接收半径/伤害，所以补一次字段同步
    /// —— 否则灼烧致死时的爆炸会用 EnemyBurn 自己的默认值（r3/dmg7）。
    /// </summary>
    void ApplyBurn(EnemyHealth enemy, float dps, bool explodeOnBurnKill)
    {
        EnemyBurn.Apply(enemy, dps, explodeOnBurnKill);
        if (!explodeOnBurnKill)
            return;

        EnemyBurn burn = enemy.GetComponent<EnemyBurn>();
        if (burn != null && def.explosionRadius > 0f)
        {
            burn.explodeRadius = def.explosionRadius;
            burn.explodeDamage = Mathf.RoundToInt(def.explosionDamage);
        }
    }

    /// <summary>在 pos 处引爆：特效 + 范围伤害 + 音效（+ KillPoint 模式的溅射点燃）。</summary>
    void ExplodeAt(Vector3 pos)
    {
        ExplodeAt(pos, def);
    }

    /// <summary>【P3-14c】带武器快照的引爆：炮弹可能在换枪后才落地，用发射时的定义。</summary>
    void ExplodeAt(Vector3 pos, WeaponDefinition useDef)
    {
        WeaponDefinition d = useDef != null ? useDef : def;
        if (d == null)
            return;

        Vector3 fxPos = pos + Vector3.up * d.explosionYOffset;

        // 【S4-1】特效库优先：自制爆炸 -> d.explosionFx -> FlameFx 程序化兜底
        if (!FxLibrary.PlayExplosion(fxPos, d.explosionFx, d.explosionFxLifetime))
            FlameFx.PlayExplosion(fxPos);

        CombatUtil.HurtEnemiesInSphere(pos, d.explosionRadius, Mathf.RoundToInt(d.explosionDamage), d.ignoreBoneArmor);

        // 【P2.5·S5-5】爆炸音：音效库优先（换音效只改 SoundLibrary），找不到才回退 d.explosionSound
        // 【P2.5-80】BLAST 元素专属爆炸声（SFX_Elem_Blast_Boom 一直没接过）
        if (d.id != null && d.id.Contains("+BLAST"))
            SoundLibrary.PlayAt("SFX_Elem_Blast_Boom", fxPos, 1f);
        if (!SoundLibrary.PlayAt("SFX_Explosion", fxPos, 1f) && d.explosionSound != null)
            AudioManager.PlayOneShotAt(d.explosionSound, fxPos, 1f);

        // 原 WeaponFlameNade：爆炸后给幸存者挂点燃
        if (d.burnDps > 0f && d.explosionAnchor == ExplosionAnchor.KillPoint)
        {
            Collider[] blast = Physics.OverlapSphere(pos, CombatUtil.ScaleRadius(d.explosionRadius), mask);
            for (int i = 0; i < blast.Length; i++)
            {
                EnemyHealth other = FindEnemy(blast[i]);
                if (other == null || other.isdead)
                    continue;
                ApplyBurn(other, d.burnDps, false);
            }
        }
    }

    // ============================================================
    // 喷射视觉
    // ============================================================

    void SetJet(bool on)
    {
        if (on)
        {
            if (def == null)
                return;

            if (jet == null)
            {
                jet = FlameFx.CreateJet(transform);
                FlameFx.ConfigureJet(jet, def.jetRange);
                jetLight = jet.GetComponent<Light>();
            }
            if (!jet.gameObject.activeSelf)
                jet.gameObject.SetActive(true);
            if (!jet.isPlaying)
                jet.Play();
            if (jetLight != null)
                jetLight.enabled = true;
        }
        else
        {
            if (jet != null && jet.isPlaying)
                jet.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (jetLight != null)
                jetLight.enabled = false;
        }
    }

    // ============================================================
    // 小工具
    // ============================================================

    /// <summary>算出本次射击的射线。aimMode = Mouse 时指向鼠标命中点。</summary>
    /// <summary>【v0.2f】命中射线与视觉起点分离。
    ///
    ///   * 命中射线：aimMode = Mouse 时直接用**相机射线**（准星指哪打哪）。
    ///     旧做法从枪口起算，贴墙时 0.5m 的横向偏移会先撞到另一面墙，落点必偏。
    ///   * 视觉起点：始终是枪口（弹道线从枪口画到命中点，贴墙时由 GunMuzzle 裁掉墙内段）。
    /// </summary>
    void ComputeShot(out Vector3 hitOrigin, out Vector3 dir, out float dist, out Vector3 visualOrigin)
    {
        AimSolver.EnsureSolved();
        visualOrigin = transform.position;

        // 【v0.2fc】删掉 v0.2fb 的「手柄专属水平射线」。
        //   它是一个错误设计：水平射线在空地上第一下命中的是 30+ 米外的墙，
        //   HitscanAssist 见到「有命中」就直接返回，低位补偿永远不触发 ⇒ 打不中任何东西。
        //   而且它让「手柄 / 鼠标」变成两条判定路径（违反单一化铁律）。
        //   现在两侧共用一条：AimSolver.CameraRay。手柄只要把屏幕点喂对
        //   （吸附到敌人身上 / 前方 6 米地面点），射线自然穿过目标。

        // 【HIT-GEO 2026-10-22】命中射线一律 = 准星那条线（相机射线），不再看 aimMode。
        //   起因：5 把基础枪全是 aimMode=Forward ? 走的是「枪口 + 纯水平 yaw」，
        //   于是 ① 枪口右偏 0.5m → 5m 内横偏 ② 固定 1.06m 高 → 矮目标/分裂小怪打不中
        //   ③ 方向不含目标点 → 移动目标掉一半 ④ 贴墙时枪口可能在墙里。
        //   视觉起点（visualOrigin）也放到同一条射线的「玩家深度」处 → 弹道不再斜着飞。
        if (Camera.main != null)
        {
            Ray r = AimSolver.HasSolution ? AimSolver.CameraRay : Camera.main.ScreenPointToRay(Input.mousePosition);
            hitOrigin = r.origin;
            dir = r.direction;
            dist = MaxRayDistance;
            // 【v0.2gc · 2026-11-20】弹道视觉起点回到「枪口」，不再投到射线上。
            //   旧做法 vis = 射线上「玩家深度」那一点 ⇒ 起点、终点都在同一条射线上；
            //   而相机是正交的（方向恒等于 camera.forward）⇒ 这条线投到屏幕上就是**一个点**。
            //   结果：玩家看不见子弹在飞，只看到准星闪一下、火花出现在别处
            //   ⇒「你画的准星的点不跟子弹走」。改成从枪口画到命中点：线是斜的、看得见，
            //   终点仍然严格落在准星那个点上。
            visualOrigin = transform.position;
            if (System.Environment.GetEnvironmentVariable("GB_H_GEO") == "1")
                Debug.Log("[GEO] hitOrigin=" + hitOrigin.ToString("F2") + " dir=" + dir.ToString("F3")
                    + " vis=" + visualOrigin.ToString("F2") + " gun=" + transform.position.ToString("F2")
                    + " sp=" + AimSolver.ScreenPoint.ToString("F0")
                    + " hitpt=" + (AimSolver.HasSolution ? AimSolver.HitPoint.ToString("F2") : "none"));
            return;
        }

        // aimMode = Forward：方向也取准星水平方向。
        //   不能再用 transform.forward —— GunAimAlign 对齐的是枪管的 local +Y，
        //   transform.forward 与枪管垂直，两者不是一回事。
        hitOrigin = visualOrigin;
        dir = AimSolver.HasSolution ? AimSolver.HorizontalDir : transform.forward;
        dist = MaxRayDistance;
    }

    // ============================================================
    // 【v0.2gc · 2026-11-20】准星 = 弹着点
    // ============================================================

    /// <summary>最后一次「真的打到怪」的时间（unscaled）。准星靠它闪命中四角。</summary>
    public static float LastHitAt = -99f;
    public static int HitConfirmCount;

    static void ConfirmHit()
    {
        LastHitAt = Time.unscaledTime;
        HitConfirmCount++;
    }

    /// <summary>把命中点拉回准星那条射线（**只用于视觉**）。
    ///   三件事会让 hit.point 偏离准星线：① 低位补偿从起点下方 0.40m 补射线、
    ///   ② 多重弹道 buff 时的球扫半径、③ 霰弹散射。偏离几厘米到半米，屏幕上就是
    ///   「准星在这、火花在那」。伤害判定一行不改，只把弹道终点/火花投影回射线。</summary>
    static Vector3 OnAimRay(Vector3 origin, Vector3 dir, Vector3 p)
    {
        float t = Vector3.Dot(p - origin, dir);
        return t > 0.02f ? origin + dir * t : p;
    }

    PlayerHealth player;

    PlayerHealth FindPlayer()
    {
        if (player == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go != null)
                player = go.GetComponent<PlayerHealth>();
        }
        return player;
    }

    static EnemyHealth FindEnemy(Collider col)
    {
        if (col == null)
            return null;
        EnemyHealth enemy = col.GetComponent<EnemyHealth>();
        if (enemy == null)
            enemy = col.GetComponentInParent<EnemyHealth>();
        return enemy;
    }
}
