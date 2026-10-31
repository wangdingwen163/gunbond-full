using UnityEngine;

public class EnemyBurn : MonoBehaviour
{
    public float dps = 3f;
    public bool explodeOnKill;
    public float explodeRadius = 3f;
    public int explodeDamage = 7;

    EnemyHealth enemy;
    ParticleSystem fire;
    float endTime;
    float tick;

    public static void Apply(EnemyHealth target, float burnDps, bool explodeOnBurnKill, float duration = 3.5f)
    {
        if (target == null || target.isdead)
            return;

        var burn = target.GetComponent<EnemyBurn>();
        if (burn == null)
            burn = target.gameObject.AddComponent<EnemyBurn>();

        burn.dps = burnDps;
        burn.explodeOnKill = explodeOnBurnKill || burn.explodeOnKill;
        burn.endTime = Time.time + duration;
        burn.EnsureFire();
        target.SetBurning(duration);   // 【P2-C5f】身体橙红染色（比头顶一把火显眼）
    }

    void Awake()
    {
        enemy = GetComponent<EnemyHealth>();
        tick = 0f;
    }

    void EnsureFire()
    {
        if (fire != null)
            return;
        // 【P4-11d · 2026-11-01】巨像不点头顶火。
        //   体型大 + 俯视 15m ⇒ 头火在画面上就是一团糊光；而且它本来也没有这个表现。
        //   燃烧仍然看得见：身体橙红呼吸染色（RefreshTint）照旧。
        if (enemy != null && enemy.kind == EnemyKind.Elephant)
            return;
        fire = FlameFx.CreateHeadFire(transform);
    }

    void Update()
    {
        if (enemy == null || enemy.isdead)
        {
            Clear();
            return;
        }

        if (Time.time >= endTime)
        {
            Clear();
            Destroy(this);
            return;
        }

        tick += Time.deltaTime;
        if (tick < 1f)
            return;

        tick -= 1f;
        int amount = CombatUtil.PlayerDamage(dps);
        bool lethal = enemy.starth <= amount;
        Vector3 p = transform.position + Vector3.up * 0.8f;
        enemy.takedamage(amount, p, 0f, false, true);   // 【P4-11b】静默：不放命中火花
        enemy.SetBurning(1.5f);   // 【P2-C5f】每次跳伤续上视觉

        if (lethal && explodeOnKill)
        {
            Vector3 pos = transform.position;
            CombatUtil.HurtEnemiesInSphere(pos, explodeRadius, explodeDamage);
            FlameFx.PlayExplosion(pos);
        }
    }

    void Clear()
    {
        if (enemy != null)
            enemy.StopBurning();   // 【P2-C5f】炎火
        if (fire != null)
        {
            Destroy(fire.gameObject);
            fire = null;
        }
    }

    void OnDestroy()
    {
        Clear();
    }
}
