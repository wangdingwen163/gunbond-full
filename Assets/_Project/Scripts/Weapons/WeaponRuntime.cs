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

        bool wantFire = Input.GetButton("Fire1");
        bool starving = MaterialWallet.mat <= 0m;   // 【P3-7 B】0 料 => 走保底弱射击
        bool hold = wantFire && !starving;

        // 【R14 2026-10-23】输入缓冲：鼎文反馈「霰弹/狙击要点两次才出子弹」。
        //   这两个恰好是间隔最长的点射枪（SR 1.0s / SG 0.6s），玩家习惯「点一下」。
        //   点按落在冷却里 → GetButton 只真 1~2 帧 → 这一下被完全吞掉，必须再点一次。
        //   做法：记住「刚才想开火」0.25s，冷好立刻补发（按住本来就连发，不必缓冲）。
        //   只在「按下那一帧」记缓冲：按住靠 hold 本身就连发了，不需要再刷缓冲，
        //   否则松手后还会多打一发（0.2s 的枪尤其明显）。
        if (Input.GetButtonDown("Fire1")) fireBufferedUntil = Time.time + FireBuffer;
        bool wantShot = hold || Time.time <= fireBufferedUntil;

        if (def.fireMode == WeaponFireMode.Jet)
        {
            SetJet(hold);

            if (hold && time >= CombatUtil.FireInterval(def.fireInterval, CombatUtil.IsFusion(def)))
                ShootJet();

            if (hold && Time.time >= nextShotSound)
            {
                nextShotSound = Time.time + ShotSoundGap;
                CombatUtil.PlayGunShot(audioSource, FireEventId());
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

        if (wantShot && time >= CombatUtil.FireInterval(def.fireInterval, CombatUtil.IsFusion(def)))
        {
            fireBufferedUntil = 0f;   // 缓冲只兑现一次，不叠成连发
            Shoot();
        }
        else if (wantShot && starving && weakShotEnabled
                 && time >= CombatUtil.FireInterval(def.fireInterval, CombatUtil.IsFusion(def)) * Mathf.Max(1f, weakIntervalMul))
            ShootWeak();
    }

    /// <summary>【P3-7 治根 · B】0 料保底射击：不耗料、不吃增益乘区、伤害极低。
    ///   目的不是「能打赢」，而是**永远还有一个能推动循环的动作**（弱输出 -&gt; 能击杀 -&gt; 能回料）。
    ///   保底击杀同样会走 EnemyHealth 的掉落逻辑 =&gt; 天然满足「保底击杀也计入掉落」。</summary>
    void ShootWeak()
    {
        time = 0f;
        ShotsFired++;
        PlayMuzzle();

        Vector3 origin, dir, vis;
        float dist;
        ComputeShot(out origin, out dir, out dist, out vis);

        Vector3 end = origin + dir * dist;
        RaycastHit hit;
        if (CombatUtil.HitscanAssist(origin, dir, dist, mask, out hit))
        {
            end = hit.point;
            int dmg = Mathf.Max(1, Mathf.RoundToInt(def.damage * weakDamageMul));
            CombatUtil.HurtEnemy(hit.collider, dmg, hit.point);   // 刻意绕过 CombatUtil.PlayerDamage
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
        CombatUtil.PlayGunShot(audioSource, FireEventId());
    }

    /// <summary>单发：一条射线打一个目标。</summary>
    void FireSingle()
    {
        Vector3 origin, dir, vis;
        float dist;
        ComputeShot(out origin, out dir, out dist, out vis);

        Vector3 end = origin + dir * dist;
        RaycastHit hit;
        if (CombatUtil.HitscanAssist(origin, dir, dist, mask, out hit))
        {
            end = hit.point;
            EnemyHealth enemy = FindEnemy(hit.collider);
            bool killed = CombatUtil.HurtEnemy(hit.collider, def.damage, hit.point);
            ApplyOnHit(enemy, killed, hit.point);
        }

        GunMuzzle.FlashOn(this, vis, end);
    }

    /// <summary>穿透：一条射线命中路径上多个目标（pierceLimit 限制个数，<=0 为不限）。</summary>
    void FirePierce()
    {
        Vector3 origin, dir, vis;
        float dist;
        ComputeShot(out origin, out dir, out dist, out vis);

        Vector3 end = origin + dir * dist;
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

            bool killed = CombatUtil.HurtEnemy(hits[i].collider, def.damage, hits[i].point);
            SoundLibrary.PlayAt("SFX_Elem_Pierce_Hit", hits[i].point, 0.9f);   // 【P2.5-80】穿透元素
            end = hits[i].point;
            ApplyOnHit(enemy, killed, hits[i].point);

            pierced++;
            if (pierced >= limit)
                break;
        }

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

        Vector3 end = origin + dir * dist;
        RaycastHit hit;
        bool got = CombatUtil.HitscanAssist(origin, dir, dist, mask, out hit);
        if (got)
            end = hit.point;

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
                bool killed = CombatUtil.HurtEnemy(hits[i].collider, def.damage, hits[i].point);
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

        bool killed = CombatUtil.HurtEnemy(col, def.damage, point, def.damageMergeWindow);
        ApplyOnHit(enemy, killed, point);
    }

    // ============================================================
    // 附加效果 / 爆炸
    // ============================================================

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
            SoundLibrary.PlayAt("SFX_Elem_Frost_Freeze", point, 1f);   // 【P2.5-80】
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

        CombatUtil.HurtEnemiesInSphere(pos, d.explosionRadius, Mathf.RoundToInt(d.explosionDamage));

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
            Vector3 pv = transform.position + Vector3.up * 1.0f;
            float tv = Mathf.Max(0f, Vector3.Dot(pv - r.origin, r.direction));
            if (System.Environment.GetEnvironmentVariable("GB_H_GEO") == "1")
                Debug.Log("[GEO] hitOrigin=" + hitOrigin.ToString("F2") + " dir=" + dir.ToString("F3")
                    + " vis=" + visualOrigin.ToString("F2") + " player=" + transform.position.ToString("F2")
                    + " hitpt=" + (AimSolver.HasSolution ? AimSolver.HitPoint.ToString("F2") : "none"));
            visualOrigin = r.origin + r.direction * tv;
            return;
        }

        // aimMode = Forward：方向也取准星水平方向。
        //   不能再用 transform.forward —— GunAimAlign 对齐的是枪管的 local +Y，
        //   transform.forward 与枪管垂直，两者不是一回事。
        hitOrigin = visualOrigin;
        dir = AimSolver.HasSolution ? AimSolver.HorizontalDir : transform.forward;
        dist = MaxRayDistance;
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
