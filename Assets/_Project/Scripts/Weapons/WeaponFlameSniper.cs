using System.Collections.Generic;
using UnityEngine;

public class WeaponFlameSniper : MonoBehaviour
{
    public float timebetween = 0.25f;
    public float hitDamage = 12f;
    public decimal ammoCost = 0.8m;
    public float trailDuration = 2.5f;
    public float trailDps = 3f;
    public int pierceCount = 3;

    float time;
    int mask;
    AudioSource audioSource;
    Light muzzleLight;
    ParticleSystem muzzle;

    void Awake()
    {
        mask = LayerMask.GetMask("shootable");
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();
        muzzleLight = GetComponent<Light>();
        muzzle = GetComponent<ParticleSystem>();
        if (muzzleLight != null)
            muzzleLight.enabled = false;

        var line = GetComponent<LineRenderer>();
        if (line != null)
            line.enabled = false;
    }

    void OnDisable()
    {
        var line = GetComponent<LineRenderer>();
        if (line != null)
            line.enabled = false;
        if (muzzleLight != null)
            muzzleLight.enabled = false;
    }

    void Update()
    {
        time += Time.deltaTime;
        if (!CombatUtil.CanFire())
            return;

        if (Input.GetButton("Fire1") && time >= CombatUtil.FireInterval(timebetween) && MaterialWallet.mat > 0)
            Shoot();
    }

    void Shoot()
    {
        time = 0f;
        CombatUtil.SpendAmmo(ammoCost);
        if (muzzle != null)
            muzzle.Play();
        CombatUtil.PlayGunShot(audioSource);
        if (muzzleLight != null)
            muzzleLight.enabled = true;

        Vector3 origin = transform.position;
        Vector3 aim = AimPoint();
        Vector3 dir = (aim - origin);
        float dist = dir.magnitude;
        if (dist < 0.2f)
            dist = 0.2f;
        dir /= dist;

        int limit = Mathf.Max(1, pierceCount);
        Vector3 end = aim;
        int pierced = 0;
        var seen = new HashSet<EnemyHealth>();

        RaycastHit[] hits = CombatUtil.HitscanAll(origin, dir, dist, mask);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        for (int i = 0; i < hits.Length; i++)
        {
            EnemyHealth enemy = hits[i].collider.GetComponent<EnemyHealth>() ?? hits[i].collider.GetComponentInParent<EnemyHealth>();
            if (enemy == null || enemy.isdead || !seen.Add(enemy))
                continue;

            CombatUtil.HurtEnemy(hits[i].collider, hitDamage, hits[i].point);
            pierced++;
            end = hits[i].point;
            if (pierced >= limit)
                break;
        }

        if (pierced < limit)
            end = aim;

        FlameTrail.Spawn(origin, end, trailDuration, trailDps, limit);
        Invoke(nameof(HideLight), 0.12f);
    }

    void HideLight()
    {
        if (muzzleLight != null)
            muzzleLight.enabled = false;
    }

    Vector3 AimPoint()
    {
        if (Camera.main == null)
            return transform.position + transform.forward * 20f;

        Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
        int ignore = ~LayerMask.GetMask("Player", "UI", "Ignore Raycast");
        if (Physics.Raycast(ray, out RaycastHit hit, 200f, ignore, QueryTriggerInteraction.Ignore))
            return hit.point;

        var ground = new Plane(Vector3.up, Vector3.zero);
        if (ground.Raycast(ray, out float d))
            return ray.GetPoint(d);

        return transform.position + transform.forward * 20f;
    }
}
