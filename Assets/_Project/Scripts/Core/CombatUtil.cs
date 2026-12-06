using UnityEngine;

public static class CombatUtil
{
    public static bool CanFire()
    {
        if (Time.timeScale <= 0f)
            return false;
        if (PauseMenu.isOpen || CoverUI.IsShowing || GunSelectUI.IsShowing || BuffRuntime.uiOpen)
            return false;
        return true;
    }

    /// <summary>【P3-11c / P3-12 · 走 A】融合代价：融合枪**射速 ×0.75**（= 开火间隔 ÷0.75）。
    ///   为什么：实测 35 个武器资产 —— 融合后的"底子"与原枪**完全一样**
    ///   （AR 5/0.2/0.1 ≡ AR+BLAST 5/0.2/0.1），收益全在元素效果上、且**零代价** ⇒ 融合是"纯赚"。
    ///   给一个可调的代价乘区，把融合从"纯赚"变成"取舍"。
    ///   想更狠/更松只改这一个数（0.85 → 0.75 之类）。</summary>
    public static float fusionFireRateMul = 0.75f;

    /// <summary>【P3-11c】是不是融合产物：id 形如 "AR+BLAST"（含 '+'）。</summary>
    public static bool IsFusion(WeaponDefinition d)
    {
        return d != null && !string.IsNullOrEmpty(d.id) && d.id.IndexOf('+') >= 0;
    }

    /// <summary>【P3-11c】带融合代价的射速换算（融合件更慢）。</summary>
    public static float FireInterval(float baseInterval, bool fused)
    {
        float iv = FireInterval(baseInterval);
        if (fused)
            iv /= Mathf.Max(0.1f, fusionFireRateMul);   // 射速 ×0.85 ⇒ 间隔 ÷0.85 ⇒ 更慢
        return iv;
    }

    public static float FireInterval(float baseInterval)
    {
        return baseInterval / Mathf.Max(0.15f, BuffRuntime.Player.fireRateMul);
    }

    /// <summary>【P3-11 · 小改】全局开火耗料乘区（弹药收紧）：1.8 = 每发多耗 80%。
    ///   放这里而不是逐把枪改 ammoCost —— 46 把武器的资产一次性动太脏，这里一处可调、易回滚。</summary>
    public static float ammoCostMul = 1.8f;

    public static decimal AmmoCost(decimal baseCost)
    {
        return baseCost * (decimal)Mathf.Max(0.05f, BuffRuntime.Player.costMul)
                        * (decimal)Mathf.Max(0.1f, ammoCostMul);
    }

    /// <summary>当前装备枪的 id —— 只给 AmmoProbe 记账用（换枪时由 WeaponRuntime 写）。</summary>
    public static string ammoLogId = "";

    public static void SpendAmmo(decimal baseCost)
    {
        decimal cost = AmmoCost(baseCost);
        decimal before = MaterialWallet.mat;
        MaterialWallet.mat -= cost;
        if (MaterialWallet.mat < 0)
            MaterialWallet.mat = 0;
        AmmoProbe.Record(ammoLogId, cost, before, MaterialWallet.mat);   // 不开 GB_AMMOLOG 时是空操作
    }

    static float damageCarry;

    /// <summary>【2026-11-14 · 4a③】融合件保底 **+8%**。
    ///   根据：4a-2 实测 FRAG/BLAST 在单体 TTK 上完全没优势（只对群/破盾），
    ///   选它们等于白选 → 给所有融合件一个小保底，“随便选个材料也不亏”。
    ///   由 GunManager 在换枪时写入（id 含 '+' = 融合件）。</summary>
    public static float fusedDamageMul = 1f;

    public static int PlayerDamage(int baseDamage)
    {
        return PlayerDamage((float)baseDamage);
    }

    public static int PlayerDamage(float baseDamage)
    {
        float raw = baseDamage * Mathf.Max(0.01f, BuffRuntime.Player.damageMul) * Mathf.Max(0.01f, fusedDamageMul);
        int whole = Mathf.FloorToInt(raw);
        damageCarry += raw - whole;
        int extra = Mathf.FloorToInt(damageCarry);
        damageCarry -= extra;
        return Mathf.Max(1, whole + extra);
    }

