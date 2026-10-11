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

    public static float FireInterval(float baseInterval)
    {
        return baseInterval / Mathf.Max(0.15f, BuffRuntime.Player.fireRateMul);
    }

    public static decimal AmmoCost(decimal baseCost)
    {
        return baseCost * (decimal)Mathf.Max(0.05f, BuffRuntime.Player.costMul);
    }

    public static void SpendAmmo(decimal baseCost)
    {
        MaterialWallet.mat -= AmmoCost(baseCost);
        if (MaterialWallet.mat < 0)
            MaterialWallet.mat = 0;
    }

    static float damageCarry;

    public static int PlayerDamage(int baseDamage)
    {
        return PlayerDamage((float)baseDamage);
    }

    public static int PlayerDamage(float baseDamage)
    {
        float raw = baseDamage * Mathf.Max(0.01f, BuffRuntime.Player.damageMul);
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

    public static bool HurtEnemy(Collider col, int baseDamage, Vector3 point, float mergeWindow = 0f)
    {
        if (col == null)
            return false;

        EnemyHealth enemy = col.GetComponent<EnemyHealth>();
        if (enemy == null)
            enemy = col.GetComponentInParent<EnemyHealth>();
        if (enemy == null || enemy.isdead)
            return false;

        enemy.takedamage(PlayerDamage(baseDamage), point, mergeWindow);
        return enemy.isdead;
    }

    public static bool HurtEnemy(Collider col, float baseDamage, Vector3 point, float mergeWindow = 0f)
    {
        if (col == null)
            return false;

        EnemyHealth enemy = col.GetComponent<EnemyHealth>();
        if (enemy == null)
            enemy = col.GetComponentInParent<EnemyHealth>();
        if (enemy == null || enemy.isdead)
            return false;

        enemy.takedamage(PlayerDamage(baseDamage), point, mergeWindow);
        return enemy.isdead;
    }

    public static void HurtEnemiesInSphere(Vector3 point, float baseRadius, int baseDamage, int mask)
    {
        float radius = ScaleRadius(baseRadius);
        Collider[] hits = Physics.OverlapSphere(point, radius, mask);
        foreach (var hit in hits)
            HurtEnemy(hit, baseDamage, point);
    }

    public static void HurtEnemiesInSphere(Vector3 point, float baseRadius, int baseDamage)
    {
        float radius = ScaleRadius(baseRadius);
        Collider[] hits = Physics.OverlapSphere(point, radius);
        foreach (var hit in hits)
            HurtEnemy(hit, baseDamage, point);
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
