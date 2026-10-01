using System.Collections.Generic;
using UnityEngine;

public class WeaponFlameNade : MonoBehaviour
{
    [Header("Flame Grenade")]
    public float timebetween = 0.1f;
    public float damage = 2.5f;
    public decimal ammoCost = 0.15m;
    public float range = 8f;
    public float jetRadius = 0.75f;
    public float burnDps = 3f;
    public float explodeRadius = 3f;
    public int explodeDamage = 7;

    float time;
    int mask;
    ParticleSystem jet;
    Light jetLight;
    AudioSource audioSource;
    float nextShotSound;

    void Awake()
    {
        mask = LayerMask.GetMask("shootable");
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        GunMuzzle.Ensure(this);
    }

    void EnsureJet()
    {
        if (jet != null)
        {
            if (!jet.gameObject.activeSelf)
                jet.gameObject.SetActive(true);
            return;
        }
        jet = FlameFx.CreateJet(transform);
        FlameFx.ConfigureJet(jet, range);
        jetLight = jet.GetComponent<Light>();
        jet.gameObject.SetActive(true);
    }

    void OnDisable()
    {
        StopJet();
        if (jet != null)
            jet.gameObject.SetActive(false);
    }

    void Update()
    {
        time += Time.deltaTime;
        if (!CombatUtil.CanFire())
        {
            StopJet();
            return;
        }

        bool hold = Input.GetButton("Fire1") && MaterialWallet.mat > 0;
        SetJet(hold);

        if (hold && time >= CombatUtil.FireInterval(timebetween))
            Shoot();

        if (hold && Time.time >= nextShotSound)
        {
            nextShotSound = Time.time + 0.12f;
            CombatUtil.PlayGunShot(audioSource);
        }
        else if (!hold)
            nextShotSound = 0f;
    }

    void Shoot()
    {
        time = 0f;
        CombatUtil.SpendAmmo(ammoCost);

        var seen = new HashSet<EnemyHealth>();
        Vector3 origin = transform.position;
        Vector3 dir = transform.forward;
        RaycastHit[] hits = Physics.SphereCastAll(origin, CombatUtil.ScaleRadius(jetRadius), dir, range, mask);
        for (int i = 0; i < hits.Length; i++)
            HitOnce(seen, hits[i].collider, hits[i].point);

        Collider[] close = Physics.OverlapSphere(origin + dir * 0.4f, jetRadius * 0.8f, mask);
        for (int i = 0; i < close.Length; i++)
            HitOnce(seen, close[i], close[i].ClosestPoint(origin));
    }

    void HitOnce(HashSet<EnemyHealth> seen, Collider col, Vector3 point)
    {
        EnemyHealth enemy = col.GetComponent<EnemyHealth>() ?? col.GetComponentInParent<EnemyHealth>();
        if (enemy == null || enemy.isdead || !seen.Add(enemy))
            return;

        bool killed = CombatUtil.HurtEnemy(col, damage, point);
        if (killed)
            ExplodeOnKill(enemy.transform.position);
    }

    void ExplodeOnKill(Vector3 pos)
    {
        FlameFx.PlayExplosion(pos);

        Collider[] blast = Physics.OverlapSphere(pos, CombatUtil.ScaleRadius(explodeRadius), mask);
        for (int i = 0; i < blast.Length; i++)
        {
            EnemyHealth other = blast[i].GetComponent<EnemyHealth>() ?? blast[i].GetComponentInParent<EnemyHealth>();
            if (other == null || other.isdead)
                continue;

            CombatUtil.HurtEnemy(blast[i], explodeDamage, pos);
            if (!other.isdead)
                EnemyBurn.Apply(other, burnDps, false, 3f);
        }
    }

    void SetJet(bool on)
    {
        if (on)
        {
            EnsureJet();
            if (jet != null && !jet.isPlaying)
                jet.Play();
        }
        else
            StopJet();

        if (jetLight != null)
            jetLight.enabled = on;
    }

    void StopJet()
    {
        if (jet != null && jet.isPlaying)
            jet.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (jetLight != null)
            jetLight.enabled = false;
    }
}