    public static void ResetDamageCarry()
    {
        damageCarry = 0f;
    }

    public static float HitscanRadius()
    {
        return 0.4f * Mathf.Max(0f, BuffRuntime.Player.projectileMul - 1f);
    }

    public static float ScaleRadius(float baseRadius)
    {
        return baseRadius * Mathf.Max(0.1f, BuffRuntime.Player.projectileMul);
    }

    public static bool Hitscan(Vector3 origin, Vector3 dir, float maxDist, int mask, out RaycastHit hit)
    {
        float r = HitscanRadius();
        if (r <= 0.001f)
            return Physics.Raycast(origin, dir, out hit, maxDist, mask);
        return Physics.SphereCast(origin, r, dir, out hit, maxDist, mask);
    }

    public static RaycastHit[] HitscanAll(Vector3 origin, Vector3 dir, float maxDist, int mask)
    {
        float r = HitscanRadius();
        if (r <= 0.001f)
            return Physics.RaycastAll(origin, dir, maxDist, mask);
        return Physics.SphereCastAll(origin, r, dir, maxDist, mask);
    }

    /// <summary>【P2.5-76】水平弹道低位补偿的垂距（米）。</summary>
    public const float LowAssistDrop = 0.40f;

    /// <summary>
    /// 【P2.5-76】低位补偿。起因：分裂后 0.5 倍体型的骷髅，最高判定只到 0.80m，
    /// 而枪口在 1.06m（所有武器 aimMode = Forward ⇒ 纯水平线）⇒ 弹道从头顶飞过，永远打不中。
    ///
    /// 补偿只在「主射线一个都没命中」时启用，且**只接受敌人**：
    ///   * 主射线命中掩体 ⇒ 不补偿 ⇒ 躲在掩体后依旧安全（掩体规则不变）
    ///   * 主射线什么都没命中（目标太矮）⇒ 从下方 LowAssistDrop 处补一条同向射线
    /// </summary>
    public static RaycastHit[] LowAssistHits(Vector3 origin, Vector3 dir, float maxDist, int mask)
    {
        RaycastHit[] hs = HitscanAll(origin + Vector3.down * LowAssistDrop, dir, maxDist, mask);
        if (hs == null || hs.Length == 0)
            return hs;

        var keep = new System.Collections.Generic.List<RaycastHit>(hs.Length);
        for (int i = 0; i < hs.Length; i++)
        {
            if (hs[i].collider == null)
                continue;
            if (hs[i].collider.GetComponentInParent<EnemyHealth>() == null)
                continue;                       // 场景物不参与补偿
            keep.Add(hs[i]);
        }
        return keep.ToArray();
    }

    /// <summary>【P2.5-76】单发版：主射线 → 无命中则低位补偿（取最近敌人）。</summary>
    public static bool HitscanAssist(Vector3 origin, Vector3 dir, float maxDist, int mask, out RaycastHit hit)
    {
        if (Hitscan(origin, dir, maxDist, mask, out hit))
            return true;

        RaycastHit[] hs = LowAssistHits(origin, dir, maxDist, mask);
        if (hs == null || hs.Length == 0)
        {
            hit = default;
            return false;
        }

        int best = 0;
        for (int i = 1; i < hs.Length; i++)
            if (hs[i].distance < hs[best].distance)
                best = i;
        hit = hs[best];
        return true;
    }

    /// <summary>【P2.5-76】多段版（穿透 / 爆炸直伤）：主多段射线为空时走低位补偿。</summary>
    public static RaycastHit[] HitscanAllAssist(Vector3 origin, Vector3 dir, float maxDist, int mask)
    {
        RaycastHit[] main = HitscanAll(origin, dir, maxDist, mask);
        if (main != null && main.Length > 0)
            return main;
        return LowAssistHits(origin, dir, maxDist, mask);
    }


