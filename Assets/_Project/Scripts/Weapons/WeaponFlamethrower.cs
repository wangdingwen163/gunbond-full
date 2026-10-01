using System.Collections.Generic;
using UnityEngine;

public class WeaponFlamethrower : MonoBehaviour
{
    [Header("Flamethrower")]
    public float timebetween = 0.05f;
    public float damage = 1f;
    public decimal ammoCost = 0.05m;
    public float range = 8f;
    public float jetRadius = 0.7f;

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
        CombatUtil.HurtEnemy(col, damage, point);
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

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.4f, 0.1f, 0.35f);
        Gizmos.DrawRay(transform.position, transform.forward * range);
        Gizmos.DrawWireSphere(transform.position + transform.forward * range, jetRadius);
    }
}