    public static bool HurtEnemy(Collider col, int baseDamage, Vector3 point, float mergeWindow = 0f, bool explosion = false,
        bool ignoreBoneArmor = false)
    {
        if (col == null)
            return false;

        EnemyHealth enemy = col.GetComponent<EnemyHealth>();
        if (enemy == null)
            enemy = col.GetComponentInParent<EnemyHealth>();
        if (enemy == null || enemy.isdead)
            return false;

        enemy.takedamage(PlayerDamage(baseDamage), point, mergeWindow, explosion, false, ignoreBoneArmor);
        return enemy.isdead;
    }

    public static bool HurtEnemy(Collider col, float baseDamage, Vector3 point, float mergeWindow = 0f, bool explosion = false,
        bool ignoreBoneArmor = false)
    {
        if (col == null)
            return false;

        EnemyHealth enemy = col.GetComponent<EnemyHealth>();
        if (enemy == null)
            enemy = col.GetComponentInParent<EnemyHealth>();
        if (enemy == null || enemy.isdead)
            return false;

        enemy.takedamage(PlayerDamage(baseDamage), point, mergeWindow, explosion, false, ignoreBoneArmor);
        return enemy.isdead;
    }

    public static void HurtEnemiesInSphere(Vector3 point, float baseRadius, int baseDamage, int mask, bool ignoreBoneArmor = false)
    {
        float radius = ScaleRadius(baseRadius);
        Collider[] hits = Physics.OverlapSphere(point, radius, mask);
        foreach (var hit in hits)
            HurtEnemy(hit, baseDamage, point, 0f, true, ignoreBoneArmor);   // 爆炸：显式绕过正面盾
    }

    public static void HurtEnemiesInSphere(Vector3 point, float baseRadius, int baseDamage, bool ignoreBoneArmor = false)
    {
        float radius = ScaleRadius(baseRadius);
        Collider[] hits = Physics.OverlapSphere(point, radius);
        foreach (var hit in hits)
            HurtEnemy(hit, baseDamage, point, 0f, true, ignoreBoneArmor);   // 爆炸：显式绕过正面盾
    }

    public static Vector3 MouseAim(Vector3 fallback, float maxDist = 200f)
    {
        if (Camera.main == null)
            return fallback;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        int mask = ~LayerMask.GetMask("Player", "UI", "Ignore Raycast");
        if (Physics.Raycast(ray, out RaycastHit hit, maxDist, mask, QueryTriggerInteraction.Ignore))
            return hit.point;

        var ground = new Plane(Vector3.up, Vector3.zero);
        if (ground.Raycast(ray, out float d))
            return ray.GetPoint(d);

        return fallback;
    }

    /// <summary>【P2.5·S5-5】eventId 非空且音效库里有 ⇒ 优先用库（换音效只改 SoundLibrary）；否则回退旧 clip</summary>
    public static void PlayGunShot(AudioSource src, string eventId = null)
    {
        Vector3 p0 = Vector3.zero;
        if (Camera.main != null) p0 = Camera.main.transform.position;
        else if (src != null) p0 = src.transform.position;
        // 【v0.2dk】火焰枪：20 发/秒 × 0.6s 样本 ≈ 12 层叠音，先过限流（节流 0.12s + 最多 3 路同响）
        if (!string.IsNullOrEmpty(eventId) && eventId.StartsWith("SFX_Fire_FT"))
        {
            SoundLibrary.PlayAtLimited(eventId, p0, 1f, 0.12f, 3);
            return;
        }

        if (!string.IsNullOrEmpty(eventId) && SoundLibrary.PlayAt(eventId, p0, 1f))
            return;

        AudioClip clip = null;
        if (src != null)
            clip = src.clip;
        if (clip == null && src != null)
        {
            AudioSource[] all = src.GetComponents<AudioSource>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].clip != null)
                {
                    clip = all[i].clip;
                    break;
                }
            }
        }

        Vector3 pos = Vector3.zero;
        if (Camera.main != null)
            pos = Camera.main.transform.position;
        else if (src != null)
            pos = src.transform.position;

        if (clip != null)
            AudioManager.PlayOneShotAt(clip, pos, 1f);
        else if (src != null)
            src.Play();
    }
}
